using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace NetDaemonImpl.apps.Areas;

[NetDaemonApp]
public class Woonkamer : AreaBase
{
    private readonly LightEntity bank;
    private readonly LightEntity bureau;
    private readonly LightEntity nis;
    private readonly LightEntity printer;
    private readonly SwitchEntity kast;
    private List<CoverEntity> GordijnEntities;
    private List<double> LastCoverPositions;
    private bool CoverMoving;
    private bool CoverDirectionUp;

    public Woonkamer(IHaContext haContext, IScheduler scheduler, ILogger<Woonkamer> logger,
        ISettingsProvider settingsProvider, IButtonEvents deconzButtonEvents, IDelayProvider delayProvider, ILightControl lightControl, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider, delayProvider, lightControl, deconzButtonEvents, houseStateEvents)
    {
        bank = _entities.Light.WoonkamerBank;
        bureau = _entities.Light.WoonkamerBureau;
        nis = _entities.Light.WoonkamerNis;
        kast = _entities.Switch.PlugWoonkamerKast;
        printer = _entities.Light.Printhoek;
        lightControl.AddMaxWhiteLight(bureau);
        lightControl.AddMaxWhiteLight(bank);
        GordijnEntities = [_entities.Cover.WoonkamerGordijn1, _entities.Cover.WoonkamerGordijn2, _entities.Cover.WoonkamerGordijn3, _entities.Cover.WoonkamerGordijn4];
        LastCoverPositions = GetCoverPositions();
        _disposables.Add(_scheduler.SchedulePeriodic(TimeSpan.FromSeconds(1), CheckCoverMovement));

        SubscribeToButtons(ButtonAreas.Woonkamer);
    }

    private void CheckCoverMovement()
    {
        var newPositions = GetCoverPositions();

        var movementDetected = false;
        for (int i = 0; i < LastCoverPositions.Count; i++)
        {
            if (LastCoverPositions[i] != newPositions[i])
            {
                movementDetected = true;
                CoverDirectionUp = newPositions.Average() > LastCoverPositions.Average();
                break;
            }
        }
        CoverMoving = movementDetected;

        //Console.WriteLine($"Moving: {CoverMoving} | Current:  {string.Join(',', LastCoverPositions)} | New: {string.Join(',', newPositions)} | movingup: {newPositions.Average() > LastCoverPositions.Average()}");

        LastCoverPositions = [.. newPositions];
    }

    private List<double> GetCoverPositions()
    {
        List<double> positions = [];
        foreach (var gordijn in GordijnEntities)
        {
            positions.Add(gordijn.Attributes?.CurrentPosition ?? 0);
        }
        return positions;
    }

    public override void ButtonPressed(ButtonEvent buttonEvent)
    {
        if (buttonEvent.Button == ButtonAreas.Woonkamer._3dPrinter)
        {
            ButtonByDaylight(buttonEvent, printer, Settings.BrightnessByDaylight.WoonkamerPrinthoekDark, Settings.BrightnessByDaylight.WoonkamerPrinthoekBright);
        }
        else if (buttonEvent.Button == ButtonAreas.Woonkamer.Gordijn)
        {
            StopAfterTask();
            if (CoverMoving)
            {
                Stop();
                return;
            }

            switch (buttonEvent.Event)
            {
                case ButtonEventType.up_open:
                    var open = _settingsProvider.Get(Settings.Curtains.PositionButtonUp);
                    if (GetCoverPositions().Average() == open)
                    {
                        Move(100);
                    }
                    else
                    {
                        Move(open);
                    }
                    break;
                case ButtonEventType.down_close:
                    Move(_settingsProvider.Get(Settings.Curtains.PositionButtonDown));
                    break;
                default:
                    // because the release event is not stable we ignore it for now.
                    break;

            }

            void Move(double position)
            {
                StopAfterTask();
                foreach (var gordijn in GordijnEntities)
                {
                    gordijn.SetCoverPosition((long)position);
                }
            }

            void Stop()
            {
                StopAfterTask();

                foreach (var gordijn in GordijnEntities)
                {
                    gordijn.StopCover();
                }
                StartAfterTask(TimeSpan.FromMilliseconds(2000), () =>
                {
                    var positions = GetCoverPositions();
                    Move(CoverDirectionUp ? positions.Max() : positions.Min());
                });
            }
        }
        else if (buttonEvent.Button == ButtonAreas.Woonkamer.Bank)
        {
            _entities.Light.Printhoek.TurnOff();
            switch (buttonEvent.Event)
            {
                case ButtonEventType.Single:
                    lightControl.SetLight(nis, _settingsProvider.Get(Settings.BrightnessFixed.BankButtonNis));
                    _entities.Switch.PlugWoonkamerKast.TurnOn();
                    if ((_scheduler.Now.UtcDateTime - buttonEvent.previousEvent) > TimeSpan.FromSeconds(2))
                    {
                        lightControl.SetLight(bank, 0);
                        lightControl.SetLight(bureau, 0);
                    }
                    else
                    {
                        lightControl.SetLight(bank, _settingsProvider.Get(Settings.BrightnessFixed.BankButtonBankAndBureau));
                        lightControl.SetLight(bureau, _settingsProvider.Get(Settings.BrightnessFixed.BankButtonBankAndBureau));
                    }
                    break;
                case ButtonEventType.Double:
                case ButtonEventType.LongPress:
                    lightControl.ButtonDefault(buttonEvent.Event, nis);
                    break;
                default:
                    break;
            }
        }
        else
        {
            _entities.Light.Printhoek.TurnOff();

            ButtonByDaylight(buttonEvent, bank, Settings.BrightnessByDaylight.WoonkamerBankAndBureauDark, Settings.BrightnessByDaylight.WoonkamerBankAndBureauBright);
            ButtonByDaylight(buttonEvent, bureau, Settings.BrightnessByDaylight.WoonkamerBankAndBureauDark, Settings.BrightnessByDaylight.WoonkamerBankAndBureauBright);
        }
    }
}
