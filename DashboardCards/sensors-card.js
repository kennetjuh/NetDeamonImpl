/**
 * sensors-card: groups of binary sensors, one row per group. A sensor lights up and shows its state while it is on (or always, a setting).
 * Installed as /config/www/dashboard-cards/sensors-card.js, see README.md in this folder.
 *
 * type: custom:sensors-card
 * groups:
 *   - name: Doors
 *     entities:
 *       - { entity: binary_sensor.front_door, name: Front }
 *
 * A sensor that is unavailable turns red. Tap a sensor for its details.
 */
const STYLE = `
  ha-card { padding: 2px 16px; }
  .group { display: flex; align-items: flex-start; gap: 8px; padding: 7px 0; }
  .group + .group { border-top: 1px solid var(--divider-color); }
  .name { flex: 0 0 56px; font-size: 14px; font-weight: 500; line-height: 34px; }
  .items { display: flex; flex: 1; flex-wrap: wrap; gap: 6px; min-width: 0; }
  button {
    display: inline-flex; align-items: center; gap: 4px; box-sizing: border-box; height: calc(34px * var(--card-scale, 1)); padding: 0 10px 0 7px;
    border: 0; border-radius: 8px; font: inherit; font-size: 13px; white-space: nowrap; cursor: pointer;
    color: var(--primary-text-color); background: rgba(127, 127, 127, 0.18); -webkit-tap-highlight-color: transparent;
  }
  button:focus-visible { outline: 2px solid var(--primary-color); }
  ha-state-icon { --mdc-icon-size: 20px; color: var(--state-icon-color); }
  .on { background: var(--card-on-fill, rgba(255, 193, 7, 0.22)); }
  .on ha-state-icon { color: var(--card-on-color, var(--state-active-color, #ffc107)); }
  .missing, .missing ha-state-icon { color: var(--error-color); }
`;

const element = (tag, className, ...children) => {
  const el = document.createElement(tag);
  if (className) el.className = className;
  el.append(...children);
  return el;
};

/** A setting of the dashboard Card settings, or the default while it does not exist. */
const setting = (hass, id, fallback) => {
  const value = hass?.states[id]?.state;
  if (value === undefined || value === "unavailable" || value === "unknown") return fallback;
  return typeof fallback === "number" ? Number(value) : typeof fallback === "boolean" ? value === "on" : value;
};
class SensorsCard extends HTMLElement {
  setConfig(config) {
    if (!Array.isArray(config.groups)) throw new Error("groups is required");
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this._sensors = [];
    this.shadowRoot.replaceChildren(element("style", "", STYLE), element("ha-card", "", ...config.groups.map(({ name, entities }) =>
      element("div", "group", element("span", "name", name), element("div", "items", ...entities.map((sensor) => this._sensor(sensor)))))));
    if (this._hass) this.hass = this._hass;
  }

  _sensor(config) {
    const icon = element("ha-state-icon");
    if (config.icon) icon.icon = config.icon;
    const text = element("span");
    const el = element("button", "", icon, text);
    el.addEventListener("click", () => this.dispatchEvent(
      new CustomEvent("hass-more-info", { detail: { entityId: config.entity }, bubbles: true, composed: true })));
    this._sensors.push({ config, icon, text, el });
    return el;
  }

  set hass(hass) {
    this._hass = hass;
    for (const { config, icon, text, el } of this._sensors ?? []) {
      const state = hass.states[config.entity];
      const name = config.name ?? state?.attributes.friendly_name ?? config.entity;
      const missing = !state || ["unavailable", "unknown"].includes(state.state);
      const on = state?.state === "on";
      icon.hass = hass;
      icon.stateObj = state;
      el.classList.toggle("on", on);
      el.classList.toggle("missing", missing);
      text.textContent = on || missing || setting(hass, "input_boolean.card_sensors_always_state", false) ? `${name} · ${state ? hass.formatEntityState(state) : "–"}` : name;
      el.title = state ? hass.formatEntityState(state) : "";
    }
  }

  getCardSize() {
    return this._sensors?.length ? 3 : 1;
  }
}

if (!customElements.get("sensors-card")) {
  customElements.define("sensors-card", SensorsCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "sensors-card", name: "Sensors", description: "Groups of binary sensors, one row per group" });
}
