/**
 * minecraft-card: a Minecraft server in one card: name and state, the buttons start or restart and stop, players, CPU and
 * memory, and the last view of each player. Tap a picture for the large one.
 * Installed as /config/www/dashboard-cards/minecraft-card.js, see README.md in this folder.
 *
 * type: custom:minecraft-card
 * server: my_server              # the part of the entity names: binary_sensor.minecraft_<server>_running
 * server_id: 1234-5678           # for rest_command.crafty_start, crafty_restart and crafty_stop
 * name: My server
 * players:
 *   - id: steve                  # image.minecraft_<server>_last_view_<id>
 *     name: Steve
 *     path: /dashboard/steve     # page that opens with a tap on the picture
 *
 * Pictures that are wide enough, and the large picture of one player, have arrows to older and newer ones:
 *
 * type: custom:minecraft-card
 * server: my_server
 * large: { id: steve, name: Steve }
 */
const STYLE = `
  ha-card { overflow: hidden; }
  button { border: 0; padding: 0; background: none; font: inherit; color: var(--primary-text-color); cursor: pointer; -webkit-tap-highlight-color: transparent; }
  button:focus-visible { outline: 2px solid var(--primary-color); outline-offset: -2px; }
  [hidden] { display: none !important; }

  .row { display: flex; align-items: center; gap: 6px; height: calc(54px * var(--card-scale, 1)); padding: 0 10px; }
  .server { display: flex; align-items: center; gap: 10px; flex: 1; min-width: 0; height: 100%; text-align: left; }
  .server ha-icon { flex: none; width: 36px; text-align: center; --mdc-icon-size: 24px; color: var(--state-unavailable-color); }
  .server.on ha-icon { color: var(--success-color, #4caf50); }
  .text { min-width: 0; line-height: 18px; }
  .name, .state { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .name { font-size: 14px; font-weight: 500; }
  .state { font-size: 12px; }
  .command {
    display: flex; flex: none; align-items: center; gap: 6px; height: 36px; padding: 0 10px;
    border-radius: 10px; background: rgba(127, 127, 127, 0.18); font-size: 13px; --mdc-icon-size: 18px;
  }

  .stats { display: grid; grid-auto-flow: column; grid-auto-columns: 1fr; gap: 1px; background: var(--divider-color); border: solid var(--divider-color); border-width: 1px 0; }
  .stats button { height: calc(34px * var(--card-scale, 1)); font-size: 13px; white-space: nowrap; background: var(--ha-card-background, var(--card-background-color)); }
  .label { margin-right: 6px; font-size: 12px; color: var(--secondary-text-color); }

  .views { display: grid; grid-auto-flow: column; grid-auto-columns: minmax(0, 1fr); gap: 8px; padding: 8px 10px; }
  .view { min-width: 0; container-type: inline-size; }
  .open { position: absolute; inset: 0; width: 100%; }
  .open:disabled { cursor: default; }
  .frame { position: relative; display: flex; align-items: center; justify-content: center; aspect-ratio: 16 / 9; background: rgba(127, 127, 127, 0.18); }
  .view .frame { border-radius: 8px; overflow: hidden; }
  .frame > ha-icon { color: var(--secondary-text-color); }
  img { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; }
  .caption { overflow: hidden; margin-top: 4px; text-overflow: ellipsis; white-space: nowrap; font-size: 13px; line-height: 17px; }
  .when { font-size: 11px; line-height: 14px; color: var(--secondary-text-color); }

  .large .frame { max-height: calc(100vh - 120px); margin: 0 auto; }
  .large img { object-fit: contain; }
  .arrow { position: absolute; top: 0; bottom: 0; width: 22%; color: white; --mdc-icon-size: 44px; filter: drop-shadow(0 0 3px black); }
  .older { left: 0; padding-left: 10px; text-align: left; }
  .newer { right: 0; padding-right: 10px; text-align: right; }
  /* Small pictures have no room for arrows */
  @container (max-width: 219px) { .arrow, .position { display: none; } }
  .bar { display: flex; align-items: baseline; justify-content: space-between; gap: 10px; padding: 10px 14px; font-size: 14px; }
  .bar .when { font-size: 13px; }
`;

