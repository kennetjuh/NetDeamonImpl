/**
 * settings-card: a group of settings in one compact card. The kind of control follows from the entity: on/off is a button
 * that lights up, a number and a time are an input box, a choice is a dropdown, and a button carries out its action.
 * Installed as /config/www/dashboard-cards/settings-card.js, see README.md in this folder.
 *
 * type: custom:settings-card
 * title: Waste
 * icon: mdi:trash-can            # optional
 * items:                         # optional: controls next to the title
 *   - { entity: input_boolean.waste_remind, name: Remind }
 * columns: [Sun, Light]          # optional: names above the boxes at the right, instead of above each box
 * rows:                          # optional
 *   - items:                     # without a name the controls use the whole width
 *       - { entity: input_datetime.first, name: First reminder }
 *       - { entity: input_number.volume, name: Volume, unit: "%" }   # unit: optional, default the one of the helper
 *   - name: Night below          # with a name the controls are at the right
 *     items:
 *       - { entity: input_number.night_sun_below, name: Sun }
 *       - { entity: input_button.start, name: Start, icon: mdi:play, confirmation: Start now? }
 *   - name: Beeps                # a table: a row with columns, then rows with a name; a row without a name ends it
 *     columns: [Number, Length, ""]    # an empty name is for a button without a name, which shows only its icon
 *   - name: Arming
 *     items:
 *       - { entity: input_number.beeps, unit: "" }
 *       - { entity: input_number.beep_length, unit: "" }
 *       - { entity: input_button.test, icon: mdi:play, title: Hear it }
 *
 * A number or time is saved when the box is left or with Enter. The range of a number shows above the box while it is being
 * edited; a number outside it is refused. A time is always in 24 hours and can be typed without the colon: 2030 is 20:30.
 */
const STYLE = `
  ha-card { padding: 0 12px; }
  .row { display: flex; align-items: center; gap: 8px; min-height: calc(48px * var(--card-scale, 1)); padding: 6px 0; box-sizing: border-box; font-size: 14px; }
  .row + .row { border-top: 1px solid var(--divider-color); }
  .name { flex: 1 1 0; min-width: 72px; line-height: 17px; }
  .title { display: flex; align-items: center; gap: 10px; flex: 1 0 auto; font-weight: 500; --mdc-icon-size: 22px; }
  .title ha-icon { color: var(--state-icon-color); }
  .items { display: flex; flex: 0 1 auto; align-items: flex-end; justify-content: flex-end; gap: 6px; min-width: 0; }
  .full .items, .wrap .items { flex-wrap: wrap; }
  .full .items { flex: 1; }
  .full .items > * { flex: 1 1 0; }
  .label { display: block; margin-bottom: 1px; font-size: 11px; line-height: 14px; text-align: center; color: var(--secondary-text-color); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .field { min-width: 0; }
  .field, .column { width: var(--field, 78px); }
  /* Rows of a table with their own names above the boxes */
  .table { min-height: calc(40px * var(--card-scale, 1)); padding: 3px 0; }
  .row + .table:not(.names) { border-top: 0; }
  .names { min-height: 24px; padding: 6px 0 0; }
  .chip.icon { flex: none; width: 34px; padding: 0; }
  .names .column:empty { width: 34px; }
  .field:has(select) { width: auto; }  /* as wide as its longest option */
  .full .field { width: auto; }
  .full .field:has(select) { flex-grow: 1.6; }
  /* Five or six buttons: three on a line */
  .full .items:has(> .chip:nth-child(5)):not(:has(> :nth-child(7))) > * { flex-basis: 30%; }
  .column { text-align: center; font-size: 11px; line-height: 14px; color: var(--secondary-text-color); }
  .columns { min-height: 40px; }

  .box, .chip {
    display: flex; align-items: center; justify-content: center; gap: 4px; box-sizing: border-box; height: calc(34px * var(--card-scale, 1)); border: 0; border-radius: 8px;
    font: inherit; font-size: 14px; color: var(--primary-text-color); background: rgba(127, 127, 127, 0.18);
  }
  .box { position: relative; cursor: text; }
  .box:focus-within { outline: 2px solid var(--primary-color); }
  .box.invalid { outline: 2px solid var(--error-color); }
  .unit { font-size: 12px; color: var(--secondary-text-color); }
  input {
    min-width: 0; padding: 0; border: 0; outline: none; background: none; text-align: right; font: inherit; color: inherit;
    appearance: textfield; -moz-appearance: textfield;
  }
  input::-webkit-inner-spin-button, input::-webkit-outer-spin-button { appearance: none; margin: 0; }
  .time input { width: 100%; text-align: center; }
  .range {
    position: absolute; bottom: calc(100% + 1px); left: 50%; display: none; z-index: 1; min-width: 100%; box-sizing: border-box; padding: 0 4px;
    transform: translateX(-50%); font-size: 11px; line-height: 14px; text-align: center; white-space: nowrap;
    color: var(--primary-color); background: var(--card-background-color);
  }
  .box:focus-within .range { display: block; }

  .chip { padding: 0 10px 0 7px; font-size: 13px; line-height: 15px; cursor: pointer; --mdc-icon-size: 18px; -webkit-tap-highlight-color: transparent; }
  .chip:focus-visible { outline: 2px solid var(--primary-color); }
  .chip ha-icon { flex: none; color: var(--secondary-text-color); }
  .chip.on { background: var(--card-on-fill, rgba(255, 193, 7, 0.22)); }
  .chip.on ha-icon { color: var(--card-on-color, var(--state-active-color, #ffc107)); }
  .off { opacity: 0.4; pointer-events: none; }

  .select { position: relative; min-width: 0; }
  .select ha-icon { position: absolute; display: flex; right: 4px; top: calc(17px * var(--card-scale, 1) - 10px); --mdc-icon-size: 20px; pointer-events: none; }
  select {
    width: 100%; height: calc(34px * var(--card-scale, 1)); padding: 0 24px 0 10px; border: 0; border-radius: 8px; appearance: none; font: inherit; text-overflow: ellipsis;
    cursor: pointer; color: var(--primary-text-color); background: rgba(127, 127, 127, 0.18);
  }
  select:focus-visible { outline: 2px solid var(--primary-color); }
  option { color: var(--primary-text-color); background: var(--card-background-color); }
`;

