/**
 * entity-select-card: one row with an entity on the left and a dropdown (input_select, select) on the right.
 * Installed as /config/www/dashboard-cards/entity-select-card.js, see README.md in this folder.
 *
 * type: custom:entity-select-card
 * entity: climate.living_room
 * name: Thermostaat                                  # optional
 * attributes: [current_temperature, temperature]     # optional, shown instead of the state
 * select: input_select.heating_mode
 * button:                                            # optional, a second row in the same card
 *   name: Hervat schema
 *   icon: mdi:calendar-refresh
 *   tap_action: { action: perform-action, perform_action: button.press, target: { entity_id: button.resume } }
 *   conditions:                                      # optional, the row only shows while all of them are true
 *     - { entity: sensor.zone_mode, state: manual }
 *     - { entity: input_select.heating_mode, state: [Kids week, Vakantie] }
 *
 * Tap the entity for its details. A flame shows that a thermostat is heating.
 */
const STYLE = `
  .row { display: flex; align-items: center; gap: 8px; height: calc(54px * var(--card-scale, 1)); padding: 0 12px 0 10px; }
  .row[hidden] { display: none; }
  .row + .row { border-top: 1px solid var(--divider-color); }
  button {
    display: flex; align-items: center; gap: 10px; flex: 1 1 0; min-width: 0; height: 100%; padding: 0; border: 0;
    font: inherit; text-align: left; color: var(--primary-text-color); background: none; cursor: pointer;
    -webkit-tap-highlight-color: transparent;
  }
  button:focus-visible, select:focus-visible { outline: 2px solid var(--primary-color); }
  .icon { display: flex; flex: none; justify-content: center; width: 36px; --mdc-icon-size: 24px; color: var(--icon-color); }
  .action { --icon-color: var(--primary-color); font-size: 14px; font-weight: 500; }
  .text { min-width: 0; line-height: 18px; }
  .name { font-size: 14px; font-weight: 500; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .state { display: flex; align-items: center; gap: 4px; font-size: 12px; white-space: nowrap; }
  .state ha-icon { --mdc-icon-size: 14px; color: var(--state-climate-heat-color, #ff8100); }
  .state ha-icon[hidden] { display: none; }
  .select { position: relative; flex: 1 1 0; min-width: 0; }
  .select ha-icon { position: absolute; display: flex; right: 8px; top: 8px; --mdc-icon-size: 20px; pointer-events: none; }
  select {
    width: 100%; height: 36px; padding: 0 30px 0 12px; border: 0; border-radius: 10px; appearance: none;
    font: inherit; font-size: 14px; text-overflow: ellipsis; cursor: pointer;
    color: var(--primary-text-color); background: rgba(127, 127, 127, 0.18);
  }
  option { color: var(--primary-text-color); background: var(--card-background-color); }
  select:disabled { opacity: 0.4; cursor: default; }
`;

const TEMPLATE = `
  <style>${STYLE}</style>
  <ha-card>
    <div class="row">
      <button class="entity">
        <span class="icon"><ha-state-icon></ha-state-icon></span>
        <span class="text"><div class="name"></div><div class="state"><span></span><ha-icon icon="mdi:fire" hidden></ha-icon></div></span>
      </button>
      <span class="select"><select></select><ha-icon icon="mdi:menu-down"></ha-icon></span>
    </div>
    <div class="row" id="extra" hidden>
      <button class="action"><span class="icon"><ha-icon></ha-icon></span><span></span></button>
    </div>
  </ha-card>
`;

const missing = (state) => !state || state.state === "unavailable";

class EntitySelectCard extends HTMLElement {
  setConfig(config) {
    if (!config.entity || !config.select) throw new Error("entity and select are required");
    this._config = config;
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this.shadowRoot.innerHTML = TEMPLATE;
    this._entity = this._options = undefined;
    this._select = this.shadowRoot.querySelector("select");
    this._select.setAttribute("aria-label", config.select_name ?? config.select);
    this._select.addEventListener("change", () => this._choose());
    this._select.addEventListener("blur", () => this._updateSelect(true));
    this.shadowRoot.querySelector(".entity").addEventListener("click", () => this._fire("hass-more-info", { entityId: config.entity }));
    this._extra = this.shadowRoot.querySelector("#extra");
    if (config.button) {
      const button = this._extra.querySelector("button");
      button.querySelector("ha-icon").icon = config.button.icon;
      button.lastElementChild.textContent = config.button.name;
      // Home Assistant itself carries out the action
      button.addEventListener("click", () => this._fire("hass-action", { config: config.button, action: "tap" }));
    }
    if (this._hass) this.hass = this._hass;
  }

  _fire(type, detail) {
    this.dispatchEvent(new CustomEvent(type, { detail, bubbles: true, composed: true }));
  }

  set hass(hass) {
    this._hass = hass;
    if (!this._config) return;
    this._updateEntity();
    this._updateSelect();
    const { button } = this._config;
    this._extra.hidden = !button || !(button.conditions ?? []).every(({ entity, state }) =>
      [state].flat().includes(hass.states[entity]?.state));
  }

  _updateEntity() {
    const { entity, name, attributes = [] } = this._config;
    const state = this._hass.states[entity];
    if (state === this._entity && state) return;
    this._entity = state;
    const find = (selector) => this.shadowRoot.querySelector(selector);
    const icon = find("ha-state-icon");
    icon.hass = this._hass;
    icon.stateObj = state;
    find(".icon").style.setProperty("--icon-color", missing(state)
      ? "var(--state-unavailable-color)"
      : `var(--state-${entity.split(".")[0]}-${state.state}-color, var(--state-icon-color))`);
    find(".name").textContent = name ?? state?.attributes.friendly_name ?? entity;
    const values = missing(state) ? [] : attributes.filter((a) => state.attributes[a] != null)
      .map((a) => this._hass.formatEntityAttributeValue(state, a));
    find(".state span").textContent = values.join(" · ") || (state ? this._hass.formatEntityState(state) : "–");
    find(".state ha-icon").hidden = state?.attributes.hvac_action !== "heating";
  }

  /** Shows the chosen option, but leaves the list alone while it is open. */
  _updateSelect(force = false) {
    const state = this._hass?.states[this._config.select];
    if (!force && this.shadowRoot.activeElement === this._select) return;
    const options = state?.attributes.options ?? [];
    if (options.join("\n") !== this._options) {
      this._options = options.join("\n");
      this._select.replaceChildren(...options.map((o) => new Option(this._hass.formatEntityState(state, o), o)));
    }
    this._select.disabled = missing(state);
    this._select.value = state?.state ?? "";
  }

  async _choose() {
    const { select } = this._config;
    const option = this._select.value;
    try {
      await this._hass.callService(select.split(".")[0], "select_option", { option }, { entity_id: select });
    } catch {
      // Home Assistant shows the error itself
      this._updateSelect(true);
    }
  }

  getCardSize() {
    return 1;
  }
}

if (!customElements.get("entity-select-card")) {
  customElements.define("entity-select-card", EntitySelectCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "entity-select-card", name: "Entity with dropdown", description: "One row with an entity and a dropdown" });
}
