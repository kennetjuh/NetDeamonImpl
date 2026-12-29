/**
 * Cards for Bambuddy, the manager of the 3D printer. They use rest_command.bambuddy_* of Home Assistant
 * (configuration.yaml), because the BamBuddy integration has no queue and cannot change spools.
 * Installed as /config/www/dashboard-cards/bambuddy-cards.js, see README.md in this folder.
 *
 * type: custom:bambuddy-queue-card     # the first waiting prints with Start and Cancel; hidden while the queue is empty
 * max: 3                               # optional, prints to show, default the setting; the others are one line
 * more_path: /dashboard/queue          # optional, page that opens with a tap on that line
 * bambuddy_url: https://bambuddy.example   # optional, adds Open in 3D to the picture that opens with a tap on a print
 *
 * type: custom:bambuddy-queue-manager-card   # printer state, all waiting prints with order and slots, last prints
 * units: [32]                                # optional, AMS units to choose slots from (0 = AMS A, 32 = AMS 3H, 128 = AMS HT A); only connected units show
 * bambuddy_url: https://bambuddy.example     # optional, adds Open in 3D to the picture that opens with a tap.
 *                                            # In a dialog when both use the same domain; Bambuddy must allow that (TRUSTED_FRAME_ORIGINS)
 *
 * type: custom:bambuddy-spools-card    # the spools per brand and material: search, add, change, archive
 *
 * type: custom:bambuddy-swatches-card  # button that makes a print with a colour swatch per chosen slot, for the queue
 * units: [32, 0]                       # optional, order of the AMS units
 * materials: [PLA, PETG]               # optional, materials the swatch maker has a profile for
 * queue_path: /dashboard/queue         # optional, page to open afterwards
 *
 * type: custom:bambuddy-look-card      # samples of all looks, next to their settings
 *
 * How it looks and what shows are settings (input_*.card_*), on the dashboard Card settings.
 * A spool shows all its colours and its type (dual colour, gradient, silk, translucent and so on), as saved in Bambuddy.
 * That also happens in the printer card of the BamBuddy integration, which itself shows one colour: see "The printer card" below.
 */
const STYLE = `
  :host([hidden]), [hidden] { display: none !important; }
  ha-card { overflow: hidden; }
  button, input, select { font: inherit; color: var(--primary-text-color); }
  button {
    border: 0; padding: 0 12px; height: 36px; border-radius: 10px; font-size: 13px; cursor: pointer; white-space: nowrap;
    background: rgba(127, 127, 127, 0.18); -webkit-tap-highlight-color: transparent;
  }
  button:focus-visible, input:not(.slider):focus, .slider:focus-visible, select:focus { outline: 2px solid var(--primary-color); outline-offset: -1px; }
  button:disabled { opacity: 0.45; cursor: default; }
  button.primary, button.on { color: var(--text-primary-color, #fff); background: var(--primary-color); }
  button.danger { color: #fff; background: var(--error-color); }
  .swatch { flex: none; width: var(--size, var(--card-swatch-size, 22px)); height: var(--size, var(--card-swatch-size, 22px)); border-radius: var(--card-swatch-rounding, 27%); box-sizing: border-box; border: 1px solid var(--divider-color); }
  .swatches { display: flex; flex: none; flex-wrap: wrap; gap: 2px; max-width: calc(var(--card-swatch-size, 22px) * 2.1); }
  .swatches .swatch:not(:only-child) { --size: calc(var(--card-swatch-size, 22px) * 0.64); }
  .text { flex: 1; min-width: 0; line-height: 17px; }
  .name { font-size: 14px; font-weight: 700; }
  .sub { font-size: 12px; color: var(--secondary-text-color); }
  .name, .sub { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  .error { color: var(--error-color); white-space: normal; }
  .message { padding: 10px 12px; font-size: 13px; }

  .job { display: flex; align-items: center; gap: 8px; min-height: 50px; padding: 0 10px; }
  .job + .job, .more { border-top: 1px solid var(--divider-color); }
  .more { display: block; width: 100%; border-radius: 0; background: none; color: var(--secondary-text-color); }

  .status { display: flex; align-items: center; gap: 8px; min-height: 50px; padding: 0 10px; }
  .progress { height: 4px; background: rgba(127, 127, 127, 0.25); }
  .progress span { display: block; height: 100%; background: var(--primary-color); }
  .head { display: flex; align-items: center; justify-content: space-between; min-height: 24px; padding: 3px 10px 3px 12px; font-size: 12px; font-weight: 500; color: var(--secondary-text-color); background: rgba(127, 127, 127, 0.1); }
  .head button { height: 30px; }
  .print { padding: 0 10px 8px; }
  .print + .print { border-top: 1px solid var(--divider-color); }
  .print .job { padding: 6px 0; min-height: 38px; }
  .print .job .name { display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 4; white-space: normal; overflow-wrap: anywhere; }
  .print .job .sub { white-space: normal; }
  .picture { display: flex; flex: none; align-items: center; justify-content: center; width: 60px; height: 60px; padding: 0; border-radius: 8px; overflow: hidden; background: rgba(127, 127, 127, 0.18); color: var(--secondary-text-color); --mdc-icon-size: 26px; }
  .picture img { width: 100%; height: 100%; object-fit: contain; }
  .look { display: flex; flex: 1; align-items: center; gap: 8px; min-width: 0; height: auto; padding: 4px 0; border-radius: 8px; background: none; text-align: left; }
  .control { width: 48px; padding: 0; --mdc-icon-size: 24px; }
  .slider { flex: 1; min-width: 0; height: 36px; margin: 0 6px; padding: 0; border: 0; background: none; accent-color: var(--primary-color); cursor: pointer; }
  dialog:has(.large) { width: min(700px, calc(100vw - 24px)); }
  dialog.video .actions { flex-wrap: nowrap; }
  dialog.video { width: min(900px, calc(100vw - 24px)); }
  .large { display: flex; align-items: center; justify-content: center; min-height: 80px; border-radius: 12px; font-size: 14px; color: var(--secondary-text-color); background: rgba(127, 127, 127, 0.12); }
  .large img { width: min(100%, calc(100dvh - 190px)); aspect-ratio: 1; object-fit: contain; }
  .line { display: flex; align-items: flex-end; gap: 6px; }
  .slots { display: flex; flex: 1; flex-wrap: wrap; gap: 4px; min-width: 0; }
  .slot { display: flex; align-items: center; gap: 5px; height: 32px; padding: 0 7px 0 5px; font-size: 12px; }
  .slot .swatch, .choice .swatch { --size: calc(var(--card-swatch-size, 22px) * 0.82); }
  .order { display: flex; flex: none; gap: 3px; }
  .order button { width: 30px; height: 32px; padding: 0; --mdc-icon-size: 20px; }
  .result { display: flex; align-items: center; gap: 4px; --mdc-icon-size: 16px; }
  .result ha-icon { flex: none; color: var(--error-color); }
  .completed .result ha-icon { color: var(--success-color, #4caf50); }
  .large video { width: 100%; cursor: pointer; max-height: calc(100dvh - 220px); border-radius: 12px; }
  .choices { display: grid; gap: 6px; }
  .choice { display: flex; align-items: center; gap: 8px; height: 40px; text-align: left; }
  .choice .text { overflow: hidden; text-overflow: ellipsis; }

  .slotlist { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 6px; }
  .slotlist button { display: flex; align-items: center; gap: 7px; height: 44px; padding: 0 8px; text-align: left; }
  .slotlist .on .sub { color: inherit; opacity: 0.85; }
  .slotlist + .unit { margin-top: 10px; }
  .unit { margin-bottom: 4px; font-size: 12px; font-weight: 500; color: var(--secondary-text-color); }
  .full { display: flex; align-items: center; justify-content: center; gap: 8px; width: 100%; height: 40px; border-radius: 0; background: none; font-size: 14px; --mdc-icon-size: 20px; }

  .tools { display: flex; gap: 6px; padding: 8px 10px 0; }
  .tools input { flex: 1; min-width: 0; }
  .filters { display: flex; flex-wrap: wrap; gap: 6px; padding: 6px 10px; }
  .filters button { height: 30px; padding: 0 10px; font-size: 12px; }
  .group { padding: 5px 12px 3px; font-size: 12px; font-weight: 500; color: var(--secondary-text-color); background: rgba(127, 127, 127, 0.1); }
  .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(165px, 1fr)); }
  .grid button { display: flex; align-items: center; gap: 8px; height: 40px; padding: 0 10px; border-radius: 0; background: none; text-align: left; }
  .grid button:active, .grid button:focus-visible { background: var(--secondary-background-color); }
  .low { color: var(--warning-color); }
  .samples { display: flex; justify-content: space-between; padding: 8px 12px 6px; }
  .samples div { display: flex; flex: 1; flex-direction: column; align-items: center; gap: 3px; font-size: 10px; line-height: 12px; color: var(--secondary-text-color); }

  input, select {
    box-sizing: border-box; height: 36px; padding: 0 10px; border: 1px solid var(--divider-color); border-radius: 8px;
    font-size: 14px; background: var(--card-background-color);
  }
  dialog {
    box-sizing: border-box; width: min(580px, calc(100vw - 24px)); max-height: calc(100dvh - 48px); padding: 0 16px 16px; overflow: auto;
    border: 0; border-radius: 24px; outline: none; color: var(--primary-text-color); background: var(--card-background-color);
  }
  dialog.viewer[open] { display: flex; flex-direction: column; width: min(1020px, calc(100vw - 16px)); max-width: none; height: calc(100dvh - 16px); max-height: none; padding: 0; overflow: hidden; }
  dialog.viewer .top { margin: 0; }
  dialog.viewer h2 { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
  /*
   * The page of Bambuddy starts with its menu bar (50.4 px) and a bar with "Back to File Manager" (33.4 px): moved out of sight.
   * It leaves 13.6 px free at the bottom. From a width of 1024 px it has another layout, so the dialog stays narrower.
   */
  .crop { position: relative; flex: 1; min-height: 0; overflow: hidden; }
  iframe { position: absolute; top: -83.8px; left: 0; width: 100%; height: calc(100% + 97.4px); border: 0; }
  dialog::backdrop { background: rgba(0, 0, 0, 0.5); }
  /* The same sizes as the popups of Home Assistant */
  .top { position: sticky; top: 0; z-index: 1; display: flex; flex: none; align-items: flex-start; margin: 0 -16px; padding: 10px 8px; background: var(--card-background-color); }
  .top button, .top a { display: flex; flex: none; align-items: center; justify-content: center; width: 48px; height: 48px; padding: 0; border-radius: 50%; color: inherit; background: none; --mdc-icon-size: 24px; }
  h2 { flex: 1; min-width: 0; margin: 0; padding: 12px 4px; font-size: 20px; font-weight: 500; line-height: 24px; overflow-wrap: anywhere; }
  p { margin: 0 0 10px; font-size: 14px; line-height: 19px; }
  .which { display: flex; flex-wrap: wrap; gap: 6px; margin-bottom: 10px; }
  .which button { height: 32px; padding: 0 10px; }
  .fields { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px; }
  label { display: block; font-size: 12px; line-height: 17px; color: var(--secondary-text-color); }
  label input, label select { display: block; width: 100%; }
  .colours { display: flex; gap: 6px; }
  .colours .swatch { --size: 36px; }
  .colours .inputs { display: grid; flex: 1; grid-template-columns: repeat(auto-fit, minmax(36px, 1fr)); gap: 6px; min-width: 0; }
  .colours input { width: 100%; padding: 3px; cursor: pointer; }
  .colours button { flex: none; width: 36px; padding: 0; font-size: 18px; }
  .lookup { display: block; margin-top: 10px; font-size: 13px; color: var(--primary-color); }
  .wide { grid-column: 1 / -1; }
  dialog .error { margin-top: 8px; font-size: 13px; line-height: 17px; }
  .actions { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: 6px; margin-top: 12px; }
  .actions .first { margin-right: auto; }
  /* On a phone at the bottom and as wide as the screen, as in Home Assistant */
  @media (max-width: 600px) {
    dialog, dialog:has(.large), dialog.video, dialog.viewer[open] { width: 100vw; max-width: none; margin-bottom: 0; border-radius: 24px 24px 0 0; }
    dialog:not(.viewer) { padding-bottom: calc(16px + env(safe-area-inset-bottom)); }
  }
`;
// The last known states, for the settings of dashboard Card settings
let states = {};
let settings = "";
/** A setting, or the default while it does not exist. */
function setting(id, fallback) {
  const value = states[id]?.state;
  if (value === undefined || value === "unavailable" || value === "unknown") return fallback;
  return typeof fallback === "number" ? Number(value) : typeof fallback === "boolean" ? value === "on" : value;
}
const toggle = (name, fallback = true) => setting(`input_boolean.card_${name}`, fallback);
const number = (name, fallback) => setting(`input_number.card_${name}`, fallback);
const isSetting = (id) => /^input_\w+\.card_/.test(id);

