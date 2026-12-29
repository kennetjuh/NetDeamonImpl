// Extends the drying of the BamBuddy printer card with what Bambuddy itself can do:
// a button per material, rotating the spools, a start time, and the planned runs per unit.
//
// Materials:
// A button fills in the temperature and the duration; both can still be changed.
// The dialog opens with the values for the loaded filament: the lowest temperature and the
// longest time of the spools that are dried, as in Bambuddy. The card itself only does that
// for spools with a chip.
// The values are the default drying presets of Bambuddy (drying_plan.py). A preset changed
// in the settings of Bambuddy must be changed here too.
//
// Rotate and start time: the integration cannot send these, so they go to Bambuddy with
// rest_command.bambuddy_* of Home Assistant (configuration.yaml). With Now and without rotate the
// card's own Start button does its normal work. If a card update changes the dialog, the
// additions are left out.
(() => {
  if (window.bambuddyDryingPresets) return;
  window.bambuddyDryingPresets = true;

  const CARD = "bambuddy-printer-card";
  // [temperature, hours] for the AMS 2 Pro (at most 65 degrees) and for the hotter units (AMS 3H and AMS HT)
  const PRESETS = {
    PLA: [[45, 12], [45, 12]],
    PETG: [[65, 12], [65, 12]],
    TPU: [[65, 12], [75, 18]],
    ABS: [[65, 12], [80, 8]],
    ASA: [[65, 12], [80, 8]],
    PA: [[65, 12], [85, 12]],
    PC: [[65, 12], [80, 8]],
    PVA: [[65, 12], [85, 18]],
  };
  const WAITING = {
    printer_offline: "waiting: printer offline",
    printer_busy: "waiting: printer busy",
    already_drying: "waiting: already drying",
    ams_not_found: "waiting: AMS not found",
  };
  const STYLE = `
    .presets { display: grid; grid-template-columns: repeat(4, 1fr); gap: 6px; margin: 4px 0 12px; }
    button {
      height: 36px; padding: 0; border: 0; border-radius: 8px; font: inherit; font-size: 13px; cursor: pointer;
      color: var(--primary-text-color); background: rgba(127, 127, 127, 0.18); -webkit-tap-highlight-color: transparent;
    }
    button:focus-visible { outline: 2px solid var(--primary-color); }
    button.on { color: var(--text-primary-color, #fff); background: var(--primary-color); }
    button:disabled { opacity: 0.45; cursor: default; }
    .line { display: flex; align-items: center; justify-content: space-between; gap: 8px; min-height: 40px; font-size: 14px; }
    .switch { flex: none; width: 64px; }
    .modes { display: grid; grid-template-columns: repeat(3, 1fr); gap: 6px; margin: 4px 0; }
    input {
      box-sizing: border-box; width: 84px; height: 36px; border: 1px solid var(--divider-color); border-radius: 8px;
      font: inherit; text-align: center; color: var(--primary-text-color); background: transparent;
    }
    input:focus { outline: 2px solid var(--primary-color); }
    .note { font-size: 12px; line-height: 16px; color: var(--secondary-text-color); }
    .error { color: var(--error-color); }
    .plan {
      display: flex; align-items: center; gap: 8px; padding: 6px 8px; border-radius: 10px; font-size: 13px; line-height: 17px;
      background: rgba(127, 127, 127, 0.14);
    }
    .plan + .plan { margin-top: 6px; }
    .plan span { flex: 1; }
    .plan button { flex: none; height: 32px; padding: 0 12px; }
    [hidden] { display: none !important; }
  `;

  const element = (tag, className, text) => {
    const el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = text;
    if (tag === "button") el.type = "button";
    return el;
  };

  // The number Bambuddy gives a unit: "AMS A" is 0, "AMS B" is 1, "AMS 3H" is 32, "AMS HT A" is 128.
  const unitId = (unit) => {
    const name = unit?.querySelector(".unit-name")?.textContent.trim() ?? "";
    if (name === "AMS 3H") return 32;
    const [, ht, letter] = name.match(/^AMS\s(HT\s)?([A-H])$/) ?? [];
    return letter ? letter.charCodeAt(0) - 65 + (ht ? 128 : 0) : undefined;
  };

  const bambuddy = async (hass, service, data = {}) => {
    const result = await hass.connection.sendMessagePromise({
      type: "call_service", domain: "rest_command", service: `bambuddy_${service}`, service_data: data, return_response: true,
    });
    const { status, content } = result.response ?? {};
    if (!(status >= 200 && status < 300)) {
      throw new Error(typeof content?.detail === "string" ? content.detail : `Bambuddy did not accept it (${status ?? "no answer"})`);
    }
    return content;
  };

  const when = (date) => {
    const day = new Date(date); day.setHours(0, 0, 0, 0);
    const today = new Date(); today.setHours(0, 0, 0, 0);
    const days = Math.round((day - today) / 86400000);
    const time = date.toLocaleTimeString("en-GB", { hour: "2-digit", minute: "2-digit" });
    const name = { 0: "today", 1: "tomorrow" }[days] ?? date.toLocaleDateString("en-GB", { weekday: "short", day: "numeric", month: "short" });
    return `${name} ${time}`;
  };

  const fields = (dialog) => ["#dry-temperature", "#dry-duration"].map((id) => dialog.querySelector(id));

  // The material of the button for a filament type: "PLA-CF" is PLA, "PA6" is PA.
  const materialOf = (type) => {
    const family = type.toUpperCase().match(/^(PLA|PETG|TPU|ABS|ASA|PA|PC|PVA)(?![A-Z])/)?.[1];
    return family ?? (/^PAHT/i.test(type) ? "PA" : undefined);
  };

  // The materials that are dried, or none when one of them is not known. The label of a slot
  // is like "PLA \u00b7 Soleyin PLA \u00b7 78 % \u2013 Slot 2 \u00b7 AMS A"; an AMS 3H dries only the slots named in the dialog.
  const loaded = (dialog, unit) => {
    return ((materials) => (materials.includes(undefined) ? [] : materials))(loadedTypes(dialog, unit).map(materialOf));
  };

  const loadedTypes = (dialog, unit) => {
    const zone = dialog.querySelector("#dlg-zone")?.textContent.match(/\d+/g);
    const types = [];
    for (const slot of unit?.querySelectorAll(".slot-main") ?? []) {
      const [type, ...rest] = (slot.getAttribute("aria-label") ?? "").split(/ [\u00b7\u2013] /);
      const number = rest.map((part) => part.match(/^Slot (\d+)$/)?.[1]).find(Boolean);
      if (!number || type === "Empty" || (zone && !zone.includes(number))) continue;
      types.push(type);
    }
    return types;
  };

  // Rotate and start time. Returns nothing when the dialog or the unit is not recognised.
  const addPlanning = (dialog, unitElement, root, card, material) => {
    const actions = dialog.querySelector(".dlg-actions");
    const amsId = unitId(unitElement);
    if (!actions?.querySelector(".btn.primary") || !actions.querySelector(".btn.safe") || amsId === undefined) return;
    if (!card.hass?.services?.rest_command?.bambuddy_schedule_drying) return;
    let rotate = false;
    let mode = "now";
    let busy = false;

    const rotateLine = element("div", "line");
    const rotateButton = element("button", "switch", "Off");
    rotateButton.setAttribute("aria-label", "Rotate spool during drying");
    const rotateNote = element("div", "note", "A slot of this AMS is loaded, so its spools can't turn. Unload the filament first.");
    // The spools of an AMS 3H cannot turn.
    rotateLine.hidden = amsId === 32;
    rotateButton.disabled = Boolean(unitElement.querySelector(".slot.active"));
    rotateNote.hidden = rotateLine.hidden || !rotateButton.disabled;
    rotateLine.append(element("span", "", "Rotate spool during drying"), rotateButton);

    const modes = element("div", "modes");
    const timeLine = element("div", "line");
    const timeLabel = element("span");
    const input = element("input");
    input.inputMode = "numeric";
    timeLine.append(timeLabel, input);
    const note = element("div", "note");
    note.setAttribute("role", "status");

    // The moment to start, or undefined when the box is not valid.
    const start = () => {
      const text = input.value.trim();
      if (mode === "later") {
        const hours = Number(text.replace(",", "."));
        return text && hours > 0 && hours <= 168 ? new Date(Date.now() + hours * 3600000) : undefined;
      }
      const [, h, m] = text.match(/^(\d{1,2})[:.]?(\d{2})$/) ?? [];
      if (h === undefined || h > 23 || m > 59) return undefined;
      const date = new Date();
      date.setHours(Number(h), Number(m), 0, 0);
      if (date <= new Date()) date.setDate(date.getDate() + 1);
      return date;
    };
    const show = (error) => {
      rotateButton.textContent = rotate ? "On" : "Off";
      rotateButton.classList.toggle("on", rotate);
      rotateButton.setAttribute("aria-pressed", String(rotate));
      for (const button of modes.children) {
        button.classList.toggle("on", button.dataset.mode === mode);
        button.setAttribute("aria-pressed", String(button.dataset.mode === mode));
      }
      timeLine.hidden = mode === "now";
      timeLabel.textContent = mode === "later" ? "Start after (hours)" : "Start at (24 h)";
      input.setAttribute("aria-label", timeLabel.textContent);
      const date = mode === "now" ? undefined : start();
      note.classList.toggle("error", Boolean(error));
      note.textContent = error ?? (mode === "now" ? "" : date ? `Starts ${when(date)}` : mode === "later" ? "Fill in 0.5 to 168 hours" : "Fill in a time, for example 22:00");
      note.hidden = !note.textContent;
    };
    for (const [key, name] of [["now", "Now"], ["later", "Later"], ["at", "At time"]]) {
      const button = element("button", "", name);
      button.dataset.mode = key;
      button.addEventListener("click", () => {
        mode = key;
        const helper = (id) => card.hass.states[id]?.state;
        const hours = Number(helper("input_number.card_drying_later")) || 2;
        const time = helper("input_datetime.card_drying_at")?.match(/^\d\d:\d\d/)?.[0] ?? "22:00";
        input.value = key === "later" ? String(hours) : key === "at" ? time : "";
        show();
      });
      modes.append(button);
    }
    rotateButton.addEventListener("click", () => { rotate = !rotate; show(); });
    input.addEventListener("input", () => show());
    show();

    root.append(rotateLine, rotateNote, element("div", "line", "Start time"), modes, timeLine, note);

    // With rotate or a start time Bambuddy must do it, so the card's own Start is stopped before it acts.
    actions.addEventListener("click", async (event) => {
      if (event.target.closest(".btn.safe") || (mode === "now" && !rotate) || !dialog.contains(root.host)) return;
      event.preventDefault();
      event.stopImmediatePropagation();
      if (busy) return;
      const date = mode === "now" ? undefined : start();
      if (mode !== "now" && !date) return show("Fill in a valid start time");
      const [temperature, duration] = fields(dialog).map((field) => Number(field?.value));
      const data = { ams_id: amsId, temperature, duration, filament: material() ?? "", rotate };
      busy = true;
      try {
        if (date) await bambuddy(card.hass, "schedule_drying", { ...data, start_after: date.toISOString() });
        else await bambuddy(card.hass, "start_drying", data);
        actions.querySelector(".btn.safe")?.click();
        refresh(card);
      } catch (error) {
        show(error.message ?? String(error));
      } finally {
        busy = false;
      }
    }, true);
  };

  const addPresets = (dialog, unitElement, card) => {
    const [temperature, duration] = fields(dialog);
    if (!temperature || !duration || dialog.querySelector(".drying-presets")) return;
    const unit = Number(temperature.max) > 65 ? 1 : 0;
    const host = document.createElement("div");
    host.className = "drying-presets";
    const root = host.attachShadow({ mode: "open" });
    const style = document.createElement("style");
    style.textContent = STYLE;
    const row = document.createElement("div");
    row.className = "presets";
    let chosen;
    const mark = () => {
      const now = fields(dialog).map((field) => Number(field?.value));
      for (const button of row.children) {
        const preset = PRESETS[button.textContent][unit];
        const same = button.textContent === chosen && preset.every((value, i) => value === now[i]);
        button.classList.toggle("on", same);
        button.setAttribute("aria-pressed", String(same));
      }
    };
    const fill = (material, values) => {
      chosen = material;
      fields(dialog).forEach((field, i) => {
        if (!field) return;
        field.value = String(values[i]);
        field.dispatchEvent(new Event("change", { bubbles: true }));
      });
    };
    for (const [material, values] of Object.entries(PRESETS)) {
      const button = document.createElement("button");
      button.type = "button";
      button.textContent = material;
      button.addEventListener("click", () => fill(material, values[unit]));
      row.append(button);
    }
    root.append(style, row);
    temperature.closest(".field").before(host);
    const planning = element("div", "drying-planning");
    const planningRoot = planning.attachShadow({ mode: "open" });
    planningRoot.append(style.cloneNode(true));
    duration.closest(".field").after(planning);
    addPlanning(dialog, unitElement, planningRoot, card, () => chosen ?? loadedTypes(dialog, unitElement)[0]);
    // Any change in the dialog can make the values differ from the chosen preset.
    const later = () => requestAnimationFrame(() => requestAnimationFrame(mark));
    host.parentElement.addEventListener("click", later);
    host.parentElement.addEventListener("change", later);
    const spools = dialog.querySelector(".dlg-suggested")
      ? []
      : loaded(dialog, unitElement).map((material) => [material, ...PRESETS[material][unit]]);
    if (spools.length) {
      const [material, lowest] = spools.reduce((a, b) => (b[1] < a[1] ? b : a));
      fill(material, [lowest, Math.max(...spools.map((spool) => spool[2]))]);
    }
    later();
  };

  // The planned runs: a line under the drying state of their unit, with a button to cancel.
  const plans = new WeakMap();
  const cards = new Set();

  const showPlans = (card) => {
    const rows = plans.get(card)?.rows ?? [];
    for (const unit of card.shadowRoot?.querySelectorAll(".unit") ?? []) {
      const id = unitId(unit);
      const mine = rows.filter((row) => row.ams_id === id && row.status !== "running");
      const text = JSON.stringify(mine);
      let host = unit.querySelector(":scope > .drying-plans");
      if (!mine.length) { host?.remove(); continue; }
      const drying = unit.querySelector(":scope > .drying");
      if (!drying || host?.dataset.rows === text) continue;
      host?.remove();
      host = element("div", "drying-plans");
      host.dataset.rows = text;
      const root = host.attachShadow({ mode: "open" });
      root.append(element("style", "", STYLE));
      for (const row of mine) {
        const line = element("div", "plan");
        const failed = row.status === "failed";
        const start = row.start_after ? when(new Date(row.start_after)) : "as soon as possible";
        const values = `${row.temp} \u00b0C \u00b7 ${row.duration_hours} h${row.rotate_tray ? " \u00b7 rotate" : ""}`;
        const reason = row.waiting_reason ? ` \u00b7 ${WAITING[row.waiting_reason] ?? `waiting: ${row.waiting_reason.replaceAll("_", " ")}`}` : "";
        const label = element("span", failed ? "error" : "", failed ? `Planned drying failed: ${row.error_message ?? "unknown"}` : `Dries ${start} \u00b7 ${values}${reason}`);
        const button = element("button", "", failed ? "Dismiss" : "Cancel");
        button.addEventListener("click", async () => {
          button.disabled = true;
          try {
            // It may have started since the last look; stopping a run is done with the card's own button.
            const now = (await bambuddy(card.hass, "list_scheduled_drying")).find((other) => other.id === row.id);
            if (now && now.status !== "running") await bambuddy(card.hass, "cancel_scheduled_drying", { id: row.id });
            await refresh(card);
          } catch (error) {
            label.textContent = error.message ?? String(error);
            label.className = "error";
            button.disabled = false;
          }
        });
        line.append(label, button);
        root.append(line);
      }
      drying.after(host);
    }
  };

  const refresh = async (card) => {
    const services = card.hass?.services?.rest_command;
    if (!services?.bambuddy_list_scheduled_drying) return;
    plans.set(card, { ...plans.get(card), time: Date.now() });
    try {
      const rows = await bambuddy(card.hass, "list_scheduled_drying");
      plans.set(card, { rows: Array.isArray(rows) ? rows : [], time: Date.now() });
    } catch {
      return; // Bambuddy is not reachable: the card itself shows that.
    }
    showPlans(card);
  };

  const look = (card) => {
    if (!document.hidden && Date.now() - (plans.get(card)?.time ?? 0) > 30000) refresh(card);
    else showPlans(card);
  };

  customElements.whenDefined(CARD).then(() => {
    const prototype = customElements.get(CARD).prototype;
    const updated = prototype.updated;
    prototype.updated = function (...args) {
      updated?.apply(this, args);
      cards.add(this);
      look(this);
    };
  });
  setInterval(() => {
    for (const card of cards) card.isConnected ? look(card) : cards.delete(card);
  }, 10000);

  document.addEventListener(
    "click",
    (event) => {
      const path = event.composedPath();
      const card = path.find((el) => el.localName === CARD);
      const unit = path.find((el) => el.classList?.contains("unit"));
      const root = card?.shadowRoot;
      if (!root || root.querySelector("dialog[open]")) return;
      let frames = 30;
      const wait = () => {
        const dialog = root.querySelector("dialog[open]");
        if (dialog) addPresets(dialog, unit, card);
        else if (--frames > 0) requestAnimationFrame(wait);
      };
      requestAnimationFrame(wait);
    },
    true,
  );
})();
