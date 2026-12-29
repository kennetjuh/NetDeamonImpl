/**
 * selects-card: one row with a name on the left and one or more dropdowns (input_select, select) on the right.
 * Installed as /config/www/dashboard-cards/selects-card.js, see README.md in this folder.
 *
 * type: custom:selects-card
 * name: Fan
 * icon: mdi:fan
 * selects:
 *   - { entity: select.fan_mode, name: Mode }   # name is optional, a small label in the dropdown
 *   - { entity: select.fan_speed, name: Speed }
 *
 * Tap the name for the details of the first dropdown.
 */
const STYLE = `
  .row { display: flex; align-items: center; gap: 8px; height: calc(54px * var(--card-scale, 1)); padding: 0 12px 0 10px; }
  button {
    display: flex; flex: 1 0 auto; align-items: center; gap: 10px; height: 100%; padding: 0; border: 0; background: none;
    font: inherit; font-size: 14px; font-weight: 500; color: var(--primary-text-color); cursor: pointer;
    -webkit-tap-highlight-color: transparent;
  }
  button:focus-visible, select:focus-visible { outline: 2px solid var(--primary-color); }
  button ha-icon { width: 36px; display: flex; justify-content: center; --mdc-icon-size: 24px; color: var(--state-icon-color); }
  .select { position: relative; flex: 0 1 calc((100% - 100px) / var(--count)); max-width: 50%; min-width: 0; }
  .label { position: absolute; left: 12px; top: 4px; font-size: 10px; line-height: 12px; color: var(--secondary-text-color); pointer-events: none; }
  .select ha-icon { position: absolute; display: flex; right: 6px; top: 10px; --mdc-icon-size: 20px; pointer-events: none; }
  select {
    width: 100%; height: 40px; padding: 0 26px 0 12px; border: 0; border-radius: 10px; appearance: none;
    font: inherit; font-size: 14px; text-overflow: ellipsis; cursor: pointer;
    color: var(--primary-text-color); background: rgba(127, 127, 127, 0.18);
  }
  .label + select { padding-top: 13px; }
  option { color: var(--primary-text-color); background: var(--card-background-color); }
  select:disabled { opacity: 0.4; cursor: default; }
`;

const element = (tag, className, ...children) => {
  const el = document.createElement(tag);
  if (className) el.className = className;
  el.append(...children);
  return el;
};
const icon = (name) => {
  const el = element("ha-icon");
  el.icon = name;
  return el;
};

class SelectsCard extends HTMLElement {
  setConfig(config) {
    if (!config.selects?.length || config.selects.some((select) => !select.entity)) throw new Error("selects with an entity are required");
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this._selects = config.selects.map((select) => this._select(select));
    const button = element("button", "", icon(config.icon ?? "mdi:format-list-bulleted"), element("span", "", config.name ?? ""));
    button.addEventListener("click", () => this.dispatchEvent(
      new CustomEvent("hass-more-info", { detail: { entityId: config.selects[0].entity }, bubbles: true, composed: true })));
    const row = element("div", "row", button, ...this._selects.map(({ box }) => box));
    row.style.setProperty("--count", config.selects.length);
    this.shadowRoot.replaceChildren(element("style", "", STYLE), element("ha-card", "", row));
    if (this._hass) this.hass = this._hass;
  }

  _select({ entity, name }) {
    const el = element("select");
    el.setAttribute("aria-label", name ?? entity);
    const item = { entity, el, box: element("div", "select", ...(name ? [element("span", "label", name)] : []), el, icon("mdi:menu-down")) };
    el.addEventListener("change", () => this._choose(item));
    el.addEventListener("blur", () => this._update(item, true));
    return item;
  }

  set hass(hass) {
    this._hass = hass;
    for (const item of this._selects ?? []) this._update(item);
  }

  /** Shows the chosen option, but leaves the list alone while it is open. */
  _update(item, force = false) {
    const { entity, el } = item;
    if (!force && this.shadowRoot.activeElement === el) return;
    const state = this._hass?.states[entity];
    const options = state?.attributes.options ?? [];
    if (options.join("\n") !== item.options) {
      item.options = options.join("\n");
      el.replaceChildren(...options.map((o) => new Option(this._hass.formatEntityState(state, o), o)));
    }
    el.disabled = !state || state.state === "unavailable";
    el.value = state?.state ?? "";
  }

  async _choose(item) {
    try {
      await this._hass.callService(item.entity.split(".")[0], "select_option", { option: item.el.value }, { entity_id: item.entity });
    } catch {
      // Home Assistant shows the error itself
      this._update(item, true);
    }
  }

  getCardSize() {
    return 1;
  }
}

if (!customElements.get("selects-card")) {
  customElements.define("selects-card", SelectsCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "selects-card", name: "Dropdowns", description: "One row with a name and one or more dropdowns" });
}
