/**
 * LUMA - Circular White Temperature (CCT) Dial
 * Controls dedicated Cold White + Warm White PWM channels (2700K - 6500K).
 */

class LumaWhiteDial {
  constructor(canvasId, knobId, onTempChange, options = {}) {
    this.canvas = document.getElementById(canvasId);
    this.ctx = this.canvas.getContext('2d');
    this.knob = document.getElementById(knobId);
    this.onTempChange = onTempChange;

    this.width = this.canvas.width;
    this.height = this.canvas.height;
    this.cx = this.width / 2;
    this.cy = this.height / 2;
    this.radius = 125;
    this.trackWidth = 20;

    // Arc from 135° (bottom left) to 405° (bottom right) -> 270° total sweep
    this.startAngleDeg = 135;
    this.endAngleDeg = 405;
    this.totalSweepDeg = this.endAngleDeg - this.startAngleDeg; // 270

    this.minKelvin = 2700;
    this.maxKelvin = 6500;
    this.currentKelvin = 4000;

    this.isDragging = false;

    this.initCanvas();
    this.bindEvents();
    // Draw initial selection without emitting a hardware command.
    this.setKelvin(this.currentKelvin, Boolean(options.notifyOnInit));
  }

  initCanvas() {
    this.drawTrack();
  }

  drawTrack() {
    this.ctx.clearRect(0, 0, this.width, this.height);

    const startRad = (this.startAngleDeg * Math.PI) / 180;
    const endRad = (this.endAngleDeg * Math.PI) / 180;

    // Background track shadow
    this.ctx.beginPath();
    this.ctx.arc(this.cx, this.cy, this.radius, startRad, endRad);
    this.ctx.lineWidth = this.trackWidth + 4;
    this.ctx.lineCap = 'round';
    this.ctx.strokeStyle = 'rgba(0, 0, 0, 0.4)';
    this.ctx.stroke();

    // Background track rail
    this.ctx.beginPath();
    this.ctx.arc(this.cx, this.cy, this.radius, startRad, endRad);
    this.ctx.lineWidth = this.trackWidth;
    this.ctx.lineCap = 'round';
    this.ctx.strokeStyle = 'rgba(255, 255, 255, 0.08)';
    this.ctx.stroke();

    // Segmented smooth color arc representing 2700K (Warm) to 6500K (Cool)
    const steps = 60;
    for (let i = 0; i < steps; i++) {
      const segStart = this.startAngleDeg + (i / steps) * this.totalSweepDeg;
      const segEnd = this.startAngleDeg + ((i + 1.2) / steps) * this.totalSweepDeg;
      const progress = i / (steps - 1); // 0 (Warm) to 1 (Cool)

      const color = LumaWhiteDial.getKelvinColor(this.minKelvin + progress * (this.maxKelvin - this.minKelvin));

      this.ctx.beginPath();
      this.ctx.arc(
        this.cx,
        this.cy,
        this.radius,
        (segStart * Math.PI) / 180,
        (segEnd * Math.PI) / 180
      );
      this.ctx.lineWidth = this.trackWidth - 4;
      this.ctx.lineCap = i === 0 || i === steps - 1 ? 'round' : 'butt';
      this.ctx.strokeStyle = color;
      this.ctx.stroke();
    }
  }

