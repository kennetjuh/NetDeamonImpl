/**
 * values-card: compact table of values, several per row, each with an optional button or switch.
 * Installed as /config/www/dashboard-cards/values-card.js, see README.md in this folder.
 *
 * type: custom:values-card
 * title: Maintenance             # optional
 * columns: 2                     # optional, default 2; a shorter last row uses the whole width
 * low: { 15: var(--warning-color), 5: var(--error-color) }   # optional, colour of a number at or below each limit; a limit can also be an input_number
 * items:
 *   - entity: sensor.filter
 *     name: Filter               # optional
 *     icon: mdi:air-filter       # optional
 *     button:                    # optional, a normal Home Assistant action, also with confirmation
 *       name: Reset Filter
 *       icon: mdi:restore
 *       tap_action: { action: perform-action, perform_action: button.press, target: { entity_id: button.reset_filter } }
 *   - entity: sensor.error
 *     attribute: description     # optional, shown instead of the state
 *     fine: { state: "0", text: None }   # optional, short text for this state; every other state turns red
 *   - entity: input_text.next_run
 *     wide: true                 # optional, uses the whole row
 *     switch: { entity: input_boolean.skip_next_run, name: Skip }
 *
 * Tap a value for its details.
 */
const STYLE = `
  ha-card { overflow: hidden; }
  .title { display: flex; align-items: center; height: 40px; padding: 0 16px; font-size: 14px; font-weight: 500; border-bottom: 1px solid var(--divider-color); }
  .grid { display: flex; flex-wrap: wrap; gap: 1px; background: var(--divider-color); }
  .item {
    display: flex; align-items: center; gap: 4px; box-sizing: border-box; flex: 1 0 calc(100% / var(--columns) - 1px);
    min-width: 0; min-height: calc(48px * var(--card-scale, 1)); padding: 0 6px 0 12px; background: var(--card-background-color);
  }
  .wide { flex-basis: 100%; }
  button { border: 0; padding: 0; font: inherit; color: var(--primary-text-color); background: none; cursor: pointer; -webkit-tap-highlight-color: transparent; }
  button:focus-visible { outline: 2px solid var(--primary-color); outline-offset: -2px; }
  button:disabled { opacity: 0.4; cursor: default; }
  .value { display: flex; align-items: center; gap: 10px; flex: 1; min-width: 0; align-self: stretch; padding: 5px 0; text-align: left; }
  ha-state-icon { flex: none; --mdc-icon-size: 22px; color: var(--state-icon-color); }
  .text { min-width: 0; line-height: 17px; }
  .text div { overflow-wrap: anywhere; }
  .name { font-size: 14px; }
  .state { font-size: 12px; color: var(--secondary-text-color); }
  .colored ha-state-icon, .colored .state { color: var(--color); }
  .action { display: flex; flex: none; align-items: center; justify-content: center; width: 36px; height: 40px; --mdc-icon-size: 18px; color: var(--secondary-text-color); }
  .toggle { display: flex; flex: none; align-items: center; gap: 10px; align-self: stretch; padding: 0 6px; font-size: 14px; }
  .track { position: relative; width: 36px; height: 20px; border-radius: 10px; background: rgba(127, 127, 127, 0.4); transition: background 0.15s; }
  .track::after {
    content: ""; position: absolute; left: 2px; top: 2px; width: 16px; height: 16px; border-radius: 50%;
    background: var(--primary-text-color); transition: transform 0.15s;
  }
  .on .track { background: var(--primary-color); }
  .on .track::after { transform: translateX(16px); background: #fff; }
`;

const element = (tag, className, ...children) => {
  const el = document.createElement(tag);
  if (className) el.className = className;
  el.append(...children);
  return el;
};
const missing = (state) => !state || state.state === "unavailable";

class ValuesCard extends HTMLElement {
  setConfig(config) {
    if (!Array.isArray(config.items) || config.items.some((item) => !item.entity)) throw new Error("items with an entity are required");
    this._config = config;
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this._updates = [];
    const grid = element("div", "grid", ...config.items.map((item) => this._item(item)));
    grid.style.setProperty("--columns", config.columns ?? 2);
    const card = element("ha-card");
    if (config.title) card.append(element("div", "title", config.title));
    card.append(grid);
    this.shadowRoot.replaceChildren(element("style", "", STYLE), card);
    if (this._hass) this.hass = this._hass;
  }

  set hass(hass) {
    this._hass = hass;
    for (const update of this._updates ?? []) update(hass);
  }

  _item(config) {
    const icon = element("ha-state-icon");
    if (config.icon) icon.icon = config.icon;
    const name = element("div", "name");
    const value = element("div", "state");
    const main = element("button", "value", icon, element("span", "text", name, value));
    main.addEventListener("click", () => this._fire("hass-more-info", { entityId: config.entity }));
    this._updates.push((hass) => {
      const state = hass.states[config.entity];
      icon.hass = hass;
      icon.stateObj = state;
      name.textContent = config.name ?? state?.attributes.friendly_name ?? config.entity;
      value.textContent = this._value(config, state);
      const color = this._color(config, state);
      main.classList.toggle("colored", color !== undefined);
      main.style.setProperty("--color", color ?? "");
    });

    const item = element("div", config.wide ? "item wide" : "item", main);
    if (config.button) item.append(this._action(config.button));
    if (config.switch) item.append(this._switch(config.switch));
    return item;
  }

  _value({ attribute, fine }, state) {
    if (!state) return "–";
    if (fine && state.state === String(fine.state)) return fine.text;
    if (attribute && !missing(state)) {
      return state.attributes[attribute] == null ? "–" : this._hass.formatEntityAttributeValue(state, attribute);
    }
    return this._hass.formatEntityState(state);
  }

  _color({ fine }, state) {
    if (missing(state) || state.state === "unknown") return undefined;
    if (fine) return state.state === String(fine.state) ? undefined : "var(--error-color)";
    const limits = Object.entries(this._config.low ?? {})
      .map(([limit, color]) => [Number(this._hass.states[limit]?.state ?? limit), color]).sort(([a], [b]) => a - b);
    return limits.find(([limit]) => parseFloat(state.state) <= limit)?.[1];
  }

  /** Home Assistant itself carries out the action, including the confirmation. */
  _action(config) {
    const icon = element("ha-icon");
    icon.icon = config.icon;
    const el = element("button", "action", icon);
    el.title = config.name ?? "";
    el.setAttribute("aria-label", config.name ?? "");
    el.addEventListener("click", () => this._fire("hass-action", { config, action: "tap" }));
    return el;
  }

  _switch({ entity, name }) {
    const el = element("button", "toggle", element("span", "", name ?? ""), element("span", "track"));
    el.setAttribute("role", "switch");
    el.addEventListener("click", () => this._fire("hass-action", { config: { entity, tap_action: { action: "toggle" } }, action: "tap" }));
    this._updates.push((hass) => {
      const state = hass.states[entity];
      el.disabled = missing(state);
      el.classList.toggle("on", state?.state === "on");
      el.setAttribute("aria-checked", state?.state === "on");
    });
    return el;
  }

  _fire(type, detail) {
    this.dispatchEvent(new CustomEvent(type, { detail, bubbles: true, composed: true }));
  }

  getCardSize() {
    return Math.ceil((this._config?.items.length ?? 0) / (this._config?.columns ?? 2));
  }
}

if (!customElements.get("values-card")) {
  customElements.define("values-card", ValuesCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "values-card", name: "Values", description: "Compact table of values, several per row" });
}