const COMMANDS = [
  { command: "start", label: "Start", icon: "mdi:play", when: "off", warning: "" },
  { command: "restart", label: "Restart", icon: "mdi:restart", when: "on", warning: " Players will be disconnected." },
  { command: "stop", label: "Stop", icon: "mdi:stop", when: "on", warning: " Players will be disconnected." },
];
const STATS = [["players", "Players"], ["cpu", "CPU"], ["memory", "Memory"]];

const usable = (state) => state && !["unavailable", "unknown"].includes(state.state);

/** A setting of the dashboard Card settings, or the default while it does not exist. */
const setting = (hass, id, fallback) => {
  const value = hass?.states[id]?.state;
  if (value === undefined || value === "unavailable" || value === "unknown") return fallback;
  return typeof fallback === "number" ? Number(value) : typeof fallback === "boolean" ? value === "on" : value;
};
function create(tag, className, ...children) {
  const el = document.createElement(tag);
  if (className) el.className = className;
  el.append(...children);
  return el;
}

function createIcon(name) {
  const el = document.createElement("ha-icon");
  el.icon = name;
  return el;
}

class MinecraftCard extends HTMLElement {
  setConfig(config) {
    if (!config.server) throw new Error("server is required");
    if (!config.large && !Array.isArray(config.players)) throw new Error("players or large is required");
    this._config = config;
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    const style = create("style", "", STYLE);
    const card = document.createElement("ha-card");
    this._views = [];
    this._server = undefined;
    if (config.large) card.append(this._large(config.large));
    else card.append(this._row(config), this._stats(), this._pictures = create("div", "views", ...config.players.map((player) => this._thumbnail(player))));
    this.shadowRoot.replaceChildren(style, card);
    if (this._hass) this.hass = this._hass;
  }

  _id(domain, name) {
    return `${domain}.minecraft_${this._config.server}_${name}`;
  }

  _row({ name, server, server_id }) {
    const title = name ?? server;
    const state = create("div", "state");
    const el = create("button", "server", createIcon("mdi:minecraft"), create("span", "text", create("div", "name", title), state));
    el.addEventListener("click", () => this._details(this._id("binary_sensor", "running")));
    const commands = COMMANDS.map(({ command, label, icon, when, warning }) => {
      const button = create("button", "command", createIcon(icon), label);
      button.addEventListener("click", () => this._action({
        action: "perform-action",
        perform_action: `rest_command.crafty_${command}`,
        data: { server_id },
        confirmation: { text: `${label} ${title} now?${warning}` },
      }));
      return { button, when };
    });
    this._server = { el, state, commands, stats: [] };
    return create("div", "row", el, ...commands.map(({ button }) => button));
  }

  _stats() {
    this._server.box = create("div", "stats", ...STATS.map(([key, label]) => {
      const entity = this._id("sensor", key);
      const value = create("span");
      const shown = `input_boolean.card_minecraft_${key}`;
      const el = create("button", "", create("span", "label", label), value);
      el.addEventListener("click", () => this._details(entity));
      this._server.stats.push({ entity, value, el, shown });
      return el;
    }));
    return this._server.box;
  }

  _thumbnail(player) {
    const view = this._view(player);
    view.open = create("button", "open");
    view.open.setAttribute("aria-label", `Enlarge the last view of ${player.name ?? player.id}`);
    view.open.addEventListener("click", () => this._action({ action: "navigate", navigation_path: player.path }));
    view.img.after(view.open);
    return create("div", "view", view.frame, create("div", "caption", player.name ?? player.id), view.when);
  }

  _large(player) {
    const view = this._view(player);
    return create("div", "large", view.frame, create("div", "bar", create("span", "", player.name ?? player.id), view.when));
  }