const create = (tag, className, ...children) => {
  const el = document.createElement(tag);
  if (className) el.className = className;
  el.append(...children);
  return el;
};
const createIcon = (name) => {
  const el = create("ha-icon");
  el.icon = name;
  return el;
};
const missing = (state) => !state || state.state === "unavailable";
/** "2030", "830", "8.30" and "20:30" become "20:30" and "08:30"; undefined when it is not a time. */
const parseTime = (text) => {
  const [, hours, minutes] = text.trim().match(/^([01]?\d|2[0-3])[:.]?([0-5]\d)$/) ?? [];
  return hours && `${hours.padStart(2, "0")}:${minutes}`;
};
/** More boxes behind a name: smaller ones. */
const narrow = (line, count) => count > 2 && line.style.setProperty("--field", count > 3 ? "46px" : "56px");
const domainOf = (entity) => entity.split(".")[0];

class SettingsCard extends HTMLElement {
  setConfig(config) {
    const { title, icon, items = [], columns = [], rows = [] } = config;
    if (!title && !rows.length) throw new Error("title or rows is required");
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this._controls = [];
    const card = create("ha-card");
    if (title) {
      const names = columns.map((column) => create("div", "column", column));
      const head = create("div", names.length ? "row columns" : "row wrap", create("div", "title", ...(icon ? [createIcon(icon)] : []), title));
      if (items.length || names.length) head.append(create("div", "items", ...items.map((item) => this._control(item, "")), ...names));
      narrow(head, items.length);
      card.append(head);
    }
    let table = false;
    for (const { name, items: controls = [], columns: names } of rows) {
      // A row with columns starts a table, a row without a name ends it
      table = Boolean(names) || (table && Boolean(name));
      const line = create("div", `row${name ? "" : " full"}${table ? " table" : ""}${names ? " names" : ""}`);
      if (name) line.append(create("div", "name", name));
      line.append(create("div", "items", ...(names ?? []).map((column) => create("div", "column", column)),
        ...controls.map((item) => this._control(item, name ?? title, !columns.length && !table))));
      if (name) narrow(line, table ? 3 : controls.length);
      card.append(line);
    }
    this.shadowRoot.replaceChildren(create("style", "", STYLE), card);
    this._size = rows.length + 1;
    if (this._hass) this.hass = this._hass;
  }

  /** Makes the control for an entity. Its update(state) shows a new value. */
  _control(item, group, showLabel = true) {
    if (!item.entity) throw new Error("entity is required for each item");
    const make = {
      input_boolean: this._toggle, switch: this._toggle,
      input_button: this._button, button: this._button,
      input_select: this._select, select: this._select,
    }[domainOf(item.entity)] ?? this._input;
    const control = make.call(this, item, [group, item.name].filter(Boolean).join(" "), showLabel);
    this._controls.push({ entity: item.entity, shown: undefined, ...control });
    return control.el;
  }

  _toggle(item) {
    const icon = createIcon("mdi:circle-outline");
    const el = create("button", "chip", icon, item.name ?? "");
    let on = false;
    el.addEventListener("click", () => this._call(item.entity, on ? "turn_off" : "turn_on"));
    return {
      el,
      update: (state) => {
        on = state?.state === "on";
        icon.icon = on ? "mdi:check-circle" : "mdi:circle-outline";
        el.classList.toggle("on", on);
        el.setAttribute("aria-pressed", on);
        el.classList.toggle("off", missing(state));
      },
    };
  }

