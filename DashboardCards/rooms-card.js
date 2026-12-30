/**
 * rooms-card: per room the name with a switch for the whole room, and below it a small button per light.
 * Installed as /config/www/dashboard-cards/rooms-card.js, see README.md in this folder.
 *
 * type: custom:rooms-card
 * rooms:
 *   - name: Kitchen
 *     entities:
 *       - entity: light.kitchen
 *         name: Lamp
 *   - name: Bedroom               # separate: its own button, never switched together with the room
 *     entities:
 *       - { entity: light.bedroom, name: Lamp }
 *       - { entity: switch.bed, name: Bed, icon: mdi:bed, separate: true }
 *     timer: timer.bed
 *     timer_name: Bedtimer       # optional, shown while the timer does not run
 *     minutes: [10, 15, 20, 30]  # optional, default the settings Bedtimer
 *
 * Lights and switches toggle with a tap, a long press opens the details. A cover gets up, stop and down.
 * Other entities (sensors) show their state. The room switch is on while something is on, and does not touch covers.
 */
const STYLE = `
  ha-card { padding: 4px 16px; }
  .room { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 8px; padding: 6px 0; }
  .room + .room { border-top: 1px solid var(--divider-color); }
  .name { flex: 1 0 auto; font-size: 16px; font-weight: 500; line-height: 32px; }
  .items { display: flex; flex: 0 0 100%; flex-wrap: wrap; gap: 6px; }
  button {
    font: inherit; color: var(--primary-text-color); border: 0; padding: 0; cursor: pointer; background: none;
    user-select: none; -webkit-user-select: none; -webkit-touch-callout: none;
    touch-action: manipulation; -webkit-tap-highlight-color: transparent;
  }
  button:focus-visible { outline: 2px solid var(--primary-color); }
  button:disabled { opacity: 0.4; cursor: default; }
  .chip {
    display: inline-flex; align-items: center; justify-content: center; gap: 4px; box-sizing: border-box;
    height: calc(34px * var(--card-scale, 1)); padding: 0 10px 0 7px; border-radius: 8px; font-size: 13px; white-space: nowrap;
    background: rgba(127, 127, 127, 0.18);
  }
  .chip.on { background: var(--card-on-fill, rgba(255, 193, 7, 0.22)); }
  .chip.state { background: none; padding: 0 4px; color: var(--secondary-text-color); }
  .chip.small { padding: 0; width: 34px; }
  .cover { display: inline-flex; align-items: center; gap: 4px; font-size: 13px; }
  ha-state-icon, ha-icon { --mdc-icon-size: 20px; color: var(--state-icon-color); }
  .on ha-state-icon { color: var(--on-color, var(--card-on-color, #ffc107)); }
  .switch {
    position: relative; flex: none; width: 38px; height: 22px; border-radius: 11px; box-sizing: border-box;
    background: rgba(127, 127, 127, 0.3); transition: background 0.15s;
  }
  .switch::before { content: ""; position: absolute; inset: -8px -6px; }
  .switch::after {
    content: ""; position: absolute; top: 3px; left: 3px; width: 16px; height: 16px; border-radius: 50%;
    background: var(--secondary-text-color); transition: transform 0.15s;
  }
  .switch.on { background: var(--primary-color); }
  .switch.on::after { transform: translateX(16px); background: #fff; }
  .timer { display: flex; flex: 0 0 100%; align-items: center; gap: 6px; font-size: 13px; }
  .timer .left { flex: 1 0 auto; display: flex; align-items: center; gap: 6px; padding: 0; white-space: nowrap; font-variant-numeric: tabular-nums; }
  .timer .chip { padding: 0; flex: 0 1 42px; min-width: 28px; }
`;

