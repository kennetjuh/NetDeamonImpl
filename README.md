# NetDeamon
My home automation, written in C# with [NetDaemon](https://netdaemon.xyz) on top of Home Assistant. One app per room, plus apps for the house state, alarm, heating, doorbell and notifications. It is built for my own house, so use it as inspiration rather than as a ready-made package.

[![codecov](https://codecov.io/gh/kennetjuh/NetDeamon/branch/main/graph/badge.svg?token=5JHYO0XXEP)](https://codecov.io/gh/kennetjuh/NetDeamon)

## Highlights
- **Code-first settings**: a typed field in `Settings.cs` becomes a Home Assistant helper plus a card on the settings dashboard. Changes apply live, without a deploy.
- **One-command sync**: `dotnet run --project Generate` runs `nd-codegen`, generates the button classes, and syncs helpers, labels and the dashboard.
- **Typed buttons**: `ButtonAreas.Woonkamer.Bank` is generated from the area and device registries. A removed or renamed button is a compile error.
- **House state as a picture**: SkiaSharp renders mode, temperatures, heating schedule and device health into one self-replacing phone notification.
- **Persistent alarm state machine**: the state lives in an `input_select`, so it survives restarts. Delays, beeps and brightness are settings.
- **Camera as doorbell**: rings through the camera speaker over SSH and sends a Frigate snapshot with an answer button.
- **Faster motion sensors**: resets the Zigbee IAS zone status after 2 seconds, so the next motion is seen without the sensor's own timeout.
- **Self-aligning curtains**: tracks the movement of four covers. After a stop, all move to the same position.
- **Two-way tado sync**: the schedule dropdown and the tado app follow each other. Weekly plans are only fetched around switch points and changes, to save API calls.
- **Virtual-time tests**: apps run against a simulated Home Assistant context and `TestScheduler`, so timers are tested without waiting.

## AI disclaimer
AI helped write this code, to make as many cool things possible as I can. The ideas and choices are mine.
