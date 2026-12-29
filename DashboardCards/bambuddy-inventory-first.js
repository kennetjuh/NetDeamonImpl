// Opens the filament dialog of the BamBuddy printer card on the tab
// "From the inventory" instead of "Set filament".
// It only presses the card's own tab button, once, right after the dialog
// opens. A setting on dashboard Card settings turns it off. If a card update changes the dialog, this does nothing.
(() => {
  if (window.bambuddyInventoryFirst) return;
  window.bambuddyInventoryFirst = true;

  const CARD = "bambuddy-printer-card";
  const TAB = "dialog[open] #inv-tab-inventory";

  document.addEventListener(
    "click",
    (event) => {
      const card = event.composedPath().find((el) => el.localName === CARD);
      const root = card?.shadowRoot;
      // Dialog already open: the user is working in it, so leave the tab alone.
      if (!root || root.querySelector("dialog[open]")) return;
      if (card.hass?.states["input_boolean.card_inventory_first"]?.state === "off") return;
      let frames = 30;
      const pick = () => {
        const tab = root.querySelector(TAB);
        if (tab) {
          if (tab.getAttribute("aria-selected") !== "true") tab.click();
        } else if (--frames > 0 && !root.querySelector("dialog[open]")) {
          requestAnimationFrame(pick);
        }
      };
      requestAnimationFrame(pick);
    },
    true,
  );
})();