function create(tag, className, ...children) {
  const el = document.createElement(tag);
  if (className) el.className = className;
  if (tag === "button") el.type = "button";
  el.append(...children);
  return el;
}

function createButton(text, className, onClick) {
  const el = create("button", className, text);
  el.addEventListener("click", onClick);
  return el;
}

/** An icon without text, for the header of a popup. */
function createOption(label, name, onClick) {
  const icon = create("ha-icon");
  icon.icon = name;
  const el = create(onClick ? "button" : "a", "", icon);
  if (onClick) el.addEventListener("click", onClick);
  el.title = label;
  el.setAttribute("aria-label", label);
  return el;
}

function createSwatch(color) {
  const el = create("span", "swatch");
  if (/^#[0-9a-f]{6}/i.test(color)) el.style.background = color.slice(0, 7);
  return el;
}

const RAINBOW = ["#e53935", "#fb8c00", "#fdd835", "#43a047", "#1e88e5", "#8e24aa"];
// The types of Bambuddy (effect_type), with the names in the popup
const TYPES = {
  "": "Plain", silk: "Silk", matte: "Matte", translucent: "Translucent (clear)", "dual-color": "Dual colour", "tri-color": "Tri colour", gradient: "Gradient",
  multicolor: "Multicolour", rainbow: "Rainbow", wood: "Wood", glow: "Glow in the dark",
};
const MAX_COLOURS = 8;
const stripe = (color) => `linear-gradient(115deg, transparent 25%, ${color} 48%, transparent 70%)`;
const lines = (degrees, color) => `repeating-linear-gradient(${degrees}deg, ${color} 0 1px, transparent 1px 4px)`;
const black = (percent) => `rgba(0, 0, 0, ${percent / 100})`;
const white = (percent) => `rgba(255, 255, 255, ${percent / 100})`;
/** Drawn on top of the colour, as strong as the setting. White on white and dark on dark do not show, so those are turned around. */
const FINISH = {
  silk: (light, strength = number("silk_strength", 65)) => (light > 235
    ? `linear-gradient(115deg, ${black(strength * 0.43)} 15%, transparent 42%, transparent 54%, ${black(strength * 0.43)} 85%)` : stripe(white(strength))),
  matte: (light, strength = number("matte_strength", 28)) => stripe(light < 50 ? white(strength * 0.7) : black(strength)),
  wood: (light, strength = number("wood_strength", 35)) =>
    `repeating-linear-gradient(90deg, ${black(strength)} 0 1px, transparent 1px 4px, ${black(strength / 2)} 4px 5px, transparent 5px 8px)`,
  glow: (light, strength = number("glow_strength", 85)) => `radial-gradient(circle, ${white(strength)}, transparent 65%)`,
};

/** How light the colours are on average, from 0 (black) to 255 (white). */
const lightness = (colors) => colors.reduce((sum, color) => {
  const [red, green, blue] = [1, 3, 5].map((start) => parseInt(color.slice(start, start + 2), 16));
  return sum + 0.3 * red + 0.59 * green + 0.11 * blue;
}, 0) / colors.length;

/**
 * What comes on top of the colours. A spool has only one type, so silk or matte with more colours comes from the start of its name.
 * Carbon and glass fibre come from the material: PLA-CF has crossed lines, PA-GF lines in one direction.
 */
function finish(spool, colors) {
  const light = lightness(colors);
  const type = FINISH[spool.effect_type] ? spool.effect_type : spool.color_name?.match(/^(silk|matte)\b/i)?.[1].toLowerCase();
  const fibre = spool.material?.match(/-(CF|GF)/i)?.[1].toUpperCase();
  const line = (light < 150 ? white : black)(number("fibre_strength", 35));
  return [
    ...(fibre ? [lines(45, line)] : []), ...(fibre === "CF" ? [lines(-45, line)] : []),
    ...(type ? [FINISH[type](light)] : []),
  ];
}

const left = (spool) => Math.max(0, Math.round(spool.label_weight - spool.weight_used));
const totalLeft = (spools) => spools.reduce((sum, spool) => sum + left(spool), 0);

/** The colour of a line that shows on these colours: light on dark ones, dark on light ones. */
const lineOn = (colors, strength) => (lightness(colors) < 120 ? white : black)(strength);

/** The part that is used, from the top: a little darker, with a thin line where the filament starts. Both are settings. */
function usedPart(spools, colors) {
  const full = spools.reduce((sum, spool) => sum + spool.label_weight, 0);
  const used = full ? Math.round(100 - (100 * totalLeft(spools)) / full) : 0;
  const dark = black(number("used_part_darker", 25));
  const line = number("used_part_line", 70);
  return used > 0 ? [`linear-gradient(${dark} calc(${used}% - 1px), ${line ? lineOn(colors, line) : dark} calc(${used}% - 1px) ${used}%, transparent ${used}%)`] : [];
}

/** The colours as saved: Bambuddy keeps two or more in extra_colors, and the first one also in rgba. */
function spoolColours(spool) {
  const extra = (spool.extra_colors ?? "").split(",").map((color) => `#${color.trim().replace("#", "").slice(0, 6)}`).filter((color) => /^#[0-9a-f]{6}$/i.test(color));
  return extra.length > 1 ? extra : [`#${(spool.rgba ?? "808080").slice(0, 6)}`];
}

// The spools with filament left per product, kept by every call that gets the list
let stock = new Map();
function keepStock(spools) {
  stock = new Map();
  for (const spool of spools) if (!spool.archived_at && left(spool) > 0) stock.set(product(spool), [...(stock.get(product(spool)) ?? []), spool.id]);
}

/** A mark at the right in the full colour when there is another equal spool: a corner or a bar, by the setting. */
function extraSpool(spool, colors, place) {
  const has = spool.extra ?? (spool.id !== undefined && !spool.archived_at && stock.get(product(spool))?.some((id) => id !== spool.id));
  const shape = { Corner: [135, 8], Bar: [90, 5] }[setting("input_select.card_extra_spool", "Corner")];
  if (!has || !shape || !place || ["popup", "inventory"].includes(place)) return [];
  const [degrees, size] = shape;
  const color = colors.at(-1);
  const line = lineOn([color], number("extra_spool_line", 35));
  return [`linear-gradient(${degrees}deg, transparent calc(100% - ${size}px), ${line} calc(100% - ${size}px) calc(100% - ${size - 1.5}px), ${color} calc(100% - ${size - 1.5}px))`];
}

/**
 * Draws the colours and the type of a spool as background pictures: the background colour itself stays as it is.
 * With the place where it shows also what is used of the spool, or of all equal ones of a tile: a setting per place.
 */
function paintSpool(el, spool, place, spools = [spool]) {
  const type = spool.effect_type;
  const saved = spoolColours(spool);
  const colors = type === "rainbow" && saved.length === 1 ? RAINBOW : saved;
  const steps = colors.map((color, i) => `${color} ${(i * 100) / colors.length}% ${((i + 1) * 100) / colors.length}%`).join(", ");
  const smooth = (list) => `linear-gradient(135deg, ${(list.length > 1 ? list : [list[0], list[0]]).join(", ")})`;
  const layers = [...extraSpool(spool, colors, place), ...(place && toggle(`used_part_in_${place}`, !["popup", "inventory"].includes(place)) ? usedPart(spools, colors) : []), ...finish(spool, colors), ...(type === "translucent" ? [smooth(colors.map((color) => color + Math.round(255 - 2.55 * number("clear_strength", 50)).toString(16).padStart(2, "0"))), "repeating-conic-gradient(#8a8a8a 0 25%, #f5f5f5 0 50%)"]
    : type === "multicolor" ? [`conic-gradient(${steps})`]
    : type === "dual-color" || type === "tri-color" ? [`linear-gradient(90deg, ${steps})`]
    : [smooth(colors)])];
  const image = layers.join(", ");
  // Only on a change: the printer card is painted again after each of its updates
  if (el.dataset.paint === image && el.style.backgroundImage) return;
  el.dataset.paint = image;
  el.style.backgroundImage = image;
  el.style.backgroundSize = layers.map((_, i) => (type === "translucent" && i === layers.length - 1 ? "8px 8px" : "auto")).join(", ");
  el.style.backgroundOrigin = "border-box";
}

function createSpoolSwatch(place, ...spools) {
  const el = create("span", "swatch");
  paintSpool(el, spools[0], place, spools);
  return el;
}

/** Bambuddy answers with 4xx when it refuses something: that is not an error for Home Assistant. */
async function bambuddy(hass, service, data = {}) {
  const result = await hass.connection.sendMessagePromise({
    type: "call_service", domain: "rest_command", service: `bambuddy_${service}`, service_data: data, return_response: true,
  });
  const { status, content } = result.response ?? {};
  if (status >= 200 && status < 300) {
    if (service === "list_spools") keepStock(content);
    return content;
  }
  const detail = content?.detail;
  const error = new Error(typeof detail === "string" ? detail : `Bambuddy did not accept it (${status ?? "no answer"})`);
  if (detail && typeof detail === "object" && !Array.isArray(detail)) error.detail = detail;
  throw error;
}

function when(text) {
  const date = new Date(/Z|[+-]\d\d:\d\d$/.test(text) ? text : `${text}Z`);
  return date.toLocaleString("en-GB", { weekday: "short", day: "numeric", month: "short", hour: "2-digit", minute: "2-digit" });
}

class BambuddyCard extends HTMLElement {
  setConfig(config) {
    this._config = config;
    if (!this.shadowRoot) this.attachShadow({ mode: "open" });
    this._card = document.createElement("ha-card");
    this._dialog = document.createElement("dialog");
    // The popup itself gets the focus, not its first button
    this._dialog.tabIndex = -1;
    this.shadowRoot.replaceChildren(create("style", "", STYLE), this._card, this._dialog);
    this._build();
  }

  connectedCallback() {
    this._timer = setInterval(() => this._look(), 2500);
    this._look();
  }

  disconnectedCallback() {
    clearInterval(this._timer);
  }

  set hass(hass) {
    this._hass = hass;
    if (states !== hass.states) {
      states = hass.states;
      settings = Object.keys(states).filter(isSetting).map((id) => states[id].state).join();
    }
    if (this._settings !== settings) {
      this._settings = settings;
      this._changed();
    }
    this._look();
  }

  /** Another setting: load and show again right away. */
  _changed() {
    this._time = 0;
  }

  _every() {
    return number("refresh_other", 30) * 1000;
  }

  _look() {
    if (!this._hass || !this._card || document.hidden || this._dialog.open || this._busy || Date.now() - (this._time ?? 0) < this._every()) return;
    this._refresh();
  }

  async _refresh() {
    this._time = Date.now();
    try {
      await this._load();
      this._show();
    } catch (error) {
      this._failed(error.message ?? String(error));
    }
  }

  /** The header as in the popups of Home Assistant: a cross, the title, and icons for what else is possible. */
  _header(title, ...options) {
    // A long name may break after a plus sign
    return create("div", "top", createOption("Close", "mdi:close", () => this._dialog.close()), create("h2", "", title.replace(/\+/g, "+\u200b")), ...options);
  }

  _open(...children) {
    this._dialog.replaceChildren(...children);
    if (this._dialog.open) return;
    this._dialog.showModal();
    this._dialog.focus();
  }

  /** Runs a change from the dialog: closes it when Bambuddy accepted, otherwise shows the reason in it. */
  async _run(work) {
    if (this._busy) return;
    this._busy = true;
    this._dialog.querySelector(".error")?.remove();
    try {
      await work();
      this._dialog.close();
      await this._refresh();
    } catch (error) {
      if (this._refused?.(error)) return;
      const text = create("div", "error", error.message ?? String(error));
      const actions = this._dialog.querySelector(".actions");
      actions ? actions.before(text) : this._dialog.append(text);
    } finally {
      this._busy = false;
    }
  }

  _question(title, text, label, className, work, back = () => this._dialog.close()) {
    this._open(
      this._header(title), create("p", "", text),
      create("div", "actions", createButton("Back", "", back), createButton(label, className, () => this._run(work))),
    );
  }
}

const jobName = (job) => (job.library_file_name ?? job.archive_name ?? `Print ${job.id}`).replace(/(\.gcode)?\.3mf$/i, "").replace(/_+/g, " ").trim();
const jobTrouble = (job) => job.error_message ?? (job.filament_short ? "not enough filament" : undefined);

function duration(seconds) {
  const minutes = Math.round((seconds ?? 0) / 60);
  return minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)} h ${minutes % 60} min`;
}

/** Time, weight and material of a print, as far as the settings show them. */
const jobFacts = (job, seconds) => [
  toggle("print_time") && seconds && duration(seconds),
  toggle("print_weight") && job.filament_used_grams && `${Math.round(job.filament_used_grams)} g`,
  toggle("print_material") && job.filament_type,
].filter(Boolean);

/** What the queue cards share: a waiting print with its state, and starting and cancelling it. */
class BambuddyJobsCard extends BambuddyCard {
  _text(job, state) {
    const sub = create("div", "sub", [...jobFacts(job, job.print_time_seconds), state].filter(Boolean).join(" · "));
    const trouble = jobTrouble(job);
    if (trouble) {
      sub.classList.add("error");
      sub.append(` · ${trouble}`);
    }
    return create("div", "text", create("div", "name", jobName(job)), sub);
  }

  _state(job) {
    if (job.manual_start) return "";
    if (job.scheduled_time) return `starts ${when(job.scheduled_time)}`;
    return job.waiting_reason ? job.waiting_reason.replaceAll("_", " ") : "starts by itself";
  }

  _buttons(job) {
    const buttons = [createButton("Cancel", "", () => this._cancel(job))];
    if (job.manual_start) buttons.unshift(createButton("Start", "primary", () => this._start(job)));
    return buttons;
  }

  /** The page of this print in the 3D viewer of Bambuddy. */
  _viewer(job) {
    const url = this._config.bambuddy_url;
    const id = job.library_file_id ?? job.archive_id;
    if (!url || !id) return undefined;
    const query = new URLSearchParams({ [job.library_file_id ? "library_file" : "archive"]: id, ...(job.plate_id ? { plate: job.plate_id } : {}) });
    return `${url.replace(/\/$/, "")}/gcode-viewer?${query}`;
  }

  /**
   * A link to the 3D viewer. It opens in a dialog when Home Assistant and Bambuddy are used under the same domain
   * (ha.example.org and bambuddy.example.org): only then the sign-in works in it. Otherwise it opens a new tab.
   * Also in the app of Home Assistant: Google refuses to sign in inside an app, a new tab opens in the browser of the phone.
   */
  _link(el, job, url) {
    const domain = (host) => host.split(".").slice(1).join(".");
    const { protocol, hostname } = new URL(url);
    el.href = url;
    el.target = "_blank";
    el.rel = "noopener";
    const inApp = /; wv\)|Home Assistant\//.test(navigator.userAgent) || window.externalApp || window.externalAppV2 || window.webkit?.messageHandlers?.getExternalAuth;
    if (!inApp && protocol === location.protocol && /[a-z]/i.test(hostname) && domain(hostname) === domain(location.hostname)) {
      el.addEventListener("click", (event) => {
        if (event.ctrlKey || event.metaKey || event.shiftKey) return;
        event.preventDefault();
        this._show3d(job, url);
      });
    }
    return el;
  }

  _show3d(job, url) {
    const frame = create("iframe");
    frame.src = url;
    frame.title = `3D view of ${jobName(job)}`;
    const tab = createOption("New tab", "mdi:open-in-new");
    tab.href = url;
    tab.target = "_blank";
    tab.rel = "noopener";
    tab.addEventListener("click", () => this._dialog.close());
    this._open(this._header(jobName(job), tab), create("div", "crop", frame));
    this._dialog.className = "viewer";
    // A step in the history, so the back button of the phone and the one inside the viewer close the dialog and not the page
    let stepped = true;
    history.pushState({ ...history.state, bambuddyViewer: true }, "");
    const popped = () => {
      stepped = false;
      this._dialog.close();
    };
    window.addEventListener("popstate", popped, { once: true });
    // The viewer holds the whole print: free that memory
    this._dialog.addEventListener("close", () => {
      window.removeEventListener("popstate", popped);
      this._dialog.className = "";
      this._dialog.replaceChildren();
      if (stepped && history.state?.bambuddyViewer) history.back();
    }, { once: true });
  }

  /** The picture of the slicer, or undefined when the file has none. */
  async _askPicture(job, pixels = 360) {
    const id = job.library_file_id ?? job.archive_id;
    if (!id) return undefined;
    const { image } = await bambuddy(this._hass, "get_print_picture", { source: job.library_file_id ? "library" : "archive", id, plate_id: job.plate_id });
    return image ? cropped(image, pixels) : undefined;
  }

  /** A dialog with the picture and an icon for the 3D viewer. */
  async _preview(job) {
    const picture = create("div", "large", "Loading…");
    const url = this._viewer(job);
    const options = url ? [this._link(createOption("Open in 3D", "mdi:rotate-3d"), job, url)] : [];
    this._open(this._header(jobName(job), ...options), picture);
    try {
      const image = await this._askPicture(job, 1080);
      if (!image) {
        picture.textContent = "This print has no picture";
        return;
      }
      const img = create("img");
      img.src = image;
      img.alt = "";
      picture.replaceChildren(img);
    } catch (error) {
      picture.textContent = error.message ?? String(error);
    }
  }

  _cancel(job) {
    this._refused = undefined;
    this._question(`Cancel ${jobName(job)}?`, "It disappears from the queue. The file stays in Bambuddy.", "Cancel print", "danger",
      () => bambuddy(this._hass, "cancel_queue_item", { id: job.id }));
  }

  _start(job) {
    this._refused = ({ detail }) => {
      const lines = missingFilament(detail);
      if (!lines) return false;
      this._question(`Start ${jobName(job)}?`, lines, "Print anyway", "danger",
        () => bambuddy(this._hass, "start_queue_item", { id: job.id, skip_filament_check: true }));
      return true;
    };
    this._question(`Start ${jobName(job)}?`, "The printer starts as soon as it is free. Is the plate empty?", "Start print", "primary",
      () => bambuddy(this._hass, "start_queue_item", { id: job.id }));
  }
}

/** The reason in words when Bambuddy refuses a start because of the filament. */
function missingFilament(detail) {
  if (!["unmatched_filament", "insufficient_filament"].includes(detail?.code)) return undefined;
  const short = (row) => `${row.filament_type} needs ${Math.round(row.required_grams)} g, `
    + (row.remaining_grams == null ? "unknown how much is left" : `${Math.round(row.remaining_grams)} g left`);
  return [
    detail.missing?.length && `Not in the printer: ${detail.missing.join("; ")}.`,
    detail.deficit?.length && `Not enough: ${detail.deficit.map(short).join("; ")}.`,
  ].filter(Boolean).join(" ") || "Bambuddy misses filament for this print.";
}

const waiting = async (hass) => (await bambuddy(hass, "list_queue")).filter((job) => job.status === "pending")
  .sort((a, b) => a.position - b.position || a.id - b.id);

class BambuddyQueueCard extends BambuddyJobsCard {
  _build() {
    this.hidden = true;
  }

  async _load() {
    this._jobs = await waiting(this._hass);
    if (!this._jobs.length) return;
    try {
      this._loaded = new Map((await bambuddy(this._hass, "list_loaded_spools")).map((slot) => [trayNumber(slot.ams_id, slot.tray_id), slot.spool]));
    } catch {
      // Without the spools the colours of the file show
      this._loaded = new Map();
    }
  }

  /** One swatch per filament: the spool in the chosen slot, or the colours of the file while a slot has no spool. */
  _colours(job) {
    const spools = [...new Set((job.ams_mapping ?? []).filter((number) => number >= 0))].map((number) => this._loaded.get(number));
    return create("span", "swatches", ...(spools.length && spools.every(Boolean)
      ? spools.map((spool) => createSpoolSwatch("queue", spool))
      : (job.filament_color ?? "").split(",").map((color) => createSwatch(color.trim()))));
  }

  _failed() {
    // The printer card already shows that Bambuddy is not reachable
    this._hide(true);
  }

  /** Home Assistant takes a hidden card off the page; the event tells it to look again. */
  _hide(hidden) {
    if (this.hidden === hidden) return;
    this.hidden = hidden;
    this.dispatchEvent(new CustomEvent("card-visibility-changed", { detail: { value: !hidden }, bubbles: true, composed: true }));
  }

  _show() {
    this._hide(!this._jobs.length);
    const max = this._config.max ?? number("waiting_prints", 3);
    this._card.replaceChildren(...this._jobs.slice(0, max).map((job) => {
      const look = createButton(this._colours(job), "look", () => this._preview(job));
      look.append(this._text(job, this._state(job)));
      look.title = "Show the picture";
      return create("div", "job", look, ...this._buttons(job));
    }));
    const rest = this._jobs.slice(max);
    if (!rest.length) return;
    const trouble = rest.filter(jobTrouble).length;
    const time = rest.reduce((sum, job) => sum + (job.print_time_seconds ?? 0), 0);
    this._card.append(createButton(`${rest.length} more · ${duration(time)}${trouble ? ` · ${trouble} with a problem` : ""}`, `more${trouble ? " error" : ""}`, () => {
      if (!this._config.more_path) return;
      this.dispatchEvent(new CustomEvent("hass-action", {
        detail: { config: { tap_action: { action: "navigate", navigation_path: this._config.more_path } }, action: "tap" }, bubbles: true, composed: true,
      }));
    }));
  }

  getCardSize() {
    return Math.min(this._jobs?.length ?? 0, 4);
  }
}

// The numbers Bambuddy uses in a print for the slots: 0 to 15 for AMS A to D, 28 to 36 for the AMS 3H, 128 and up for an AMS HT
const trayNumber = (ams, tray) => (ams === 32 ? 28 + tray : ams >= 128 ? ams + tray : ams * 4 + tray);
const letter = (index) => String.fromCharCode(65 + index);
const unitName = (ams) => (ams === 32 ? "3H" : ams >= 128 ? `HT ${letter(ams - 128)}` : `AMS ${letter(ams)}`);
// An AMS HT has one slot
const slotName = (ams, tray) => (ams >= 128 ? unitName(ams) : `${unitName(ams)} slot ${tray + 1}`);
const unitOfTray = (number) => (number >= 128 ? number : number >= 28 ? 32 : Math.floor(number / 4));

/** The spools in the units that are connected now: Bambuddy remembers the spools of a disconnected unit. */
const inPrinter = (loaded, status) => (status.ams?.length ? loaded.filter((slot) => status.ams.some((unit) => unit.id === slot.ams_id)) : loaded);

/** The picture without its empty border: the slicer draws the whole plate, so a print can be very small in it. */
async function cropped(source, pixels) {
  const image = new Image();
  image.src = source;
  await image.decode();
  const canvas = document.createElement("canvas");
  canvas.width = image.naturalWidth;
  canvas.height = image.naturalHeight;
  const context = canvas.getContext("2d");
  context.drawImage(image, 0, 0);
  const { data, width, height } = context.getImageData(0, 0, canvas.width, canvas.height);
  let [left, top, right, bottom] = [width, height, -1, -1];
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      if (data[(y * width + x) * 4 + 3] < 40) continue;
      left = Math.min(left, x);
      right = Math.max(right, x);
      top = Math.min(top, y);
      bottom = y;
    }
  }
  if (right < 0) return source;
  const size = Math.max(right - left, bottom - top) + 1;
  canvas.width = canvas.height = pixels;
  context.imageSmoothingQuality = "high";
  context.drawImage(image, (left + right + 1 - size) / 2, (top + bottom + 1 - size) / 2, size, size, pixels / 30, pixels / 30, pixels * 14 / 15, pixels * 14 / 15);
  return canvas.toDataURL();
}

class BambuddyQueueManagerCard extends BambuddyJobsCard {
  _build() {
    this._filaments = new Map();
    this._pictures = new Map();
    this._archives = new Map();
    this._card.append(create("div", "message", "Loading…"));
  }

  _every() {
    return number("refresh_queue", 10) * 1000;
  }

  _failed(text) {
    this._card.replaceChildren(create("div", "message error", text));
  }

  async _load() {
    const [jobs, status, spools, loaded, history] = await Promise.all([
      waiting(this._hass), ...["printer_status", "list_spools", "list_loaded_spools"].map((name) => bambuddy(this._hass, name)),
      bambuddy(this._hass, "list_queue_history", { limit: 30 }),
    ]);
    const names = new Map(loaded.map((slot) => [trayNumber(slot.ams_id, slot.tray_id), spools.find((spool) => spool.id === slot.spool_id)]));
    this._slots = new Map((status.ams ?? []).filter((unit) => unit.id < 4 || unit.id === 32 || unit.id >= 128).flatMap((unit) => unit.tray.map((tray, index) => {
      const id = Number(tray.id ?? index);
      const spool = names.get(trayNumber(unit.id, id));
      return [trayNumber(unit.id, id), {
        unit: unit.id, place: slotName(unit.id, id), type: tray.tray_type, swatch: () => (spool ? createSpoolSwatch("queue", spool) : createSwatch(`#${tray.tray_color ?? ""}`)),
        spool: spool && { name: title(spool), left: left(spool) },
      }];
    })));
    this._jobs = jobs;
    this._status = status;
    // Taken out of the queue before it started: that was never a print
    this._history = (history.items ?? []).filter((job) => job.started_at || !["cancelled", "skipped"].includes(job.status)).slice(0, number("last_prints", 5));
    await Promise.all(jobs.map((job) => this._loadFilaments(job)));
    await Promise.all(this._history.map((job) => this._loadArchive(job)));
    this._loadPictures();
  }

  /** What the archive knows about a finished print. The video comes a little later than the end of the print. */
  async _loadArchive(job) {
    const known = this._archives.get(job.archive_id);
    if (!job.archive_id || known?.timelapse_path || (known && Date.now() - new Date(job.completed_at) > 1800000)) return;
    try {
      this._archives.set(job.archive_id, await bambuddy(this._hass, "get_archive", { id: job.archive_id }));
    } catch {
      // The queue itself says enough
    }
  }

  /** The picture of the slicer. Asked only once, and after the rest: the queue does not wait for it. */
  async _loadPictures() {
    for (const job of [...this._jobs, ...this._history]) {
      const id = job.library_file_id ?? job.archive_id;
      if (!id || this._pictures.has(job.id)) continue;
      this._pictures.set(job.id, null);
      try {
        const image = await this._askPicture(job);
        if (!image) continue;
        this._pictures.set(job.id, image);
        this._card.querySelector(`.picture[data-job="${job.id}"]`)?.replaceWith(this._picture(job));
      } catch {
        // The icon stays
      }
    }
  }

  _pictureOf(job) {
    return toggle("print_picture") ? [this._picture(job)] : [];
  }

  _picture(job) {
    const el = create("button", "picture");
    el.type = "button";
    el.dataset.job = job.id;
    el.title = "Show the picture";
    el.setAttribute("aria-label", `Show the picture: ${jobName(job)}`);
    el.addEventListener("click", () => this._preview(job));
    const image = this._pictures.get(job.id);
    if (image) {
      const img = create("img");
      img.src = image;
      img.alt = "";
      el.append(img);
    } else {
      const icon = create("ha-icon");
      icon.icon = /^swatch/i.test(jobName(job)) ? "mdi:palette-swatch" : "mdi:cube-outline";
      el.append(icon);
    }
    return el;
  }

  /** The colours of a print do not change, so they are asked only once. */
  async _loadFilaments(job) {
    if (this._filaments.has(job.id)) return;
    const source = job.library_file_id ? "library" : "archive";
    const id = job.library_file_id ?? job.archive_id;
    if (!id) return;
    try {
      const { filaments } = await bambuddy(this._hass, "list_print_filaments", { source, id, plate_id: job.plate_id });
      this._filaments.set(job.id, filaments.filter((filament) => filament.used_in_plate !== false && filament.used_grams > 0));
    } catch {
      // Without the colours the print can still be started, moved and cancelled
    }
  }

  _show() {
    const staged = this._jobs.filter((job) => job.manual_start);
    const time = this._jobs.reduce((sum, job) => sum + (job.print_time_seconds ?? 0), 0);
    const head = create("div", "head", this._jobs.length ? `Queue · ${this._jobs.length} · ${duration(time)}` : "The queue is empty");
    if (staged.length > 1) head.append(createButton("Start all", "primary", () => this._startAll(staged)));
    this._card.replaceChildren(...this._printer(), head, ...this._jobs.map((job, index) => this._print(job, index)));
    if (this._history.length) this._card.append(create("div", "head", "Last prints"), ...this._history.map((job) => this._old(job)));
  }

  _printer() {
    const { connected, state, progress, remaining_time, awaiting_plate_clear, stg_cur_name, layer_num, total_layers } = this._status;
    const busy = ["RUNNING", "PAUSE", "PREPARE", "SLICING"].includes(state);
    const name = (this._status.subtask_name ?? "").replace(/_+/g, " ").trim();
    const line = (first, second) => create("div", "text", create("div", "name", first), create("div", "sub", second));
    if (!connected) return [create("div", "status", line("Printer offline", "Bambuddy has no connection with the printer"))];
    if (busy) {
      const bar = create("span");
      bar.style.width = `${progress ?? 0}%`;
      const end = new Date(Date.now() + (remaining_time ?? 0) * 60000).toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit" });
      const facts = [state === "PAUSE" ? "Paused" : (stg_cur_name || "Printing"), `${duration((remaining_time ?? 0) * 60)} left`, `ends ${end}`, total_layers && `layer ${layer_num} / ${total_layers}`];
      return [create("div", "status", line(name || "Printing", facts.filter(Boolean).join(" · ")), create("div", "name", `${Math.round(progress ?? 0)} %`)), create("div", "progress", bar)];
    }
    if (!awaiting_plate_clear) return [create("div", "status", line("Ready to print", "The plate is empty"))];
    return [create("div", "status", line(name ? `${name} is done` : "The last print is done", "The next print waits until the plate is empty"),
      createButton("Plate cleared", "primary", () => this._clearPlate()))];
  }

  _clearPlate() {
    this._refused = undefined;
    const next = this._jobs.find((job) => !job.manual_start && !job.scheduled_time);
    this._question("Is the plate empty?", next ? `${jobName(next)} then starts right away.` : "No print starts yet: the waiting prints need Start first.",
      "Plate cleared", "primary", () => bambuddy(this._hass, "clear_plate"));
  }

  _print(job, index) {
    const slots = create("div", "slots", ...(this._filaments.get(job.id) ?? []).map((filament) => this._slot(job, filament)));
    const row = create("div", "line", slots);
    if (this._jobs.length > 1) {
      const last = this._jobs.length - 1;
      row.append(create("div", "order", ...[
        ["Move to top", "mdi:arrow-collapse-up", 0, index === 0], ["Move up", "mdi:chevron-up", index - 1, index === 0],
        ["Move down", "mdi:chevron-down", index + 1, index === last],
      ].map(([label, name, target, disabled]) => {
        const icon = create("ha-icon");
        icon.icon = name;
        const button = createButton(icon, "", () => this._move(index, target));
        button.title = label;
        button.setAttribute("aria-label", `${label}: ${jobName(job)}`);
        button.disabled = disabled;
        return button;
      })));
    }
    const text = this._text(job, job.manual_start ? "waits for Start" : this._state(job));
    // A long name may break after a plus sign
    const name = text.querySelector(".name");
    name.textContent = name.textContent.replace(/\+/g, "+\u200b");
    return create("div", "print", create("div", "job", ...this._pictureOf(job), text, ...this._buttons(job)), row);
  }

  _slot(job, filament) {
    const number = job.ams_mapping?.[filament.slot_id - 1] ?? -1;
    const slot = this._slots.get(number);
    const gone = !slot && number >= 0 && this._slots.size > 0;
    const text = gone ? `${unitName(unitOfTray(number))} not connected` : !slot ? `${filament.type} · chosen at start` : `${slot.place.replace(" slot ", "-")} ${slot.spool?.name ?? slot.type ?? "empty"}`;
    const fits = slot ? slot.type === filament.type : !gone;
    const button = createButton(slot?.type ? slot.swatch() : createSwatch(filament.color), `slot${fits ? "" : " error"}`, () => this._choose(job, filament, number));
    button.append(text);
    return button;
  }

  _choose(job, filament, current) {
    this._refused = undefined;
    const units = this._config.units;
    const choices = [...this._slots].filter(([, slot]) => slot.type === filament.type && (!units || units.includes(slot.unit)));
    if (units) choices.sort(([, a], [, b]) => units.indexOf(a.unit) - units.indexOf(b.unit));
    const pick = (number) => this._run(async () => {
      const mapping = [...(job.ams_mapping ?? [])];
      while (mapping.length < Math.max(...this._filaments.get(job.id).map((other) => other.slot_id))) mapping.push(-1);
      mapping[filament.slot_id - 1] = number;
      await bambuddy(this._hass, "update_queue_item", { id: job.id, changes: { ams_mapping: mapping } });
    });
    this._open(
      this._header(`Slot for colour ${filament.slot_id}`),
      create("p", "", `${jobName(job)} needs ${Math.max(1, Math.round(filament.used_grams))} g ${filament.type}. `, choices.length ? "" : "No slot has this material.", createSwatch(filament.color)),
      create("div", "choices", ...choices.map(([number, slot]) => {
        const button = createButton(slot.swatch(), `choice${number === current ? " on" : ""}`, () => (number === current ? this._dialog.close() : pick(number)));
        button.append(create("span", "text", [slot.place, slot.spool?.name ?? slot.type, slot.spool && `${slot.spool.left} g`].filter(Boolean).join(" · ")));
        return button;
      })),
    );
    this._dialog.querySelector("p .swatch").style.cssText += "display: inline-block; vertical-align: middle;";
  }

  async _move(from, to) {
    if (this._busy) return;
    this._busy = true;
    this._jobs.splice(to, 0, ...this._jobs.splice(from, 1));
    this._show();
    try {
      await bambuddy(this._hass, "reorder_queue", { items: this._jobs.map((job, index) => ({ id: job.id, position: index + 1 })) });
      this._busy = false;
      await this._refresh();
    } catch (error) {
      this._busy = false;
      await this._refresh();
      this._card.prepend(create("div", "message error", error.message ?? String(error)));
    }
  }

  _startAll(jobs) {
    this._refused = undefined;
    this._question(`Start all ${jobs.length} prints?`, "They print one after another. After each print the next one waits until you tap Plate cleared.", "Start all", "primary", async () => {
      const refused = [];
      for (const job of jobs) {
        try {
          await bambuddy(this._hass, "start_queue_item", { id: job.id });
        } catch (error) {
          refused.push(`${jobName(job)}: ${missingFilament(error.detail) ?? error.message}`);
        }
      }
      if (refused.length) {
        this._time = 0;
        throw new Error(`Not started: ${refused.join(" ")}`);
      }
    });
  }

  _old(job) {
    const archive = this._archives.get(job.archive_id);
    // The archive has the name of the file, as the queue had; the job only has the title of the model
    if (archive?.filename) job.archive_name = archive.filename;
    const icon = create("ha-icon");
    icon.icon = job.status === "completed" ? "mdi:check" : "mdi:close";
    icon.title = job.status;
    const seconds = archive?.actual_time_seconds ?? job.print_time_seconds;
    const text = create("div", "text",
      create("div", "name", jobName(job).replace(/\+/g, "+\u200b")),
      create("div", "sub", jobFacts(job, seconds).join(" · ")),
      create("div", "sub result", icon, [job.status !== "completed" && job.status, job.completed_at && when(job.completed_at)].filter(Boolean).join(" · ")));
    if (job.error_message) text.append(create("div", "sub error", job.error_message));
    const row = create("div", "job", ...this._pictureOf(job), text);
    if (archive?.timelapse_path && toggle("print_timelapse")) row.append(createButton("Timelapse", "", () => this._timelapse(job)));
    return create("div", `print ${job.status}`, row);
  }

  /** The video, in parts: rest_command cannot stream it. */
  async _timelapse(job) {
    const place = create("div", "large", "Loading…");
    const mine = () => this._dialog.open && place.isConnected;
    this._open(this._header(jobName(job)), place);
    try {
      const data = [];
      for (let part = 0, parts = 1; part < parts; part++) {
        const answer = await bambuddy(this._hass, "get_timelapse", { id: job.archive_id, part });
        if (!mine()) return;
        parts = answer.parts;
        data.push(Uint8Array.from(atob(answer.part), (char) => char.charCodeAt(0)));
        place.textContent = `Loading… ${Math.round(((part + 1) / parts) * 100)} %`;
      }
      const video = create("video");
      const url = URL.createObjectURL(new Blob(data, { type: "video/mp4" }));
      Object.assign(video, { src: url, autoplay: true, muted: true, playsInline: true });
      video.addEventListener("error", () => { place.textContent = "This video cannot be played here"; });
      // No controls of the browser: they stay over the last image. A tap on the video pauses it
      const icon = create("ha-icon");
      const toggle = () => (video.paused || video.ended ? video.play() : video.pause());
      const control = createButton(icon, "control", toggle);
      let dragging = false;
      let resume = false;
      const still = () => {
        const playing = dragging ? resume : !video.paused && !video.ended;
        const [name, title] = playing ? ["pause", "Pause"] : video.ended ? ["replay", "Play again"] : ["play", "Play"];
        icon.icon = `mdi:${name}`;
        control.title = title;
        control.setAttribute("aria-label", title);
      };
      for (const event of ["play", "pause", "ended", "seeked"]) video.addEventListener(event, still);
      const slider = create("input", "slider");
      Object.assign(slider, { type: "range", min: 0, max: 1, step: "any", value: 0 });
      slider.setAttribute("aria-label", "Position in the video");
      slider.addEventListener("input", () => {
        if (!dragging) {
          dragging = true;
          resume = !video.paused && !video.ended;
          video.pause();
        }
        video.currentTime = slider.value * video.duration;
      });
      slider.addEventListener("change", () => {
        dragging = false;
        if (resume && slider.value < 1) video.play();
        still();
      });
      const follow = () => {
        if (!video.isConnected) return;
        if (!dragging && video.duration) slider.value = video.currentTime / video.duration;
        requestAnimationFrame(follow);
      };
      video.addEventListener("click", toggle);
      this._dialog.append(create("div", "actions", control, slider));
      this._dialog.classList.add("video");
      place.replaceChildren(video);
      still();
      follow();
      this._dialog.addEventListener("close", () => {
        this._dialog.classList.remove("video");
        video.remove();
        URL.revokeObjectURL(url);
      }, { once: true });
    } catch (error) {
      if (mine()) place.textContent = error.message ?? String(error);
    }
  }

  getCardSize() {
    return 3 + (this._jobs?.length ?? 0) * 2;
  }
}

