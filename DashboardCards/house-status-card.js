/**
 * house-status-card: what needs attention in the house, in one card: open tasks, updates and offline Zigbee devices.
 * Installed as /config/www/dashboard-cards/house-status-card.js, see README.md in this folder.
 *
 * type: custom:house-status-card
 * todo: todo.house_tasks
 * updates: homelab_updates_      # start of the names of the update and binary_sensor entities
 * show_all: true                 # optional, shows every part, only to check the layout
 *
 * The first line lists what is fine. Each part leaves that line and gets its own block when there is something to see.
 */
const STYLE = `
  .line, .head, .item { display: flex; align-items: center; gap: 12px; padding: 0 16px; font-size: 14px; }
  .line { height: calc(54px * var(--card-scale, 1)); }
  .head { height: 44px; font-weight: 500; }
  .item { min-height: 40px; }
  .block { padding-bottom: 6px; }
  .block + .block, .line + .block { border-top: 1px solid var(--divider-color); }
  .text { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .side { flex: none; color: var(--secondary-text-color); }
  ha-icon, ha-state-icon { flex: none; --mdc-icon-size: 22px; color: var(--state-icon-color); }
  .line ha-icon { color: var(--primary-text-color); }
  button {
    font: inherit; text-align: left; color: var(--primary-text-color); background: none; border: 0; padding: 0; cursor: pointer;
    -webkit-tap-highlight-color: transparent;
  }
  button:focus-visible, input:focus-visible { outline: 2px solid var(--primary-color); }
  button.item { width: 100%; padding: 0 16px; }
  .add { display: flex; flex: none; align-items: center; justify-content: center; width: 32px; height: 32px; border-radius: 50%; background: rgba(127, 127, 127, 0.18); }
  .add ha-icon { --mdc-icon-size: 18px; color: var(--primary-text-color); }
  .link { flex: none; color: var(--primary-color); font-weight: 400; }
  input { flex: none; width: 20px; height: 20px; margin: 0 1px; accent-color: var(--primary-color); cursor: pointer; }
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
const button = (className, onClick, ...children) => {
  const el = element("button", className, ...children);
  el.addEventListener("click", onClick);
  return el;
};

/** A setting of the dashboard Card settings, or the default while it does not exist. */
const setting = (hass, id, fallback) => {
  const value = hass?.states[id]?.state;
  if (value === undefined || value === "unavailable" || value === "unknown") return fallback;
  return typeof fallback === "number" ? Number(value) : typeof fallback === "boolean" ? value === "on" : value;
};
class HouseStatusCard extends HTMLElement {
  setConfig(config) {
    if (!config.todo || !config.updates) throw new Error("todo and updates are required");
    this._config = config;
    this._shown = undefined;
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this._card = element("ha-card");
    this.shadowRoot.replaceChildren(element("style", "", STYLE), this._card);
    this._unsubscribe();
    if (this._hass) this.hass = this._hass;
  }

  set hass(hass) {
    this._hass = hass;
    if (!this._config) return;
    this._subscribe();
    this._render();
  }

  connectedCallback() {
    this._subscribe();
  }

  disconnectedCallback() {
    this._unsubscribe();
  }

  /** The state of a to-do list is only a number, the tasks themselves come from a subscription. */
  _subscribe() {
    if (this._subscription || !this._hass || !this._config || !this.isConnected) return;
    const subscription = this._hass.connection.subscribeMessage(({ items }) => {
      if (this._subscription !== subscription) return;
      this._tasks = items.filter((task) => task.status === "needs_action");
      this._render();
    }, { type: "todo/item/subscribe", entity_id: this._config.todo });
    this._subscription = subscription;
    subscription.catch(() => { if (this._subscription === subscription) this._tasks = undefined; });
  }

  _unsubscribe() {
    this._subscription?.then((stop) => stop()).catch(() => {});
    this._subscription = undefined;
  }

  _updates() {
    const name = new RegExp(`^(update|binary_sensor)\\.${this._config.updates}`);
    return Object.values(this._hass.states)
      .filter((s) => name.test(s.entity_id) && (this._config.show_all || ["on", "unavailable"].includes(s.state)))
      .sort((a, b) => a.entity_id.localeCompare(b.entity_id));
  }

  /** Names of the Zigbee devices of which every entity is unavailable. */
  _offline() {
    const { entities, devices, states } = this._hass;
    if (this._entities !== entities) {
      this._entities = entities;
      this._zigbee = new Map();
      for (const e of Object.values(entities)) {
        if (e.platform !== "zha" || !e.device_id) continue;
        if (!this._zigbee.has(e.device_id)) this._zigbee.set(e.device_id, []);
        this._zigbee.get(e.device_id).push(e.entity_id);
      }
    }
    return [...this._zigbee]
      .map(([id, ids]) => [id, ids.map((e) => states[e]).filter(Boolean)])
      .filter(([, known]) => known.length && known.every((s) => s.state === "unavailable"))
      .map(([id]) => devices[id]?.name_by_user || devices[id]?.name || id)
      .sort((a, b) => a.localeCompare(b));
  }

  _render() {
    const { todo, show_all: all } = this._config;
    const count = this._hass.states[todo]?.state;
    const tasks = this._tasks ?? [];
    const updates = this._updates();
    const offline = this._offline();
    const part = (name) => all || setting(this._hass, `input_boolean.card_status_${name}`, true);
    const [showTasks, showUpdates, showDevices] = ["tasks", "updates", "devices"].map(part);
    const quiet = !all && setting(this._hass, "input_boolean.card_status_hide_when_fine", false);
    const shown = JSON.stringify([showTasks, showUpdates, showDevices, quiet, count, tasks, updates.map((s) => [s.entity_id, s.state, s.attributes.latest_version]), offline]);
    if (shown === this._shown) return;
    this._shown = shown;

    const noTasks = count === "0";
    const fine = [showTasks && noTasks && "No tasks", showUpdates && (all || !updates.length) && "No updates", showDevices && !offline.length && "All devices online"].filter(Boolean);
    const parts = [];
    if (fine.length && !quiet) {
      const line = element("div", "line", icon("mdi:check-circle-outline"), element("span", "text", fine.join(" · ")));
      if (showTasks && noTasks) line.append(this._add());
      parts.push(line);
    }
    if (showTasks && !noTasks) parts.push(this._block("House tasks", this._add(), tasks.map((task) => this._task(task))));
    if (showUpdates && updates.length) parts.push(this._block("Updates", undefined, updates.map((s) => this._update(s))));
    if (showDevices && (offline.length || all)) {
      const health = button("link", () => this._navigate("/config/zha/network-health"), "Network health");
      parts.push(this._block("Offline ZHA devices", health,
        offline.map((name) => element("div", "item", icon("mdi:lan-disconnect"), element("span", "text", name)))));
    }
    this._card.replaceChildren(...parts);
    this._hide(!parts.length);
  }

  /** Home Assistant takes a hidden card off the page; the event tells it to look again. */
  _hide(hidden) {
    if (this.hidden === hidden) return;
    this.hidden = hidden;
    this.dispatchEvent(new CustomEvent("card-visibility-changed", { detail: { value: !hidden }, bubbles: true, composed: true }));
  }

  _block(title, side, items) {
    const head = element("div", "head", element("span", "text", title));
    if (side) head.append(side);
    return element("div", "block", head, ...items);
  }

  _add() {
    const el = button("add", () => this._openTodo(), icon("mdi:plus"));
    el.setAttribute("aria-label", "Add task");
    return el;
  }

  _task(task) {
    const box = element("input");
    box.type = "checkbox";
    box.setAttribute("aria-label", task.summary);
    box.addEventListener("change", async () => {
      box.disabled = true;
      try {
        await this._hass.callService("todo", "update_item", { item: task.uid, status: "completed" }, { entity_id: this._config.todo });
      } catch {
        // Home Assistant shows the error itself
        box.checked = box.disabled = false;
      }
    });
    const row = element("div", "item", box, button("text", () => this._openTodo(), task.summary));
    if (task.due) row.append(element("span", "side", new Date(task.due).toLocaleDateString(this._hass.locale?.language)));
    return row;
  }

  _update(state) {
    const stateIcon = element("ha-state-icon");
    stateIcon.hass = this._hass;
    stateIcon.stateObj = state;
    const name = (state.attributes.friendly_name ?? state.entity_id).replace(/^Homelab Updates /, "");
    const value = state.state === "on" && state.attributes.latest_version || this._hass.formatEntityState(state);
    return button("item", () => this._fire("hass-more-info", { entityId: state.entity_id }),
      stateIcon, element("span", "text", name), element("span", "side", value));
  }

  _openTodo() {
    this._navigate(`/todo?entity_id=${this._config.todo}`);
  }

  _navigate(path) {
    this._fire("hass-action", { config: { tap_action: { action: "navigate", navigation_path: path } }, action: "tap" });
  }

  _fire(type, detail) {
    this.dispatchEvent(new CustomEvent(type, { detail, bubbles: true, composed: true }));
  }

  getCardSize() {
    return 1 + (this._tasks?.length ?? 0);
  }
}

if (!customElements.get("house-status-card")) {
  customElements.define("house-status-card", HouseStatusCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "house-status-card", name: "House status", description: "Tasks, updates and offline devices in one card" });
}
