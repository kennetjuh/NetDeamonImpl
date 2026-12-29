/**
 * radio-card: the radio in one row: on/off, the station and the volume.
 * Installed as /config/www/dashboard-cards/radio-card.js, see README.md in this folder.
 *
 * type: custom:radio-card
 * switch: switch.radio
 * station: input_select.radio_station
 * volume: number.speakers_volume      # only shown while the radio is on
 *
 * The volume changes when the slider is released. Scrolling the page over the slider does not change it.
 */
const STYLE = `
  .row { display: flex; align-items: center; gap: 8px; height: calc(54px * var(--card-scale, 1)); padding: 0 12px 0 10px; }
  button {
    display: flex; flex: none; align-items: center; gap: 10px; height: 100%; padding: 0; border: 0; background: none; cursor: pointer;
    font: inherit; font-size: 14px; font-weight: 500; color: var(--primary-text-color); -webkit-tap-highlight-color: transparent;
  }
  button:disabled, select:disabled { opacity: 0.4; cursor: default; }
  button:focus-visible, select:focus-visible, .volume:focus-visible { outline: 2px solid var(--primary-color); }
  .circle { display: flex; align-items: center; justify-content: center; width: 36px; height: 36px; border-radius: 50%; background: rgba(127, 127, 127, 0.18); color: var(--state-icon-color); }
  .on .circle { background: var(--card-on-fill, rgba(255, 193, 7, 0.22)); color: var(--card-on-color, var(--state-active-color, #ffc107)); }
  .off button { flex: 1 1 0; }
  .on .name, .off .volume { display: none; }
  .station { position: relative; flex: 1 1 0; min-width: 0; }
  .on .station { flex-grow: 1.3; }
  .station ha-icon { position: absolute; display: flex; right: 6px; top: 8px; --mdc-icon-size: 20px; pointer-events: none; }
  select {
    width: 100%; height: 36px; padding: 0 26px 0 12px; border: 0; border-radius: 10px; appearance: none;
    font: inherit; font-size: 14px; text-overflow: ellipsis; cursor: pointer;
    color: var(--primary-text-color); background: rgba(127, 127, 127, 0.18);
  }
  option { color: var(--primary-text-color); background: var(--card-background-color); }
  .volume {
    position: relative; flex: 1 1 0; min-width: 0; height: 36px; border-radius: 10px; overflow: hidden; cursor: pointer;
    background: rgba(127, 127, 127, 0.18); touch-action: pan-y; user-select: none; -webkit-user-select: none;
  }
  .fill { position: absolute; inset: 0 auto 0 0; background: var(--state-icon-color); }
  .value { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; gap: 4px; font-size: 13px; --mdc-icon-size: 16px; }
`;

const TEMPLATE = `
  <style>${STYLE}</style>
  <ha-card>
    <div class="row off">
      <button><span class="circle"><ha-icon icon="mdi:radio"></ha-icon></span><span class="name">Radio</span></button>
      <span class="station"><select aria-label="Station"></select><ha-icon icon="mdi:menu-down"></ha-icon></span>
      <div class="volume" role="slider" tabindex="0" aria-label="Volume">
        <div class="fill"></div><div class="value"><ha-icon icon="mdi:volume-high"></ha-icon><span></span></div>
      </div>
    </div>
  </ha-card>
`;

const DRAG_PX = 6;
const missing = (state) => !state || ["unavailable", "unknown"].includes(state.state);

