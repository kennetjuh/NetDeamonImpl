# Dashboard cards
Own cards for Home Assistant, without a build step. Each file is copied to `/config/www/dashboard-cards/` and is a dashboard resource (type module) at `/local/dashboard-cards/<file>?v=<number>`. Raise the number after every change: browsers and the phone app keep the old file for a month.

Most choices of the cards (colour and height, what to show, limits, how filament looks) are helpers `input_*.card_*` in Home Assistant, made from `Settings.cs`. A card reads them itself and follows a change at once; without the helper it uses the default. They are together on the dashboard Card settings, made with `settings-card`.

| Card | Use |
|---|---|
| `rooms-card` | Per room a switch for the whole room, a small button per light, curtain buttons, and a sleep timer with four durations. |
| `buttons-card` | Low buttons with the icon next to the name, in one card. |
| `entity-select-card` | One row with an entity on the left and a dropdown on the right, for example the thermostat and its schedule. |
| `house-status-card` | Open tasks, updates and offline Zigbee devices in one card. What is fine takes only one line, or nothing. |
| `radio-card` | The radio in one row: on/off, station and volume. |
| `values-card` | Compact table of values, several per row, each with an optional button or switch. |
| `vacuum-card` | A robot vacuum in one row: state, battery, start/pause, stop, dock and locate. |
| `selects-card` | One row with a name and one or more dropdowns. |
| `sensors-card` | Groups of binary sensors, one row per group. A sensor lights up and shows its state while it is on. |
| `tools-card` | Print hours and number of swaps per tool of a 3D printer, with a bar that shows how the hours are divided. |
| `minecraft-card` | A Minecraft server in one card: start, restart and stop, players, CPU, memory and the last view of each player. Wide pictures have arrows to older and newer ones. |
| `settings-card` | A group of settings in one card: on/off buttons, numbers, times, dropdowns and action buttons, several per row. A row with only `columns` gives the rows below it a heading, like a table. |

These need `rest_command.bambuddy_*` in the configuration of Home Assistant. They are in `bambuddy-cards.js`. Their popups look like those of Home Assistant: a cross and the title, icons at the top right for what else is possible, and on a phone at the bottom of the screen:

| Card | Use |
|---|---|
| `bambuddy-queue-card` | The first waiting prints of Bambuddy with Start and Cancel (`max`, default from the setting), and a line with the rest that opens `more_path`. A tap on a print shows its picture, with `bambuddy_url` also an icon for the 3D viewer of Bambuddy. Hidden while the queue is empty. |
| `bambuddy-queue-manager-card` | The whole queue: the current print or the button Plate cleared, all waiting prints with their picture, order and the AMS slot per colour, Start all, and the last prints with their picture and timelapse. `units` sets which AMS units you can choose from, in that order (0 = AMS A, 32 = AMS 3H, 128 = AMS HT A, 129 = AMS HT B). Only connected units show; a slot of a disconnected one turns red until you choose another. A tap on the picture shows it large, with `bambuddy_url` also an icon for the 3D viewer of Bambuddy: in a dialog without the menu of Bambuddy when Home Assistant and Bambuddy use the same domain (Bambuddy needs `TRUSTED_FRAME_ORIGINS` with the address of Home Assistant), otherwise, and in the app of Home Assistant, in a new tab. |
| `bambuddy-spools-card` | The filament spools per brand and material: search, add, change, archive and restore. Add spool has a link to the brand and colour on 3dfilamentprofiles.com. A spool can have up to 8 colours and a type (dual colour, gradient, silk, translucent and so on). A name that starts with Silk or Matte adds that look to more colours; carbon and glass fibre (material with -CF or -GF) get lines. The used part of a spool is a little darker with a line where the filament starts, and a corner or bar shows that there is another equal spool. |
| `bambuddy-look-card` | One row of samples (silk, matte, dual, carbon fibre and so on) that follows the settings, to see a change at once. |
| `bambuddy-swatches-card` | A button that makes a print with a colour swatch (material, brand, colour name) per chosen slot, and puts it in the queue. `units` sets the order of the AMS units (only connected ones show), `materials` what it has a profile for (default PLA and PETG), `queue_path` the page to open afterwards. Needs `rest_command.bambuddy_make_swatches`, a separate program next to Bambuddy that is not in this repository. |

`bambuddy-cards.js` also draws the colours and the type of the spools in the printer card of the BamBuddy integration (slots, PrintTools and the list of spools), which itself shows one colour. After an update of that integration, check that this still works; if not, it shows its own colours.

Not a card, but installed the same way:

| Script | Use |
|---|---|
| `card-look` | Passes the settings for the colour of what is on, the height and the filament look on to all cards. |
| `bambuddy-inventory-first` | Opens the filament dialog of the BamBuddy printer card on the tab From the inventory. |
| `bambuddy-drying-presets` | Adds a button per material to the Dry dialog of the BamBuddy printer card, which fills in the temperature and duration. The dialog opens with the values for the loaded filament. Also adds rotating the spools, a start time, and the planned runs with a button to cancel (needs `rest_command.bambuddy_*`). |
