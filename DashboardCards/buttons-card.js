/**
 * buttons-card: low buttons with the icon next to the name, in one card.
 * Installed as /config/www/dashboard-cards/buttons-card.js, see README.md in this folder.
 *
 * type: custom:buttons-card
 * columns: 3                     # optional, default 3; a shorter last row uses the whole width
 * height: 40                    # optional, height of a row, default 54 (as high as a tile card)
 * buttons:
 *   - name: Boven
 *     icon: mdi:home-floor-1
 *     tap_action: { action: navigate, navigation_path: /dashboard-homecontrol/boven }
 *   - entity: switch.radio       # name and icon come from the entity, coloured while it is on
 *   - entity: input_select.reboot
 *     name: Reboot
 *     colors: { Running: var(--warning-color), Failed: var(--error-color) }  # icon colour per state
 *     show_state: [Running, Failed]                                          # states shown behind the name
 *
 * Actions are the normal Home Assistant actions, also with confirmation. An entity toggles by default,
 * and a long press opens its details.
 */
const STYLE = `
  ha-card { overflow: hidden; }
  .grid { display: flex; flex-wrap: wrap; gap: 1px; background: var(--divider-color); }
  button {
    display: flex; align-items: center; justify-content: center; gap: 6px; box-sizing: border-box;
    flex: 1 0 calc(100% / var(--columns) - 1px); min-width: 0; height: calc(var(--height) * var(--card-scale, 1)); padding: 0 6px;
    font: inherit; font-size: 14px; color: var(--primary-text-color); background: var(--card-background-color);
    border: 0; cursor: pointer; user-select: none; -webkit-user-select: none; -webkit-touch-callout: none;
    touch-action: manipulation; -webkit-tap-highlight-color: transparent;
  }
  button:active, button:focus-visible { background: var(--secondary-background-color); outline: none; }
  button:disabled { opacity: 0.4; cursor: default; }
  .name { display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2; overflow: hidden; line-height: 17px; text-wrap: balance; }
  ha-state-icon, ha-icon { flex: none; --mdc-icon-size: 22px; color: var(--state-icon-color); }
  .on ha-state-icon, .on ha-icon { color: var(--card-on-color, var(--state-active-color, #ffc107)); }
  .colored ha-state-icon, .colored .state { color: var(--color); }
  .state:not(:empty)::before { content: " · "; }
`;

/** A setting of the dashboard Card settings, or the default while it does not exist. */
const setting = (hass, id, fallback) => {
  const value = hass?.states[id]?.state;
  if (value === undefined || value === "unavailable" || value === "unknown") return fallback;
  return typeof fallback === "number" ? Number(value) : typeof fallback === "boolean" ? value === "on" : value;
};
class ButtonsCard extends HTMLElement {
  setConfig(config) {
    if (!Array.isArray(config.buttons)) throw new Error("buttons is required");
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this._columns = config.columns ?? 3;
    this._items = config.buttons.map((button) => this._button(button));

    const style = document.createElement("style");
    style.textContent = STYLE;
    const card = document.createElement("ha-card");
    const grid = document.createElement("div");
    grid.className = "grid";
    grid.style.setProperty("--columns", this._columns);
    grid.style.setProperty("--height", `${config.height ?? 54}px`);
    grid.append(...this._items.map((item) => item.el));
    card.append(grid);
    this.shadowRoot.replaceChildren(style, card);
    if (this._hass) this.hass = this._hass;
  }

  _button(config) {
    const actions = {
      ...config,
      tap_action: config.tap_action ?? { action: "toggle" },
      hold_action: config.hold_action ?? { action: config.entity ? "more-info" : "none" },
    };
    const el = document.createElement("button");
    const icon = document.createElement(config.entity ? "ha-state-icon" : "ha-icon");
    if (config.icon) icon.icon = config.icon;
    const name = document.createElement("span");
    name.className = "name";
    const text = document.createElement("span");
    text.textContent = config.name ?? "";
    const stateText = document.createElement("span");
    stateText.className = "state";
    name.append(text, stateText);
    el.append(icon, name);

    let timer;
    let held = false;
    el.addEventListener("pointerdown", () => {
      held = false;
      timer = setTimeout(() => { held = true; this._action(actions, "hold"); }, setting(this._hass, "input_number.card_long_press", 500));
    });
    for (const type of ["pointerup", "pointerleave", "pointercancel"]) el.addEventListener(type, () => clearTimeout(timer));
    el.addEventListener("contextmenu", (e) => e.preventDefault());
    el.addEventListener("click", () => { if (!held) this._action(actions, "tap"); held = false; });
    return { el, icon, text, stateText, config, shown: undefined };
  }

  /** Home Assistant itself carries out the action, including the confirmation. */
  _action(config, action) {
    this.dispatchEvent(new CustomEvent("hass-action", { detail: { config, action }, bubbles: true, composed: true }));
  }

  set hass(hass) {
    this._hass = hass;
    for (const item of this._items ?? []) {
      if (!item.config.entity) continue;
      const state = hass.states[item.config.entity];
      if (state === item.shown && state) continue;
      item.shown = state;
      item.icon.hass = hass;
      item.icon.stateObj = state;
      item.text.textContent = item.config.name ?? state?.attributes.friendly_name ?? item.config.entity;
      item.el.disabled = !state || state.state === "unavailable";
      item.el.classList.toggle("on", state?.state === "on");
      const color = item.config.colors?.[state?.state];
      item.el.classList.toggle("colored", color !== undefined);
      item.el.style.setProperty("--color", color ?? "");
      item.stateText.textContent = item.config.show_state?.includes(state?.state) ? hass.formatEntityState(state) : "";
    }
  }

  getCardSize() {
    return Math.ceil((this._items?.length ?? 0) / (this._columns ?? 3));
  }
}

if (!customElements.get("buttons-card")) {
  customElements.define("buttons-card", ButtonsCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "buttons-card", name: "Buttons", description: "Low buttons with the icon next to the name" });
}
