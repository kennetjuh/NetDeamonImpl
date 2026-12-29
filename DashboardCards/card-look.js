/**
 * Not a card: the look that all own cards share, from the settings on the page General and Filament of dashboard Card settings.
 * Installed as /config/www/dashboard-cards/card-look.js, see README.md in this folder.
 *
 * It sets CSS variables on the page, and the cards use them in their styles. Without this script, or without the settings,
 * the cards look the same as with the default values.
 */
(() => {
  if (window.cardLook) return;
  window.cardLook = true;

  const COLOURS = { Yellow: [255, 193, 7], Orange: [255, 112, 0], Green: [76, 175, 80], Blue: [3, 169, 244], Purple: [171, 71, 188] };
  const SCALES = { Compact: 0.85, Large: 1.15 };
  let shown;

  const apply = () => {
    const states = document.querySelector("home-assistant")?.hass?.states;
    if (!states || document.hidden) return;
    const value = (id) => (["unavailable", "unknown"].includes(states[id]?.state) ? undefined : states[id]?.state);
    const colour = value("input_select.card_on_colour");
    const rgb = COLOURS[colour] ?? COLOURS.Yellow;
    const look = {
      "--card-on-fill": `rgba(${rgb.join(", ")}, ${Number(value("input_number.card_on_strength") ?? 22) / 100})`,
      // Yellow is the colour of the theme
      "--card-on-color": colour in COLOURS && colour !== "Yellow" ? `rgb(${rgb.join(", ")})` : undefined,
      "--card-scale": SCALES[value("input_select.card_height")],
      "--card-swatch-size": value("input_number.card_swatch_size") && `${Number(value("input_number.card_swatch_size"))}px`,
      "--card-swatch-rounding": value("input_number.card_swatch_rounding") && `${Number(value("input_number.card_swatch_rounding"))}%`,
    };
    const text = JSON.stringify(look);
    if (text === shown) return;
    shown = text;
    const { style } = document.documentElement;
    for (const [name, now] of Object.entries(look)) now === undefined ? style.removeProperty(name) : style.setProperty(name, now);
  };
  setInterval(apply, 1000);
  apply();
})();
