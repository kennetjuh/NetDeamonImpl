# NetDeamon
My home automation, written in C# with [NetDaemon](https://netdaemon.xyz) on top of Home Assistant. One app per room, plus apps for the house state, alarm, heating, radio, robot vacuum, 3D printer, doorbell and notifications, and my own dashboard cards. It is built for my own house, so use it as inspiration rather than as a ready-made package.

[![codecov](https://codecov.io/gh/kennetjuh/NetDeamon/branch/main/graph/badge.svg?token=5JHYO0XXEP)](https://codecov.io/gh/kennetjuh/NetDeamon)

## Highlights
- **Code-first settings**: a typed field in `Settings.cs` becomes a Home Assistant helper with a range and a default value. Changes in Home Assistant apply live, without a deploy.
- **Own dashboard cards**: small web components without a build step, made for a phone. Their look and content are settings too, with a reset per page. See [Dashboards](#dashboards).
- **One-command sync**: `dotnet run --project Generate` runs `nd-codegen`, generates the button classes, and syncs the helpers and labels of the settings.
- **Typed buttons**: `ButtonAreas.Woonkamer.Bank` is generated from the area and device registries. A removed or renamed button is a compile error.
- **House state as a picture**: SkiaSharp renders mode, temperatures, heating schedule, waste collection days and device health into one self-replacing phone notification.
- **Persistent alarm state machine**: the state lives in an `input_select`, so it survives restarts. Delays, beeps and brightness are settings.
- **Camera as doorbell**: rings through the camera speaker over SSH and sends a Frigate snapshot with an answer button.
- **Self-aligning curtains**: tracks the movement of four covers. After a stop, all move to the same position.
- **Robot vacuum without its own app**: NetDaemon plans one run per night after the house goes to sleep, mops every other night, and sends a report with the maintenance that is due.
- **Two-way tado sync**: the schedule dropdown and the tado app follow each other. Weekly plans are only fetched around switch points and changes, to save API calls.

## Dashboards
The cards are in [DashboardCards](DashboardCards), with the options at the top of each file. The pictures show the real cards with example values.

### In the house
| Home | Rooms | Robot vacuum |
|:---:|:---:|:---:|
| <img src="docs/cards/home.png" width="260" alt="Home page with buttons, thermostat, house status and radio"> | <img src="docs/cards/rooms.png" width="260" alt="Rooms with a switch per room and a button per light"> | <img src="docs/cards/vacuum.png" width="260" alt="Robot vacuum with controls, planning and maintenance"> |
| What you need every day on one page. What is fine takes one line; only tasks, updates and offline devices get their own block. | A switch for the whole room and a small button per light. Also curtains, sensors and a sleep timer. | Controls, the next run with a button to skip it, and the wear of each part: orange when low, red when it is due. |
| `buttons-card` `entity-select-card` `house-status-card` `radio-card` | `rooms-card` | `vacuum-card` `values-card` |

### Settings and sensors
| Settings | Card settings | Sensors and dropdowns |
|:---:|:---:|:---:|
| <img src="docs/cards/settings.png" width="260" alt="Settings in compact cards, with a table and test buttons"> | <img src="docs/cards/card-settings.png" width="260" alt="Settings for how the cards themselves look, with samples of filament"> | <img src="docs/cards/sensors.png" width="260" alt="Groups of sensors and a row with two dropdowns"> |
| More than 170 settings. The control follows from the entity: a button, number, time or dropdown. Equal rows become a table. | How the cards themselves look and what they show: colour, height, limits and filament. A change shows at once, also in the samples at the top. | One row per group. A sensor lights up and shows its state only while it is on. |
| `settings-card` | `settings-card` `bambuddy-look-card` | `sensors-card` `selects-card` |

### 3D printer
The `bambuddy` cards work with [Bambuddy](https://github.com/maziggy/bambuddy) and need `rest_command.bambuddy_*` in Home Assistant.

| Next prints and tools | Print queue | Filament |
|:---:|:---:|:---:|
| <img src="docs/cards/printer.png" width="260" alt="First waiting print and the hours per tool"> | <img src="docs/cards/queue.png" width="260" alt="Print queue with pictures and filament slots"> | <img src="docs/cards/spools.png" width="260" alt="Filament spools per brand and material"> |
| Start or cancel the next print, and see the hours and swaps per tool. | The current print, the queue with its order and the filament slot per colour, and the last prints with their timelapse. | All spools per brand and material, what is left, and which slot they are in. Dual colour, gradient, silk, clear and other types look like the real filament. The used part is darker, and a corner marks an extra spool. |
| `bambuddy-queue-card` `tools-card` | `bambuddy-queue-manager-card` | `bambuddy-spools-card` |

Also in the folder: `bambuddy-swatches-card` prints colour swatches of the loaded filament, two scripts add drying presets and a faster spool choice to the printer card of the BamBuddy integration, and `card-look` passes the look from the card settings on to all cards.

### Minecraft
<img src="docs/cards/minecraft.png" width="260" alt="Minecraft server with buttons, load and the last view of each player">

`minecraft-card`: start, restart and stop a server, see its load, and look at the last view of each player.

## The house picture
![House picture with example values](docs/house-picture.png)

Example values. The truck means the paper is collected today.

## AI disclaimer
AI helped write this code, to make as many cool things possible as I can. The ideas and choices are mine.