  bindEvents() {
    const container = this.canvas.parentElement;

    const handlePointerDown = (e) => {
      this.isDragging = true;
      this.handlePointerMove(e);
    };

    const handlePointerMove = (e) => {
      if (!this.isDragging && e.type !== 'click') return;

      const rect = this.canvas.getBoundingClientRect();
      const clientX = e.clientX ?? (e.touches && e.touches[0].clientX);
      const clientY = e.clientY ?? (e.touches && e.touches[0].clientY);

      if (clientX === undefined || clientY === undefined) return;

      const scaleX = this.width / rect.width;
      const scaleY = this.height / rect.height;

      const x = (clientX - rect.left) * scaleX;
      const y = (clientY - rect.top) * scaleY;

      const dx = x - this.cx;
      const dy = y - this.cy;

      let angle = (Math.atan2(dy, dx) * 180) / Math.PI;
      if (angle < 0) angle += 360; // 0 to 360

      // Map angle to progress [0, 1] within sweep [135, 405]
      let relAngle = angle;
      if (relAngle < 90) relAngle += 360; // handle wrap around 0/360

      if (relAngle < this.startAngleDeg) {
        relAngle = relAngle < 110 ? this.endAngleDeg : this.startAngleDeg;
      } else if (relAngle > this.endAngleDeg) {
        relAngle = relAngle > 425 ? this.startAngleDeg : this.endAngleDeg;
      }

      const progress = Math.max(0, Math.min(1, (relAngle - this.startAngleDeg) / this.totalSweepDeg));
      const kelvin = Math.round(this.minKelvin + progress * (this.maxKelvin - this.minKelvin));

      // Snap to nearest 50K for smooth clean control
      const snappedKelvin = Math.round(kelvin / 50) * 50;
      this.setKelvin(snappedKelvin, false);
    };

    const handlePointerUp = () => {
      if (this.isDragging) {
        this.isDragging = false;
        this.notifyChange(true);
      }
    };

    container.addEventListener('mousedown', handlePointerDown);
    window.addEventListener('mousemove', handlePointerMove);
    window.addEventListener('mouseup', handlePointerUp);

    container.addEventListener('touchstart', handlePointerDown, { passive: true });
    window.addEventListener('touchmove', handlePointerMove, { passive: false });
    window.addEventListener('touchend', handlePointerUp);
  }

  setKelvin(k, isFinal = true) {
    this.currentKelvin = Math.max(this.minKelvin, Math.min(this.maxKelvin, Math.round(k)));
    const progress = (this.currentKelvin - this.minKelvin) / (this.maxKelvin - this.minKelvin);
    const angleDeg = this.startAngleDeg + progress * this.totalSweepDeg;
    const rad = (angleDeg * Math.PI) / 180;

    // Update knob position
    const px = this.cx + this.radius * Math.cos(rad);
    const py = this.cy + this.radius * Math.sin(rad);

    const percentX = (px / this.width) * 100;
    const percentY = (py / this.height) * 100;

    this.knob.style.left = `${percentX}%`;
    this.knob.style.top = `${percentY}%`;

    const color = LumaWhiteDial.getKelvinColor(this.currentKelvin);
    this.knob.style.boxShadow = `0 4px 14px rgba(0, 0, 0, 0.7), 0 0 16px ${color}`;

    this.notifyChange(isFinal);
  }

  notifyChange(isFinal) {
    const mireds = Math.round(1000000 / this.currentKelvin);
    if (this.onTempChange) {
      this.onTempChange({
        kelvin: this.currentKelvin,
        mireds: mireds,
        label: LumaWhiteDial.getKelvinDescription(this.currentKelvin),
        color: LumaWhiteDial.getKelvinColor(this.currentKelvin),
        isFinal
      });
    }
  }

  static getKelvinDescription(k) {
    if (k <= 2900) return 'Warm White';
    if (k <= 3500) return 'Soft Warm';
    if (k <= 4500) return 'Neutral White';
    if (k <= 5500) return 'Daylight White';
    return 'Cool White';
  }

  static getKelvinColor(k) {
    // Return CSS color approximating blackbody radiation from 2700K to 6500K
    if (k <= 2700) return '#FFA734'; // Amber warm
    if (k <= 3000) return '#FFB74D';
    if (k <= 3500) return '#FFCC80';
    if (k <= 4000) return '#FFF3E0'; // Neutral cream
    if (k <= 4800) return '#FFFFFF'; // Pure daylight white
    if (k <= 5600) return '#EBF4FF'; // Slight cool
    return '#CEE4FF'; // 6500K cool sky white
  }
}