const FIELDS = [
  { key: "color_name", label: "Colour name", wide: true },
  { key: "brand", label: "Brand", choose: "New brand…" },
  { key: "material", label: "Material", choose: "New material…" },
  { key: "effect_type", label: "Type" },
  { key: "left", label: "Left (g)", number: true },
  { key: "label_weight", label: "Full spool (g)", number: true },
  { key: "note", label: "Note" },
];

const product = (spool) => [spool.brand, spool.material, spool.subtype, spool.color_name, spool.rgba, spool.extra_colors, spool.effect_type].join("|").toLowerCase();
const kind = (spool) => [spool.brand, spool.material, spool.subtype].filter(Boolean).join(" ");
const title = (spool) => spool.color_name || spool.note || `Spool ${spool.id}`;

class BambuddySpoolsCard extends BambuddyCard {
  _build() {
    // Until a filter is chosen here: the setting
    this._filter = undefined;
    this._search = create("input");
    this._search.type = "search";
    this._search.placeholder = "Search a colour or brand";
    this._search.setAttribute("aria-label", "Search a colour or brand");
    this._search.addEventListener("input", () => this._show());
    this._filters = create("div", "filters");
    this._list = create("div", "", create("div", "message", "Loading…"));
    this._card.append(create("div", "tools", this._search, createButton("Add spool", "primary", () => this._add())), this._filters, this._list);
  }