/** A setting of the dashboard Card settings, or the default while it does not exist. */
const setting = (hass, id, fallback) => {
  const value = hass?.states[id]?.state;
  if (value === undefined || value === "unavailable" || value === "unknown") return fallback;
  return typeof fallback === "number" ? Number(value) : typeof fallback === "boolean" ? value === "on" : value;
};
const TOGGLES = ["light", "switch", "input_boolean", "fan"];
// Unless the card has minutes: the settings
const MINUTES = [10, 15, 20, 30];

const domain = (entity) => entity.split(".")[0];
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
const seconds = (duration) => duration.split(":").reduce((total, part) => total * 60 + Number(part), 0);

class RoomsCard extends HTMLElement {
  setConfig(config) {
    if (!Array.isArray(config.rooms)) throw new Error("rooms is required");
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this._updates = [];
    const style = element("style", "", STYLE);
    this.shadowRoot.replaceChildren(style, element("ha-card", "", ...config.rooms.map((room) => this._room(room))));
    this._rooms = config.rooms.length;
    if (this._hass) this.hass = this._hass;
  }

  /** Calls update when one of the entities has changed. */
  _watch(entities, update) {
    this._updates.push({ entities, update, shown: [] });
  }

  _room({ name, entities = [], timer, timer_name: timerName = "Timer", minutes }) {
    const toggles = entities.filter((e) => !e.separate).map((e) => e.entity).filter((e) => TOGGLES.includes(domain(e)));
    const row = element("div", "room", element("span", "name", name));
    if (toggles.length) row.append(this._switch(name, toggles));
    if (entities.length) row.append(element("div", "items", ...entities.map((e) => this._item(e))));
    if (timer) row.append(this._timer(timer, timerName, minutes));
    return row;
  }

  _switch(name, entities) {
    const el = element("button", "switch");
    el.setAttribute("role", "switch");
    el.setAttribute("aria-label", name);
    let on = false;
    el.addEventListener("click", () => this._call("homeassistant", on ? "turn_off" : "turn_on", entities));
    this._watch(entities, (states) => {
      on = states.some((s) => s?.state === "on");
      el.classList.toggle("on", on);
      el.setAttribute("aria-checked", on);
      el.disabled = states.every((s) => !s || s.state === "unavailable");
    });
    return el;
  }

  _item(config) {
    if (domain(config.entity) === "cover") return this._cover(config);
    const toggle = TOGGLES.includes(domain(config.entity));
    const stateIcon = element("ha-state-icon");
    if (config.icon) stateIcon.icon = config.icon;
    const text = element("span");
    const el = element("button", toggle ? "chip" : "chip state", stateIcon, text);
    this._press(el, {
      entity: config.entity,
      tap_action: { action: toggle ? "toggle" : "more-info" },
      hold_action: { action: "more-info" },
    });
    this._watch([config.entity], ([state]) => {
      const name = config.name ?? state?.attributes.friendly_name ?? config.entity;
      stateIcon.hass = this._hass;
      stateIcon.stateObj = state;
      text.textContent = toggle || !state ? name : [config.name, this._hass.formatEntityState(state)].filter(Boolean).join(" ");
      el.disabled = !state || state.state === "unavailable";
      el.classList.toggle("on", toggle && state?.state === "on");
      const rgb = state?.attributes.rgb_color;
      if (rgb) stateIcon.style.setProperty("--on-color", `rgb(${rgb.join(",")})`);
      else stateIcon.style.removeProperty("--on-color");
    });
    return el;
  }

  _cover({ entity, name }) {
    const button = (iconName, service, label) => {
      const el = element("button", "chip small", icon(iconName));
      el.setAttribute("aria-label", `${name} ${label}`);
      el.addEventListener("click", () => this._call("cover", service, entity));
      return el;
    };
    const up = button("mdi:arrow-up", "open_cover", "open");
    const stop = button("mdi:stop", "stop_cover", "stop");
    const down = button("mdi:arrow-down", "close_cover", "close");
    this._watch([entity], ([state]) => {
      const missing = !state || state.state === "unavailable";
      const position = state?.attributes.current_position;
      up.disabled = missing || position === 100 || (position === undefined && state.state === "open");
      down.disabled = missing || state.state === "closed";
      stop.disabled = missing;
    });
    const label = element("button", "", name);
    label.addEventListener("click", () => this._action({ entity, tap_action: { action: "more-info" } }, "tap"));
    return element("span", "cover", label, up, stop, down);
  }

