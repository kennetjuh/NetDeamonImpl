/**
 * tools-card: the print hours and the number of swaps per tool of a 3D printer, with a bar that shows how the hours are divided.
 * Installed as /config/www/dashboard-cards/tools-card.js, see README.md in this folder.
 *
 * type: custom:tools-card
 * tools:
 *   - hours: sensor.printer_printtool_1_print_time
 *     swaps: sensor.printer_printtool_1      # optional, the entity with the attribute "swaps"
 *
 * Tap a tool for its details. Without the attribute the card shows only the hours.
 */
const STYLE = `
  ha-card { overflow: hidden; padding: 10px; }
  .bar { display: flex; gap: 2px; height: 10px; margin-bottom: 6px; border-radius: 5px; overflow: hidden; }
  .bar span { flex-basis: 0; background: var(--color); }
  .grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); }
  button {
    display: flex; align-items: center; gap: 8px; height: 38px; padding: 0 2px; border: 0; background: none; font: inherit; text-align: left;
    color: var(--primary-text-color); cursor: pointer; -webkit-tap-highlight-color: transparent;
  }
  button:focus-visible { outline: 2px solid var(--primary-color); outline-offset: -2px; }
  .number {
    display: flex; flex: none; align-items: center; justify-content: center; width: 22px; height: 22px; border-radius: 6px;
    font-size: 12px; font-weight: 700; color: #fff; background: var(--color); text-shadow: 0 0 2px rgba(0, 0, 0, 0.8);
  }
  .text { min-width: 0; line-height: 16px; white-space: nowrap; }
  .hours { font-size: 13px; }
  .swaps { font-size: 12px; color: var(--secondary-text-color); }
`;

const create = (tag, className, ...children) => {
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
class ToolsCard extends HTMLElement {
  setConfig(config) {
    if (!Array.isArray(config.tools) || config.tools.some((tool) => !tool.hours)) throw new Error("tools with hours are required");
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this._tools = config.tools.map((tool, index) => {
      const part = create("span");
      const hours = create("div", "hours");
      const swaps = create("div", "swaps");
      const el = create("button", "", create("span", "number", String(index + 1)), create("span", "text", hours, swaps));
      el.setAttribute("aria-label", `Tool ${index + 1}`);
      // The colours of the graphs of Home Assistant
      for (const item of [part, el]) item.style.setProperty("--color", `var(--color-${index + 1})`);
      el.addEventListener("click", () => this.dispatchEvent(new CustomEvent("hass-more-info", {
        detail: { entityId: tool.swaps ?? tool.hours }, bubbles: true, composed: true,
      })));
      return { ...tool, part, el, text: { hours, swaps } };
    });
    this._bar = create("div", "bar", ...this._tools.map(({ part }) => part));
    this.shadowRoot.replaceChildren(create("style", "", STYLE), create("ha-card", "", this._bar, create("div", "grid", ...this._tools.map(({ el }) => el))));
    if (this._hass) this.hass = this._hass;
  }

  set hass(hass) {
    this._hass = hass;
    if (this._bar) this._bar.style.display = setting(hass, "input_boolean.card_tools_bar", true) ? "" : "none";
    const showSwaps = setting(hass, "input_boolean.card_tools_swaps", true);
    for (const { hours, swaps, part, text } of this._tools ?? []) {
      const minutes = Math.round(parseFloat(hass.states[hours]?.state) * 60);
      const count = hass.states[swaps]?.attributes.swaps;
      part.style.flexGrow = minutes || 0;
      text.hours.textContent = Number.isFinite(minutes) ? `${Math.floor(minutes / 60)}h ${minutes % 60}m` : "–";
      text.swaps.textContent = count == null || !showSwaps ? "" : `${count} swaps`;
    }
  }

  getCardSize() {
    return 3;
  }
}

if (!customElements.get("tools-card")) {
  customElements.define("tools-card", ToolsCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "tools-card", name: "Tools", description: "Print hours and swaps per tool of a 3D printer" });
}