  async _load() {
    const [spools, loaded, status] = await Promise.all(["list_spools", "list_loaded_spools", "printer_status"].map((name) => bambuddy(this._hass, name)));
    this._spools = spools;
    this._places = new Map(inPrinter(loaded, status).map((slot) => [slot.spool_id, slotName(slot.ams_id, slot.tray_id)]));
  }

  _failed(text) {
    this._list.replaceChildren(create("div", "message error", text));
  }

  _show() {
    if (!this._spools) return;
    const active = this._spools.filter((spool) => !spool.archived_at);
    const counts = new Map([["All", active.length]]);
    for (const { material } of active) counts.set(material, (counts.get(material) ?? 0) + 1);
    if (this._places.size) counts.set("In printer", active.filter((spool) => this._places.has(spool.id)).length);
    if (active.length < this._spools.length) counts.set("Archived", this._spools.length - active.length);
    const chosen = this._filter ?? setting("input_select.card_spools_open_with", "All");
    const filter = counts.has(chosen) ? chosen : "All";
    this._filters.replaceChildren(...[...counts].map(([name, count]) => {
      const button = createButton(`${name} ${count}`, name === filter ? "on" : "", () => { this._filter = name; this._show(); });
      button.setAttribute("aria-pressed", String(name === filter));
      return button;
    }));

    const words = this._search.value.toLowerCase().split(/\s+/).filter(Boolean);
    const from = filter === "Archived" ? this._spools.filter((spool) => spool.archived_at) : active;
    const groups = new Map();
    for (const spool of from) {
      if (filter === "In printer" ? !this._places.has(spool.id) : !["All", "Archived", spool.material].includes(filter)) continue;
      const text = `${kind(spool)} ${spool.color_name ?? ""} ${spool.note ?? ""}`.toLowerCase();
      if (!words.every((word) => text.includes(word))) continue;
      const products = groups.get(kind(spool)) ?? new Map();
      const key = toggle("spools_combine_equal") ? product(spool) : spool.id;
      groups.set(kind(spool), products.set(key, [...(products.get(key) ?? []), spool]));
    }
    const byLeft = { "Least left": 1, "Most left": -1 }[setting("input_select.card_spools_sort", "Name")] ?? 0;
    const order = (a, b) => byLeft * (totalLeft(a) - totalLeft(b)) || title(a[0]).localeCompare(title(b[0]));
    const sorted = [...groups].sort(([a], [b]) => a.localeCompare(b));
    this._list.replaceChildren(...sorted.flatMap(([name, products]) => [
      create("div", "group", name),
      create("div", "grid", ...[...products.values()].sort(order).map((spools) => this._tile(spools))),
    ]));
    if (!sorted.length) this._list.append(create("div", "message", "No spools found"));
  }