  _timer(entity, name, minutes) {
    const text = element("span");
    const left = element("button", "left", icon("mdi:timer-outline"), text);
    left.addEventListener("click", () => this._action({ entity, tap_action: { action: "more-info" } }, "tap"));
    const helpers = minutes ? [] : MINUTES.map((_, i) => `input_number.card_bedtimer_${i + 1}`);
    const times = () => minutes ?? MINUTES.map((time, i) => setting(this._hass, helpers[i], time));
    const starts = (minutes ?? MINUTES).map((_, i) => {
      const el = element("button", "chip");
      el.addEventListener("click", () => this._call("timer", "start", entity, { duration: times()[i] * 60 }));
      return el;
    });
    const cancel = element("button", "chip", "✕");
    cancel.setAttribute("aria-label", "Cancel timer");
    cancel.addEventListener("click", () => this._call("timer", "cancel", entity));

    this._watch([entity, ...helpers], ([state]) => {
      const missing = !state || state.state === "unavailable";
      starts.forEach((el, i) => {
        el.disabled = missing;
        el.textContent = times()[i];
        el.setAttribute("aria-label", `${times()[i]} minutes`);
      });
      cancel.disabled = missing || state.state === "idle";
      this._ticks ??= new Map();
      this._ticks.set(entity, () => { text.textContent = this._remaining(state) ?? name; });
      this._ticks.get(entity)();
    });
    return element("div", "timer", left, ...starts, cancel);
  }

  /** The time left, or nothing while the timer does not run. */
  _remaining(state) {
    if (!state || state.state === "unavailable") return "–";
    if (state.state === "idle") return undefined;
    const total = state.state === "active"
      ? Math.max(0, Math.round((new Date(state.attributes.finishes_at) - Date.now()) / 1000))
      : seconds(state.attributes.remaining);
    return `${Math.floor(total / 60)}:${String(total % 60).padStart(2, "0")}`;
  }

  /** Tap and long press; Home Assistant itself carries out the action. */
  _press(el, config) {
    let timer;
    let held = false;
    el.addEventListener("pointerdown", () => {
      held = false;
      timer = setTimeout(() => { held = true; this._action(config, "hold"); }, setting(this._hass, "input_number.card_long_press", 500));
    });
    for (const type of ["pointerup", "pointerleave", "pointercancel"]) el.addEventListener(type, () => clearTimeout(timer));
    el.addEventListener("contextmenu", (e) => e.preventDefault());
    el.addEventListener("click", () => { if (!held) this._action(config, "tap"); held = false; });
  }

  _action(config, action) {
    this.dispatchEvent(new CustomEvent("hass-action", { detail: { config, action }, bubbles: true, composed: true }));
  }

  _call(serviceDomain, service, entity, data = {}) {
    // Home Assistant shows an error itself
    this._hass.callService(serviceDomain, service, data, { entity_id: entity }).catch(() => {});
  }

  set hass(hass) {
    this._hass = hass;
    for (const item of this._updates ?? []) {
      const states = item.entities.map((e) => hass.states[e]);
      if (item.shown.length && states.every((s, i) => s === item.shown[i])) continue;
      item.shown = states;
      item.update(states);
    }
  }

  connectedCallback() {
    this._clock = setInterval(() => this._ticks?.forEach((tick) => tick()), 1000);
  }

  disconnectedCallback() {
    clearInterval(this._clock);
  }

  getCardSize() {
    return (this._rooms ?? 0) + 1;
  }
}

if (!customElements.get("rooms-card")) {
  customElements.define("rooms-card", RoomsCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "rooms-card", name: "Rooms", description: "One row per room with a button per light" });
}