  _button(item, label) {
    const el = create("button", item.name ? "chip" : "chip icon", createIcon(item.icon ?? "mdi:gesture-tap"), item.name ?? "");
    if (!item.name) {
      el.title = item.title ?? label;
      el.setAttribute("aria-label", el.title);
    }
    // Home Assistant itself carries out the action, including the confirmation
    const action = {
      action: "perform-action", perform_action: `${domainOf(item.entity)}.press`, target: { entity_id: item.entity },
      ...(item.confirmation && { confirmation: { text: item.confirmation } }),
    };
    el.addEventListener("click", () => this.dispatchEvent(
      new CustomEvent("hass-action", { detail: { config: { tap_action: action }, action: "tap" }, bubbles: true, composed: true })));
    return { el, update: (state) => el.classList.toggle("off", missing(state)) };
  }

  _select(item, label, showLabel) {
    const select = create("select");
    select.setAttribute("aria-label", label);
    const box = create("div", "select", select, createIcon("mdi:menu-down"));
    const el = item.name && showLabel ? create("div", "field", create("span", "label", item.name), box) : box;
    let shown;
    let options;
    const show = () => { select.value = shown?.state ?? ""; };
    select.addEventListener("change", async () => {
      if (!await this._call(item.entity, "select_option", { option: select.value })) show();
    });
    select.addEventListener("blur", show);
    return {
      el,
      update: (state) => {
        shown = state;
        const list = state?.attributes.options ?? [];
        if (list.join("\n") !== options) {
          options = list.join("\n");
          select.replaceChildren(...list.map((option) => new Option(this._hass.formatEntityState(state, option), option)));
        }
        el.classList.toggle("off", missing(state));
        // Leaves the list alone while it is open
        if (this.shadowRoot.activeElement !== select) show();
      },
    };
  }

  /** The input box of a number or a time. */
  _input(item, label, showLabel) {
    const time = domainOf(item.entity) === "input_datetime";
    const input = create("input");
    input.type = time ? "text" : "number";
    input.inputMode = time ? "numeric" : "decimal";
    input.enterKeyHint = "done";
    input.setAttribute("aria-label", label);
    const unit = create("span", "unit");
    const range = create("span", "range", time ? "hh:mm" : "");
    const box = create("label", time ? "box time" : "box", input, unit, range);
    const el = create("div", "field", ...(item.name && showLabel ? [create("span", "label", item.name)] : []), box);
    if (item.name) el.title = item.name;

    let shown;
    const fit = () => { if (!time) input.style.width = `${Math.max(input.value.length, 1) + 0.5}ch`; };
    const show = () => {
      const value = shown?.state ?? "";
      input.value = missing(shown) || value === "unknown" ? "" : time ? value.slice(0, 5) : parseFloat(value);
      box.classList.remove("invalid");
      fit();
    };
    const valid = () => (time ? parseTime(input.value) !== undefined : input.checkValidity());
    input.addEventListener("focus", () => input.select());
    input.addEventListener("keydown", (e) => e.key === "Enter" && input.blur());
    input.addEventListener("input", () => { box.classList.toggle("invalid", input.value !== "" && !valid()); fit(); });
    input.addEventListener("blur", async () => {
      const value = time ? parseTime(input.value) : input.value;
      const current = time ? shown?.state.slice(0, 5) : parseFloat(shown?.state);
      if (input.value !== "" && !valid()) {
        this._toast(time ? `${label}: 00:00–23:59, for example 20:30` : `${label}: ${input.min}–${input.max}, step ${input.step}`);
      } else if (input.value !== "" && (time ? value : Number(value)) !== current) {
        input.value = value;
        const saved = await this._call(item.entity, time ? "set_datetime" : "set_value", time ? { time: value } : { value: Number(value) });
        if (saved) return;
      }
      show();
    });
    return {
      el,
      update: (state) => {
        shown = state;
        el.classList.toggle("off", missing(state));
        if (!time && state) {
          const { min, max, step } = state.attributes;
          Object.assign(input, { min, max, step });
          range.textContent = `${min}–${max}`;
        }
        unit.textContent = item.unit ?? state?.attributes.unit_of_measurement ?? "";
        // Never changes the box while it is being edited
        if (this.shadowRoot.activeElement !== input) show();
      },
    };
  }

  set hass(hass) {
    this._hass = hass;
    for (const control of this._controls ?? []) {
      const state = hass.states[control.entity];
      if (state === control.shown && state) continue;
      control.shown = state;
      control.update(state);
    }
  }

  async _call(entity, service, data = {}) {
    try {
      await this._hass.callService(domainOf(entity), service, data, { entity_id: entity });
      return true;
    } catch {
      // Home Assistant shows the error itself
      return false;
    }
  }

  _toast(message) {
    this.dispatchEvent(new CustomEvent("hass-notification", { detail: { message }, bubbles: true, composed: true }));
  }

  getCardSize() {
    return this._size;
  }
}

if (!customElements.get("settings-card")) {
  customElements.define("settings-card", SettingsCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "settings-card", name: "Settings", description: "A group of settings in one compact card" });
}