  _view(player) {
    const img = document.createElement("img");
    img.alt = `Last view of ${player.name ?? player.id}`;
    img.hidden = true;
    const older = this._arrow(player, "older", "Older", "mdi:chevron-left-circle", 1);
    const newer = this._arrow(player, "newer", "Newer", "mdi:chevron-right-circle", -1);
    const date = create("span");
    const position = create("span", "position");
    const view = {
      player, img, older, newer, date, position,
      frame: create("div", "frame", createIcon("mdi:image-off-outline"), img, older, newer),
      when: create("div", "when", date, position),
    };
    this._views.push(view);
    return view;
  }

  _arrow(player, className, label, icon, step) {
    const el = create("button", `arrow ${className}`, createIcon(icon));
    el.title = label;
    el.setAttribute("aria-label", label);
    el.addEventListener("click", () => this._action({
      action: "perform-action",
      perform_action: "script.minecraft_browse_view",
      data: { view: { server: this._config.server, player: player.id }, step },
    }));
    return el;
  }

  set hass(hass) {
    this._hass = hass;
    if (!this._config) return;
    if (this._server) {
      this._showServer(hass);
      this._pictures.hidden = !setting(hass, "input_boolean.card_minecraft_pictures", true);
    }
    for (const view of this._views) this._showView(hass, view);
  }

  _showServer(hass) {
    const { el, state, commands, stats } = this._server;
    const running = hass.states[this._id("binary_sensor", "running")];
    el.classList.toggle("on", running?.state === "on");
    state.textContent = running ? hass.formatEntityState(running) : "–";
    this._server.box.hidden = stats.every(({ shown }) => !setting(hass, shown, true));
    for (const { button, when } of commands) button.hidden = running?.state !== when;
    for (const { entity, value, el: box, shown } of stats) {
      box.hidden = !setting(hass, shown, true);
      const stat = hass.states[entity];
      // The label already says players
      value.textContent = !usable(stat) ? "–" : entity.endsWith("_players") ? stat.state : hass.formatEntityState(stat);
    }
  }

  _showView(hass, { player, img, open, older, newer, date, position }) {
    const image = hass.states[this._id("image", `last_view_${player.id}`)];
    // The address stays the same for another picture; the state in it makes the browser load the new one
    const picture = usable(image) ? `${image.attributes.entity_picture}&state=${encodeURIComponent(image.state)}` : undefined;
    img.hidden = !picture;
    if (picture && img.getAttribute("src") !== picture) img.src = picture;
    if (open) open.disabled = !picture;

    const times = hass.states[this._id("sensor", `last_view_${player.id}`)]?.attributes.times ?? [];
    const steps = Number(hass.states[this._id("input_number", `view_${player.id}`)]?.state) || 0;
    const index = Math.min(steps, times.length - 1);
    date.textContent = times.length ? this._when(hass, times[index], !open) : "No picture yet";
    position.textContent = times.length ? ` · ${index + 1} of ${times.length}` : "";
    older.hidden = hass.states[this._id("binary_sensor", `older_view_${player.id}`)]?.state !== "on";
    newer.hidden = steps <= 0;
  }

  _when(hass, seconds, full) {
    return new Date(seconds * 1000).toLocaleString("en-GB", {
      timeZone: hass.config.time_zone, day: "numeric", month: "short", hour: "2-digit", minute: "2-digit",
      ...(full && { weekday: "short", year: "numeric" }),
    });
  }

  _details(entityId) {
    this.dispatchEvent(new CustomEvent("hass-more-info", { detail: { entityId }, bubbles: true, composed: true }));
  }

  /** Home Assistant itself carries out the action, including the confirmation. */
  _action(action) {
    this.dispatchEvent(new CustomEvent("hass-action", { detail: { config: { tap_action: action }, action: "tap" }, bubbles: true, composed: true }));
  }

  getCardSize() {
    return 4;
  }
}

if (!customElements.get("minecraft-card")) {
  customElements.define("minecraft-card", MinecraftCard);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type: "minecraft-card", name: "Minecraft", description: "A Minecraft server with its buttons, values and last views" });
}
