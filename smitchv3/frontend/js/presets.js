/**
 * LUMA - Presets and Palette Manager
 * Handles default RGB & White presets + LocalStorage user presets
 */

const DEFAULT_PRESETS = [
  // White Presets
  { id: 'w-warm', type: 'white', name: 'Warm (2700K)', kelvin: 2700, color: '#FFA734' },
  { id: 'w-neutral', type: 'white', name: 'Neutral (4000K)', kelvin: 4000, color: '#FFF4E5' },
  { id: 'w-cool', type: 'white', name: 'Cool (6500K)', kelvin: 6500, color: '#CEE4FF' },

  // RGB Presets
  { id: 'rgb-red', type: 'rgb', name: 'Red', hue: 0, sat: 100, hex: '#FF0000', color: '#FF0000' },
  { id: 'rgb-orange', type: 'rgb', name: 'Orange', hue: 30, sat: 100, hex: '#FF8000', color: '#FF8000' },
  { id: 'rgb-yellow', type: 'rgb', name: 'Yellow', hue: 60, sat: 100, hex: '#FFFF00', color: '#FFFF00' },
  { id: 'rgb-green', type: 'rgb', name: 'Green', hue: 120, sat: 100, hex: '#00FF00', color: '#00FF00' },
  { id: 'rgb-cyan', type: 'rgb', name: 'Cyan', hue: 180, sat: 100, hex: '#00FFFF', color: '#00FFFF' },
  { id: 'rgb-blue', type: 'rgb', name: 'Blue', hue: 240, sat: 100, hex: '#0000FF', color: '#0000FF' },
  { id: 'rgb-purple', type: 'rgb', name: 'Purple', hue: 275, sat: 100, hex: '#8000FF', color: '#8000FF' },
  { id: 'rgb-pink', type: 'rgb', name: 'Pink', hue: 320, sat: 100, hex: '#FF0080', color: '#FF0080' },
];

class LumaPresetManager {
  constructor(containerId, onSelectPreset) {
    this.container = document.getElementById(containerId);
    this.onSelectPreset = onSelectPreset;
    this.storageKey = 'luma_custom_presets_v1';
    this.customPresets = this.loadCustomPresets();

    this.render();
  }

  loadCustomPresets() {
    try {
      const data = localStorage.getItem(this.storageKey);
      return data ? JSON.parse(data) : [];
    } catch (e) {
      return [];
    }
  }

  saveCustomPresets() {
    try {
      localStorage.setItem(this.storageKey, JSON.stringify(this.customPresets));
    } catch (e) {
      console.error('Failed to save custom presets:', e);
    }
  }

  addCustomPreset(preset) {
    const newPreset = {
      ...preset,
      id: 'custom-' + Date.now(),
      isCustom: true
    };
    this.customPresets.unshift(newPreset);
    this.saveCustomPresets();
    this.render();
  }

  deleteCustomPreset(id) {
    this.customPresets = this.customPresets.filter(p => p.id !== id);
    this.saveCustomPresets();
    this.render();
  }

  render() {
    this.container.innerHTML = '';

    const allPresets = [...this.customPresets, ...DEFAULT_PRESETS];

    allPresets.forEach(preset => {
      const chip = document.createElement('div');
      chip.className = 'preset-chip';
      chip.style.backgroundColor = preset.color || '#fff';
      chip.title = `${preset.name} (${preset.type.toUpperCase()})`;

      if (preset.isCustom) {
        const delBtn = document.createElement('span');
        delBtn.className = 'delete-swatch';
        delBtn.innerHTML = '&times;';
        delBtn.title = 'Delete preset';
        delBtn.addEventListener('click', (e) => {
          e.stopPropagation();
          this.deleteCustomPreset(preset.id);
        });
        chip.appendChild(delBtn);
      }

      chip.addEventListener('click', () => {
        if (this.onSelectPreset) {
          this.onSelectPreset(preset);
        }
      });

      this.container.appendChild(chip);
    });
  }
}
