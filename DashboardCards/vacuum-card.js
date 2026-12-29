/**
 * vacuum-card: a robot vacuum in one row: name, state and battery, and the buttons start/pause, stop, dock and locate.
 * Installed as /config/www/dashboard-cards/vacuum-card.js, see README.md in this folder.
 *
 * type: custom:vacuum-card
 * entity: vacuum.robot
 * name: Robot                    # optional
 * battery: sensor.robot_battery  # optional
 *
 * Tap the name for the details.
 */
const STYLE = `
  .row { display: flex; align-items: center; gap: 6px; height: calc(54px * var(--card-scale, 1)); padding: 0 10px; }
  button { border: 0; font: inherit; color: var(--primary-text-color); cursor: pointer; -webkit-tap-highlight-color: transparent; }
  button:disabled { opacity: 0.35; cursor: default; }
  button:focus-visible { outline: 2px solid var(--primary-color); }
  .entity { display: flex; align-items: center; gap: 10px; flex: 1; min-width: 0; height: 100%; padding: 0; text-align: left; background: none; }
  .icon { display: flex; flex: none; justify-content: center; width: 36px; --mdc-icon-size: 24px; color: var(--icon-color); }
  .text { min-width: 0; line-height: 18px; }
  .name, .state { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .name { font-size: 14px; font-weight: 500; }
  .state { font-size: 12px; }
  .command {
    display: flex; flex: none; align-items: center; justify-content: center; width: 40px; height: 36px; padding: 0;
    border-radius: 10px; background: rgba(127, 127, 127, 0.18); --mdc-icon-size: 20px;
  }
`;

const TEMPLATE = `
  <style>${STYLE}</style>
  <ha-card>
    <div class="row">
      <button class="entity">
        <span class="icon"><ha-state-icon></ha-state-icon></span>
        <span class="text"><div class="name"></div><div class="state"></div></span>
      </button>
    </div>
  </ha-card>
`;

const missing = (state) => !state || state.state === "unavailable";

/** Per button the icon, name and service that fit the current state; no service means that the button does nothing now. */
const COMMANDS = [
  (state) => (state === "cleaning" ? ["mdi:pause", "Pause", "pause"] : ["mdi:play", "Start", "start"]),
  (state) => ["mdi:stop", "Stop", state !== "docked" && "stop"],
  (state) => ["mdi:home-import-outline", "Return to dock", state !== "returning" && "return_to_base"],
  () => ["mdi:map-marker", "Locate", "locate"],
];

class VacuumCard extends HTMLElement {
  setConfig(config) {
    if (!config.entity) throw new Error("entity is required");
    this._config = config;
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this.shadowRoot.innerHTML = TEMPLATE;
    this.shadowRoot.querySelector(".entity").addEventListener("click", () => this.dispatchEvent(
      new CustomEvent("hass-more-info", { detail: { entityId: config.entity }, bubbles: true, composed: true })));
    this._commands = COMMANDS.map((command) => {
      const el = document.createElement("button");
      el.className = "command";
      const icon = document.createElement("ha-icon");
      el.append(icon);
      el.addEventListener("click", () => this._call(command(this._hass.states[config.entity]?.state)[2]));
      return { el, icon, command };
    });
    this.shadowRoot.querySelector(".row").append(...this._commands.map(({ el }) => el));
    if (this._hass) this.hass = this._hass;
  }

  set hass(hass) {
    this._hass = hass;
    if (!this._config) return;
    const { entity, name, battery } = this._config;
    const state = hass.states[entity];
    const find = (selector) => this.shadowRoot.querySelector(selector);
    const icon = find("ha-state-icon");
    icon.hass = hass;
    icon.stateObj = state;
    find(".icon").style.setProperty("--icon-color", missing(state)
      ? "var(--state-unavailable-color)"
      : `var(--state-vacuum-${state.state}-color, var(--state-icon-color))`);
    find(".name").textContent = name ?? state?.attributes.friendly_name ?? entity;
    const charge = hass.states[battery];
    find(".state").textContent = [state, charge].filter(Boolean).map((s) => hass.formatEntityState(s)).join(" · ") || "–";
    for (const { el, icon: commandIcon, command } of this._commands) {
      const [image, label, service] = command(state?.state);
      commandIcon.icon = image;
      el.title = label;
      el.setAttribute("aria-label", label);
      el.disabled = missing(state) || !service;
    }
  }

  async _call(service) {
    if (!service) return;
    try {
      await this._hass.callService("vacuum", service, {}, { entity_id: this._config.entity });
    } catch {
      // Home Assistant shows the error itself
    }
  }

  getCardSize() {
    return 1;
  }
}

if (!customElements.get("vacuum-card")) {
  customElements.define("vacuum-card", VacuumCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "vacuum-card", name: "Vacuum", description: "A robot vacuum with its buttons in one row" });
}