  _tile(spools) {
    const total = totalLeft(spools);
    const places = spools.map((spool) => this._places.get(spool.id)).filter(Boolean);
    const facts = [spools.length > 1 && `${spools.length}×`, `${total} g`, ...places].filter(Boolean).join(" · ");
    const el = create("button", "", createSpoolSwatch("spools", ...spools), create("span", "text",
      create("div", "name", title(spools[0])), create("div", `sub${total < number("spools_low_below", 150) ? " low" : ""}`, facts)));
    // The spool in the printer first, then the one with the least left
    const order = [...spools].sort((a, b) => this._places.has(b.id) - this._places.has(a.id) || left(a) - left(b));
    el.addEventListener("click", () => (order[0].archived_at ? this._archived(order[0], order) : this._edit(order[0], order)));
    return el;
  }

  _which(spool, spools, open) {
    if (spools.length < 2) return [];
    return [create("div", "which", ...spools.map((other) => createButton(
      [`${left(other)} g`, this._places.get(other.id)].filter(Boolean).join(" · "), other === spool ? "on" : "", () => open(other, spools),
    )))];
  }

  _form(values, extra = []) {
    const inputs = {};
    const el = create("div", "fields", ...[...FIELDS, ...extra].map(({ key, label, number, choose, wide }) => {
      if (key === "effect_type") {
        inputs[key] = create("select");
        inputs[key].append(...Object.entries(TYPES).map(([value, name]) => new Option(name, value)));
        inputs[key].value = values[key] ?? "";
        return create("label", "", label, inputs[key]);
      }
      const input = create("input");
      input.autocomplete = "off";
      if (number) input.inputMode = "numeric";
      input.value = values[key] ?? "";
      inputs[key] = input;
      const field = create("label", wide ? "wide" : "", label, ...(choose ? [this._select(input, key, label, choose)] : []), input);
      return field;
    }));
    const { row, value } = this._colours(spoolColours(values), inputs);
    inputs.colours = value;
    el.firstElementChild.after(row);
    return { el, inputs };
  }