/** A setting of the dashboard Card settings, or the default while it does not exist. */
const setting = (hass, id, fallback) => {
  const value = hass?.states[id]?.state;
  if (value === undefined || value === "unavailable" || value === "unknown") return fallback;
  return typeof fallback === "number" ? Number(value) : typeof fallback === "boolean" ? value === "on" : value;
};
class RadioCard extends HTMLElement {
  setConfig(config) {
    if (!config.switch || !config.station || !config.volume) throw new Error("switch, station and volume are required");
    this._config = config;
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this.shadowRoot.innerHTML = TEMPLATE;
    const find = (selector) => this.shadowRoot.querySelector(selector);
    this._row = find(".row");
    this._button = find("button");
    this._select = find("select");
    this._slider = find(".volume");
    this._options = undefined;
    this._dragged = undefined;
    this._button.addEventListener("click", () => this._call(config.switch, "toggle"));
    this._select.addEventListener("change", () => this._call(config.station, "select_option", { option: this._select.value }));
    this._select.addEventListener("blur", () => this._update());
    this._listen();
    if (this._hass) this._update();
  }

  set hass(hass) {
    this._hass = hass;
    if (this._config) this._update();
  }

  _update() {
    const { switch: power, station, volume } = this._config;
    const states = this._hass.states;
    const on = states[power]?.state === "on";
    this._row.classList.toggle("on", on);
    this._row.classList.toggle("off", !on);
    this._button.disabled = missing(states[power]);
    this._button.setAttribute("aria-label", "Radio");
    this._button.setAttribute("aria-pressed", on);

    const select = this._select;
    if (this.shadowRoot.activeElement !== select) {
      const options = states[station]?.attributes.options ?? [];
      if (options.join("\n") !== this._options) {
        this._options = options.join("\n");
        select.replaceChildren(...options.map((o) => new Option(o, o)));
      }
      select.value = states[station]?.state ?? "";
    }
    select.disabled = missing(states[station]);

    if (this._dragged === undefined) this._show(missing(states[volume]) ? 0 : Number(states[volume].state));
  }

  _show(value) {
    this._value = value;
    this._slider.querySelector(".fill").style.width = `${Math.min(100, (100 * value) / this._max())}%`;
    this._slider.querySelector(".value span").textContent = `${Math.round(value)}%`;
    this._slider.setAttribute("aria-valuenow", value);
    this._slider.setAttribute("aria-valuemax", this._max());
  }

  /** The volume at the right end of the slider. */
  _max() {
    return setting(this._hass, "input_number.card_radio_max_volume", 100);
  }

  _listen() {
    const slider = this._slider;
    let start;
    const at = (e) => {
      const box = slider.getBoundingClientRect();
      return Math.round(Math.min(1, Math.max(0, (e.clientX - box.left) / box.width)) * this._max());
    };
    slider.addEventListener("pointerdown", (e) => {
      if (e.button !== 0) return;
      start = e.clientX;
      slider.setPointerCapture(e.pointerId);
    });
    slider.addEventListener("pointermove", (e) => {
      if (start === undefined || (this._dragged === undefined && Math.abs(e.clientX - start) < DRAG_PX)) return;
      this._dragged = at(e);
      this._show(this._dragged);
    });
    slider.addEventListener("pointerup", (e) => {
      if (start === undefined) return;
      start = undefined;
      this._setVolume(at(e));
    });
    // The page is being scrolled: back to the real volume
    slider.addEventListener("pointercancel", () => {
      start = this._dragged = undefined;
      this._update();
    });
    slider.addEventListener("keydown", (e) => {
      const step = { ArrowRight: 5, ArrowUp: 5, ArrowLeft: -5, ArrowDown: -5 }[e.key];
      if (!step) return;
      e.preventDefault();
      this._setVolume(Math.min(this._max(), Math.max(0, this._value + step)));
    });
  }

  async _setVolume(value) {
    this._dragged = value;
    this._show(value);
    await this._call(this._config.volume, "set_value", { value });
    this._dragged = undefined;
  }

  async _call(entity, service, data = {}) {
    try {
      await this._hass.callService(entity.split(".")[0], service, data, { entity_id: entity });
    } catch {
      // Home Assistant shows the error itself
      this._dragged = undefined;
      this._update();
    }
  }

  getCardSize() {
    return 1;
  }
}

if (!customElements.get("radio-card")) {
  customElements.define("radio-card", RadioCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "radio-card", name: "Radio", description: "On/off, station and volume in one row" });
}
