# Dashboard cards
Own cards for Home Assistant, without a build step. Each file is copied to `/config/www/dashboard-cards/` and is a dashboard resource (type module) at `/local/dashboard-cards/<file>?v=<number>`. Raise the number after every change: browsers and the phone app keep the old file for a month.

| Card | Use |
|---|---|
| `rooms-card` | Per room a switch for the whole room, a small button per light, curtain buttons, and a sleep timer. |
| `buttons-card` | Low buttons with the icon next to the name, in one card. |
| `entity-select-card` | One row with an entity on the left and a dropdown on the right, for example the thermostat and its schedule. |
| `house-status-card` | Open tasks, updates and offline Zigbee devices in one card. What is fine takes only one line. |
| `radio-card` | The radio in one row: on/off, station and volume. |
| `values-card` | Compact table of values, several per row, each with an optional button or switch. |
| `vacuum-card` | A robot vacuum in one row: state, battery, start/pause, stop, dock and locate. |
| `selects-card` | One row with a name and one or more dropdowns. |
| `sensors-card` | Groups of binary sensors, one row per group. A sensor lights up and shows its state while it is on. |
| `tools-card` | Print hours and number of swaps per tool of a 3D printer, with a bar that shows how the hours are divided. |
| `minecraft-card` | A Minecraft server in one card: start, restart and stop, players, CPU, memory and the last view of each player. Wide pictures have arrows to older and newer ones. |
| `settings-card` | A group of settings in one card: on/off buttons, numbers, times, dropdowns and action buttons, several per row. |

These need `rest_command.bambuddy_*` in the configuration of Home Assistant. They are in `bambuddy-cards.js`:

| Card | Use |
|---|---|
| `bambuddy-queue-card` | The first waiting prints of Bambuddy with Start and Cancel (`max`, default 3), and a line with the rest that opens `more_path`. A tap on a print shows its picture, with `bambuddy_url` also a button for the 3D viewer of Bambuddy. Hidden while the queue is empty. |
| `bambuddy-queue-manager-card` | The whole queue: the current print or the button Plate cleared, all waiting prints with their picture, order and the AMS slot per colour, Start all, and the last five prints with their picture and timelapse. `units` sets which AMS units you can choose from, in that order (0 = AMS A, 32 = AMS 3H). A tap on the picture shows it large, with `bambuddy_url` also a button for the 3D viewer of Bambuddy: in a dialog without the menu of Bambuddy when Home Assistant and Bambuddy use the same domain (Bambuddy needs `TRUSTED_FRAME_ORIGINS` with the address of Home Assistant), otherwise, and in the app of Home Assistant, in a new tab. |
| `bambuddy-spools-card` | The filament spools per brand and material: search, add, change, archive and restore. Add spool has a link to the brand and colour on 3dfilamentprofiles.com. |
| `bambuddy-swatches-card` | A button that makes a print with a colour swatch (material, brand, colour name) per chosen slot, and puts it in the queue. `units` sets the order of the AMS units, `materials` what it has a profile for (default PLA and PETG), `queue_path` the page to open afterwards. Needs `rest_command.bambuddy_make_swatches`, a separate program next to Bambuddy that is not in this repository. |

Not a card, but installed the same way:

| Script | Use |
|---|---|
| `bambuddy-inventory-first` | Opens the filament dialog of the BamBuddy printer card on the tab From the inventory. |
| `bambuddy-drying-presets` | Adds a button per material to the Dry dialog of the BamBuddy printer card, which fills in the temperature and duration. The dialog opens with the values for the loaded filament. Also adds rotating the spools, a start time, and the planned runs with a button to cancel (needs `rest_command.bambuddy_*`). |