  /** The colours of a spool with buttons for more and less. The type follows the number of colours, and the other way round. */
  _colours(colors, { effect_type: type, color_name: name, material, label_weight: full, left: rest }) {
    const value = { get value() { return colors.join(","); } };
    const swatch = create("span", "swatch");
    const list = create("div", "inputs");
    const paint = () => paintSpool(swatch, {
      rgba: colors[0].slice(1), extra_colors: value.value, effect_type: type.value, color_name: name.value.trim(), material: material.value,
      label_weight: Number(full.value) || 0, weight_used: Math.max(0, Number(full.value) - Number(rest.value)) || 0,
    }, "popup");
    const less = createButton("−", "", () => count(colors.length - 1, true));
    const more = createButton("+", "", () => count(colors.length + 1, true));
    less.setAttribute("aria-label", "Remove the last colour");
    more.setAttribute("aria-label", "Add a colour");
    const count = (number, follow) => {
      while (colors.length < number) colors.push("#808080");
      colors.length = number;
      if (follow && (["", "dual-color", "tri-color", "multicolor"].includes(type.value) || (number === 1 && type.value === "gradient"))) {
        type.value = { 1: "", 2: "dual-color", 3: "tri-color" }[number] ?? "multicolor";
      }
      list.replaceChildren(...colors.map((color, index) => {
        const input = create("input");
        input.type = "color";
        input.value = color;
        input.setAttribute("aria-label", `Colour ${index + 1}`);
        input.addEventListener("input", () => {
          colors[index] = input.value;
          paint();
        });
        return input;
      }));
      less.disabled = number === 1;
      more.disabled = number === MAX_COLOURS;
      paint();
    };
    for (const input of [name, material, full, rest]) input.addEventListener("input", paint);
    type.addEventListener("change", () => {
      const fixed = { "": 1, "dual-color": 2, "tri-color": 3 }[type.value];
      count(fixed ?? (["gradient", "multicolor"].includes(type.value) ? Math.max(2, colors.length) : colors.length));
    });
    count(colors.length);
    return { value, row: create("div", "wide", create("label", "", "Colours"), create("div", "colours", swatch, list, less, more)) };
  }

