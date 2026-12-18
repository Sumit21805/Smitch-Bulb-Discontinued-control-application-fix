/**
 * LUMA - Interactive RGB Colour Wheel
 * Conical Hue + Radial Saturation Canvas Renderer
 * Resembles the reference wheel with 0° Red at top, rotating clockwise.
 */

class LumaColorWheel {
  constructor(canvasId, pointerId, onColorChange, options = {}) {
    this.canvas = document.getElementById(canvasId);
    this.ctx = this.canvas.getContext('2d');
    this.pointer = document.getElementById(pointerId);
    this.onColorChange = onColorChange;

    this.width = this.canvas.width;
    this.height = this.canvas.height;
    this.cx = this.width / 2;
    this.cy = this.height / 2;
    this.radius = (this.width / 2) - 4; // slight padding for anti-aliasing

    this.isDragging = false;
    this.currentHue = 220;
    this.currentSat = 100;

    this.initWheel();
    this.bindEvents();
    this.setColor(this.currentHue, this.currentSat, Boolean(options.notifyOnInit));
  }

  initWheel() {
    // Generate image data for pixel-perfect smooth conical + radial wheel
    const imgData = this.ctx.createImageData(this.width, this.height);
    const data = imgData.data;

    for (let y = 0; y < this.height; y++) {
      for (let x = 0; x < this.width; x++) {
        const dx = x - this.cx;
        const dy = y - this.cy;
        const dist = Math.sqrt(dx * dx + dy * dy);
        const index = (y * this.width + x) * 4;

        if (dist <= this.radius) {
          // Angle 0 at top (12 o'clock), rotating clockwise
          let angle = Math.atan2(dy, dx) * (180 / Math.PI) + 90;
          if (angle < 0) angle += 360;

          // Saturation: 0 at center (white tint), 1 at outer boundary (vivid hue)
          // We apply a slight gamma curve for a vibrant, visually uniform spread
          const sat = Math.min(1.0, dist / this.radius);

          // Convert HSV(angle, sat, 1.0) to RGB
          const rgb = LumaColorWheel.hsvToRgb(angle, sat, 1.0);

          // Anti-aliasing at outer edge
          let alpha = 255;
          if (dist > this.radius - 1.5) {
            alpha = Math.round(255 * (this.radius - dist) / 1.5);
            alpha = Math.max(0, Math.min(255, alpha));
          }

          data[index] = rgb.r;
          data[index + 1] = rgb.g;
          data[index + 2] = rgb.b;
          data[index + 3] = alpha;
        } else {
          data[index + 3] = 0; // Transparent outside circle
        }
      }
    }

    this.ctx.putImageData(imgData, 0, 0);

    // Add subtle inner border highlight
    this.ctx.beginPath();
    this.ctx.arc(this.cx, this.cy, this.radius, 0, Math.PI * 2);
    this.ctx.lineWidth = 1.5;
    this.ctx.strokeStyle = 'rgba(255, 255, 255, 0.15)';
    this.ctx.stroke();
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

      // Scale coordinates to internal canvas resolution
      const scaleX = this.width / rect.width;
      const scaleY = this.height / rect.height;

      const x = (clientX - rect.left) * scaleX;
      const y = (clientY - rect.top) * scaleY;

      const dx = x - this.cx;
      const dy = y - this.cy;
      const dist = Math.sqrt(dx * dx + dy * dy);

      // Calculate Hue (0 deg at top, clockwise)
      let angle = Math.atan2(dy, dx) * (180 / Math.PI) + 90;
      if (angle < 0) angle += 360;

      // Clamp distance to radius for saturation
      const clampedDist = Math.min(this.radius, dist);
      const sat = (clampedDist / this.radius) * 100;

      this.currentHue = Math.round(angle);
      this.currentSat = Math.round(sat);

      this.updatePointerPosition(clampedDist, angle, rect);
      this.notifyColorChange(false);
    };

    const handlePointerUp = () => {
      if (this.isDragging) {
        this.isDragging = false;
        this.notifyColorChange(true); // final commit
      }
    };

    container.addEventListener('mousedown', handlePointerDown);
    window.addEventListener('mousemove', handlePointerMove);
    window.addEventListener('mouseup', handlePointerUp);

    container.addEventListener('touchstart', handlePointerDown, { passive: true });
    window.addEventListener('touchmove', handlePointerMove, { passive: false });
    window.addEventListener('touchend', handlePointerUp);
  }

  updatePointerPosition(dist, angleDeg, rect) {
    // Convert angle & dist back to screen/CSS coordinates
    const rad = (angleDeg - 90) * (Math.PI / 180);
    const canvasPxX = this.cx + dist * Math.cos(rad);
    const canvasPxY = this.cy + dist * Math.sin(rad);

    // Convert to percentage of container
    const percentX = (canvasPxX / this.width) * 100;
    const percentY = (canvasPxY / this.height) * 100;

    this.pointer.style.left = `${percentX}%`;
    this.pointer.style.top = `${percentY}%`;

    const rgb = LumaColorWheel.hsvToRgb(this.currentHue, this.currentSat / 100, 1.0);
    this.pointer.style.backgroundColor = `rgb(${rgb.r}, ${rgb.g}, ${rgb.b})`;
  }

  setColor(hue, sat, isFinal = true) {
    this.currentHue = Math.max(0, Math.min(360, Math.round(hue)));
    this.currentSat = Math.max(0, Math.min(100, Math.round(sat)));

    const dist = (this.currentSat / 100) * this.radius;
    this.updatePointerPosition(dist, this.currentHue);

    if (this.onColorChange) {
      const rgb = LumaColorWheel.hsvToRgb(this.currentHue, this.currentSat / 100, 1.0);
      const hex = LumaColorWheel.rgbToHex(rgb.r, rgb.g, rgb.b);
      this.onColorChange({
        hue: this.currentHue,
        sat: this.currentSat,
        rgb,
        hex,
        isFinal
      });
    }
  }

  notifyColorChange(isFinal) {
    if (this.onColorChange) {
      const rgb = LumaColorWheel.hsvToRgb(this.currentHue, this.currentSat / 100, 1.0);
      const hex = LumaColorWheel.rgbToHex(rgb.r, rgb.g, rgb.b);
      this.onColorChange({
        hue: this.currentHue,
        sat: this.currentSat,
        rgb,
        hex,
        isFinal
      });
    }
  }

  static hsvToRgb(h, s, v) {
    let r, g, b;
    const i = Math.floor((h / 60) % 6);
    const f = (h / 60) - i;
    const p = v * (1 - s);
    const q = v * (1 - f * s);
    const t = v * (1 - (1 - f) * s);

    switch (i) {
      case 0: r = v; g = t; b = p; break;
      case 1: r = q; g = v; b = p; break;
      case 2: r = p; g = v; b = t; break;
      case 3: r = p; g = q; b = v; break;
      case 4: r = t; g = p; b = v; break;
      case 5: r = v; g = p; b = q; break;
      default: r = 0; g = 0; b = 0;
    }

    return {
      r: Math.round(r * 255),
      g: Math.round(g * 255),
      b: Math.round(b * 255)
    };
  }

  static rgbToHex(r, g, b) {
    const toHex = (n) => n.toString(16).padStart(2, '0').toUpperCase();
    return `#${toHex(r)}${toHex(g)}${toHex(b)}`;
  }
}