  /** A dropdown with the values in use, and a last choice that shows the text field for a new one. */
  _select(input, key, label, other) {
    const select = create("select");
    const values = [...new Set([...this._spools.map((spool) => spool[key]), input.value].filter(Boolean))].sort((a, b) => a.localeCompare(b));
    select.append(new Option("Choose…", ""), ...values.map((value) => new Option(value, value)), new Option(other, "\n"));
    select.value = input.value;
    input.hidden = true;
    input.setAttribute("aria-label", label);
    select.addEventListener("change", () => {
      const typed = select.value === "\n";
      input.value = typed ? "" : select.value;
      input.dispatchEvent(new Event("input"));
      if (!typed) return;
      select.hidden = true;
      input.hidden = false;
      input.focus();
    });
    // Nothing typed: back to the dropdown
    input.addEventListener("blur", () => {
      if (input.value.trim()) return;
      input.hidden = true;
      select.hidden = false;
      select.value = "";
    });
    return select;
  }

  /** The filled in values as Bambuddy knows them. */
  _read(inputs) {
    const text = (key) => inputs[key].value.trim();
    const number = (key, name, min) => {
      const value = Number(text(key).replace(",", "."));
      if (!text(key) || !Number.isFinite(value) || value < min) throw new Error(`Fill in a number at "${name}"`);
      return value;
    };
    if (!text("material")) throw new Error('Fill in "Material"');
    const label_weight = Math.round(number("label_weight", "Full spool (g)", 1));
    const grams = number("left", "Left (g)", 0);
    if (grams > label_weight) throw new Error("There can't be more left than on a full spool");
    const colors = inputs.colours.value.split(",").map((color) => color.slice(1));
    return {
      color_name: text("color_name") || null, brand: text("brand") || null, material: text("material"), note: text("note") || null,
      rgba: `${colors[0]}ff`, extra_colors: colors.length > 1 ? colors.join(",") : null, effect_type: inputs.effect_type.value || null, label_weight, weight_used: label_weight - grams,
    };
  }

  _edit(spool, spools) {
    this._refused = undefined;
    const values = { ...spool, left: left(spool) };
    const { el, inputs } = this._form(values);
    const before = Object.fromEntries(Object.entries(inputs).map(([key, input]) => [key, input.value]));
    const save = async () => {
      const read = this._read(inputs);
      const changed = (key) => inputs[key].value !== before[key];
      const changes = {};
      for (const key of ["color_name", "brand", "material", "note", "label_weight", "effect_type"]) if (changed(key)) changes[key] = read[key];
      if (changed("colours")) Object.assign(changes, { rgba: read.rgba, extra_colors: read.extra_colors });
      // The grams only when they were changed: a print may have used some since
      if (changed("left") || changed("label_weight")) changes.weight_used = read.weight_used;
      if (Object.keys(changes).length) await bambuddy(this._hass, "update_spool", { id: spool.id, changes });
    };
    const place = this._places.get(spool.id);
    const archive = () => this._question(
      `Archive ${title(spool)}?`, `Use this when the spool is empty.${place ? ` It is also taken out of ${place}.` : ""} You can restore it under Archived.`,
      "Archive", "danger", () => bambuddy(this._hass, "archive_spool", { id: spool.id }), () => this._edit(spool, spools),
    );
    this._open(
      this._header(`${kind(spool)} ${title(spool)}`, createOption("Add same", "mdi:content-copy", () => this._add(spool)), createOption("Archive", "mdi:archive-arrow-down-outline", archive)),
      ...this._which(spool, spools, (...args) => this._edit(...args)), el,
      create("div", "actions", createButton("Save", "primary", () => this._run(save))),
    );
  }

  _archived(spool, spools) {
    this._refused = undefined;
    const back = () => this._archived(spool, spools);
    const remove = () => this._question(`Delete ${title(spool)}?`, "The spool and its usage are gone for good.", "Delete", "danger",
      () => bambuddy(this._hass, "delete_spool", { id: spool.id }), back);
    this._open(
      this._header(`${kind(spool)} ${title(spool)}`, createOption("Delete", "mdi:delete-outline", remove)), ...this._which(spool, spools, (...args) => this._archived(...args)),
      create("p", "", `Archived ${when(spool.archived_at)} with ${left(spool)} g left.`),
      create("div", "actions", createButton("Restore", "primary", () => this._run(() => bambuddy(this._hass, "restore_spool", { id: spool.id })))),
    );
  }

  _add(like) {
    if (!this._spools) return;
    this._refused = undefined;
    const values = like
      ? { ...like, left: like.label_weight, quantity: 1 }
      : { material: "PLA", label_weight: 1000, left: 1000, quantity: 1 };
    const { el, inputs } = this._form(values, [{ key: "quantity", label: "Number of spools", number: true, wide: true }]);
    // Opens the page of this brand and colour, to look up the hex code
    const link = create("a", "lookup", "Look up the colour on 3dfilamentprofiles.com");
    link.target = "_blank";
    link.rel = "noopener noreferrer";
    const update = () => {
      const brand = inputs.brand.value.trim().toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "");
      const colour = inputs.color_name.value.trim();
      link.hidden = !brand || !colour;
      link.href = `https://3dfilamentprofiles.com/filaments?${new URLSearchParams({ brand_key: brand, q: colour })}`;
    };
    for (const input of [inputs.brand, inputs.color_name]) input.addEventListener("input", update);
    update();
    const save = async () => {
      const spool = this._read(inputs);
      const quantity = Number(inputs.quantity.value);
      if (!Number.isInteger(quantity) || quantity < 1 || quantity > 20) throw new Error('Fill in 1 to 20 at "Number of spools"');
      // The slicer profile and the weight of the empty spool, as with the other spools of this material
      const same = (other) => other.material.toLowerCase() === spool.material.toLowerCase();
      const example = [like, ...this._spools.filter((other) => other.brand === spool.brand), ...this._spools].find((other) => other && same(other));
      for (const key of ["slicer_filament", "slicer_filament_name", "core_weight", "nozzle_temp_min", "nozzle_temp_max"]) {
        if (example?.[key] != null) spool[key] = example[key];
      }
      if (like?.subtype && same(like)) spool.subtype = like.subtype;
      await bambuddy(this._hass, "create_spools", { spool, quantity });
    };
    this._open(
      this._header("Add spool"), el, link,
      create("div", "actions", createButton("Add", "primary", () => this._run(save))),
    );
  }

  getCardSize() {
    return 16;
  }
}

/** A button with a dialog to choose slots. A small program next to Bambuddy makes, slices and queues the print. */
class BambuddySwatchesCard extends BambuddyCard {
  _build() {
    const icon = create("ha-icon");
    icon.icon = "mdi:palette-swatch";
    const button = createButton("", "full", () => this._choose());
    button.append(icon, "Make swatches");
    this._card.append(button);
    this._dialog.addEventListener("cancel", (event) => this._busy && event.preventDefault());
  }

  async _choose() {
    this._open(this._header("Make swatches"), create("p", "", "Loading…"));
    let loaded;
    try {
      loaded = inPrinter(...(await Promise.all(["list_loaded_spools", "printer_status"].map((name) => bambuddy(this._hass, name)))));
    } catch (error) {
      this._open(this._header("Make swatches"), create("div", "error", error.message ?? String(error)));
      return;
    }
    if (!this._dialog.open) return;
    const order = this._config.units ?? [];
    const place = (unit) => (order.includes(unit) ? order.indexOf(unit) : order.length + unit);
    const units = [...new Set(loaded.map((slot) => slot.ams_id))].sort((a, b) => place(a) - place(b));
    const materials = this._config.materials ?? ["PLA", "PETG"];
    const chosen = new Set();
    const buttons = new Map();

    const make = createButton("", "primary", () => this._make([...buttons.keys()].filter((number) => chosen.has(number)), make));
    const all = createButton("", "first", () => {
      const every = chosen.size === buttons.size;
      for (const number of buttons.keys()) every ? chosen.delete(number) : chosen.add(number);
      show();
    });
    const show = () => {
      for (const [number, button] of buttons) {
        button.classList.toggle("on", chosen.has(number));
        button.ariaPressed = String(chosen.has(number));
      }
      all.textContent = chosen.size === buttons.size ? "None" : "All";
      make.textContent = chosen.size ? `Create ${chosen.size}` : "Create";
      make.disabled = !chosen.size;
    };
    const slot = ({ ams_id: ams, tray_id: tray, spool }) => {
      const number = trayNumber(ams, tray);
      const possible = materials.includes(spool.material);
      const button = createButton(createSpoolSwatch("swatches", spool), "", () => {
        chosen.has(number) ? chosen.delete(number) : chosen.add(number);
        show();
      });
      button.append(create("span", "text",
        create("div", "name", title(spool)),
        create("div", "sub", `${tray + 1} · ${possible ? [spool.brand, spool.material].filter(Boolean).join(" ") : `no profile for ${spool.material}`}`)));
      button.disabled = !possible;
      if (possible) buttons.set(number, button);
      return button;
    };
    const rows = units.flatMap((unit) => [
      create("div", "unit", unitName(unit)),
      create("div", "slotlist", ...loaded.filter((other) => other.ams_id === unit).sort((a, b) => a.tray_id - b.tray_id).map(slot)),
    ]);
    show();
    this._open(
      this._header("Make swatches"),
      ...(rows.length ? rows : [create("p", "", "No slot has an assigned spool.")]),
      create("div", "actions", ...(buttons.size ? [all] : []), make),
    );
  }

  async _make(slots, button) {
    const controls = [...this._dialog.querySelectorAll("button:not(:disabled)")];
    const text = button.textContent;
    for (const control of controls) control.disabled = true;
    button.textContent = "Slicing…";
    let made;
    await this._run(async () => {
      made = await bambuddy(this._hass, "make_swatches", { slots });
    });
    for (const control of controls) control.disabled = false;
    button.textContent = text;
    if (!made) return;
    const path = this._config.queue_path;
    this._open(
      this._header("In the queue"),
      create("p", "", `The print with ${made.swatches} ${made.swatches === 1 ? "swatch" : "swatches"} waits in the queue for Start.`),
      ...(path ? [create("div", "actions", createButton("Open queue", "primary", () => {
        this._dialog.close();
        history.pushState(null, "", path);
        window.dispatchEvent(new CustomEvent("location-changed", { detail: { replace: false } }));
      }))] : []),
    );
  }

  // Nothing to load for a button
  async _refresh() {}

  getCardSize() {
    return 1;
  }
}

// One of each look, partly used, some with an extra spool
const SAMPLES = [
  ["Silk", "E4BD68", "silk"], ["Silk", "FFFFFF", "silk", null, null, true], ["Matte", "B88A68", "matte"], ["Matte", "212721", "matte", null, null, true], ["Dual", "FFB6FF", "dual-color", "FFB6FF,FFFFFF"],
  ["CF", "3A3A3A", null, null, "PLA-CF"], ["GF", "4C8DBF", null, null, "PA-GF", true], ["Wood", "B98B5A", "wood"], ["Glow", "6BC46D", "glow", null, null, true], ["Clear", "FFFFFF", "translucent"],
];

/** Shows what the settings of the look do, on their own page. */
class BambuddyLookCard extends BambuddyCard {
  _build() {
    this._card.append(create("div", "samples", ...SAMPLES.map(([name, rgba, effect_type, extra_colors, material, extra = false]) =>
      create("div", "", createSpoolSwatch("samples", { rgba, effect_type, extra_colors, material, extra, label_weight: 100, weight_used: 40 }), name))));
  }

  _every() {
    return Infinity;
  }

  _changed() {
    this._card.replaceChildren();
    this._build();
  }

  getCardSize() {
    return 1;
  }
}

/**
 * The printer card of the BamBuddy integration shows one colour per slot and PrintTool, and counts the first colour twice in its list of spools.
 * This draws the colours of the spool over it: in the slots, the PrintTools and the inventory tab. The spool that is assigned to a slot
 * is always right, also when the printer reports another colour. When an update of that card changes its
 * elements, the card shows its own colours again.
 */
const PRINTER_CARD = "bambuddy-printer-card";
const printerCards = new Set();
let known = { time: 0, spools: new Map(), slots: new Map() };
let asking;

async function askSpools(hass) {
  if (asking || Date.now() - known.time < number("refresh_other", 30) * 1000) return;
  asking = true;
  known.time = Date.now();
  try {
    const [spools, loaded] = await Promise.all(["list_spools", "list_loaded_spools"].map((name) => bambuddy(hass, name)));
    known = { time: Date.now(), spools: new Map(spools.map((spool) => [spool.id, spool])), slots: new Map(loaded.map((slot) => [slotLabel(slot.ams_id, slot.tray_id), slot.spool_id])) };
    printerCards.forEach(paintPrinterCard);
  } catch {
    // The card itself shows that Bambuddy is not reachable
  } finally {
    asking = false;
  }
}

/** The end of the label of a slot in that card, for example "Slot 2 · AMS 3H" or "Slot 1 · AMS HT A". */
const slotLabel = (ams, tray) => `Slot ${tray + 1} · ${ams === 32 ? "AMS 3H" : ams >= 128 ? `AMS ${unitName(ams)}` : unitName(ams)}`;

function clearPaint(el) {
  if (!el.dataset.paint) return;
  delete el.dataset.paint;
  for (const property of ["background-image", "background-size", "background-origin", "height"]) el.style.removeProperty(property);
}

function paintPrinterCard(card) {
  const root = card.shadowRoot;
  if (!root || !known.spools.size) return;
  const paint = (el, id, place) => (known.spools.has(id) ? paintSpool(el, known.spools.get(id), place) : clearPaint(el));
  for (const slot of root.querySelectorAll(".slot-main")) {
    const fill = slot.querySelector(".swatch:not(.empty) .fill");
    // The names of the units have hard spaces
    const label = (slot.getAttribute("aria-label") ?? "").replace(/\s/g, " ").split(" – ").pop();
    if (!fill) continue;
    paint(fill, known.slots.get(label), "slots");
    // That card leaves the used part empty; here it is the darker part of the same picture
    if (fill.dataset.paint) fill.style.height = "100%";
  }
  for (const tool of root.querySelectorAll(".tool-dot:not(.empty, .none)")) {
    // PrintTool 1 to 9 print from slot 1 to 9 of the AMS 3H
    paint(tool, known.slots.get(slotLabel(32, Number(tool.closest("[data-tool]")?.dataset.tool) - 1)), "printtools");
  }
  for (const spool of root.querySelectorAll("dialog .spool-dot")) {
    const id = Number(spool.closest("[data-spool]")?.dataset.spool ?? spool.closest(".inv-card")?.textContent.match(/No\.\s(\d+)/)?.[1]);
    paint(spool, id, "inventory");
  }
}

customElements.whenDefined(PRINTER_CARD).then(() => {
  const { prototype } = customElements.get(PRINTER_CARD);
  if (prototype.paintsSpools) return;
  prototype.paintsSpools = true;
  const { updated } = prototype;
  prototype.updated = function (...args) {
    updated?.apply(this, args);
    printerCards.add(this);
    if (this.hass) states = this.hass.states;
    if (this.hass && !document.hidden) askSpools(this.hass);
    paintPrinterCard(this);
  };
  setInterval(() => {
    for (const card of printerCards) if (!card.isConnected) printerCards.delete(card);
    const [card] = printerCards;
    if (card?.hass && !document.hidden) askSpools(card.hass);
  }, 10000);
});

for (const [type, card, name, description] of [
  ["bambuddy-queue-card", BambuddyQueueCard, "Bambuddy queue", "The waiting prints with Start and Cancel"],
  ["bambuddy-queue-manager-card", BambuddyQueueManagerCard, "Bambuddy queue manager", "The printer state and all waiting prints, with order and slots"],
  ["bambuddy-spools-card", BambuddySpoolsCard, "Bambuddy spools", "The spools: search, add, change and archive"],
  ["bambuddy-look-card", BambuddyLookCard, "Bambuddy look", "Samples of the looks of a spool, for the page with their settings"],
  ["bambuddy-swatches-card", BambuddySwatchesCard, "Bambuddy swatches", "Button that makes a print with a colour swatch per chosen slot"],
]) {
  if (customElements.get(type)) continue;
  customElements.define(type, card);
  window.customCards = window.customCards ?? [];
  window.customCards.push({ type, name, description });
}
