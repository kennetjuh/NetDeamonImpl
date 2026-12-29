using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonImpl.apps.Areas;
using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using Xunit;
using static NetDaemonInterface.Settings;

namespace NetDaemonTest.Areas;

/// <summary>
/// Every setting gets its own value after the app has started. So these tests fail when a light uses the setting of
/// another light, or when a change in Home Assistant has no effect until a restart.
/// </summary>
public class BrightnessSettingsTest : TestBase
{
    private readonly Subject<ButtonEvent> buttons = new();
    private readonly Subject<HouseStateEvent> houseStates = new();
    private readonly Subject<DayNightEvent> dayNight = new();
    private readonly Dictionary<NumberSetting, double> values = BrightnessDefaults.All
        .Select((s, i) => (s, i)).ToDictionary(x => x.s, x => x.i + 100.0);

    private void Start<T>()
    {
        ResetAllMocks();
        DeconzButtonEventsMock.Setup(x => x.Event).Returns(buttons);
        HouseStateEventsMock.Setup(x => x.Event).Returns(houseStates);
        DayNightEventsMock.Setup(x => x.DayNightEvent).Returns(dayNight);
        DelayProviderMock.Setup(x => x.ManualOffTimeout).Returns(TimeSpan.FromMinutes(5));
        HaMock.Setup(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget?>(), It.IsAny<object?>()));
        LightControlMock.Setup(x => x.AddMaxWhiteLight(It.IsAny<LightEntity>()));
        LightControlMock.Setup(x => x.AddMaxCustomColorLight(It.IsAny<LightEntity>(), It.IsAny<List<int>>()));
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>())).Returns(true);
        LightControlMock.Setup(x => x.ButtonDefaultLuxBased(It.IsAny<ButtonEventType>(), It.IsAny<LightEntity>(), It.IsAny<double>(), It.IsAny<double>())).Returns(true);
        LightControlMock.Setup(x => x.LuxBasedBrightness).Returns(LuxBasedBrightnessMock.Object);
        LuxBasedBrightnessMock.Setup(x => x.GetBrightness(It.IsAny<double>(), It.IsAny<double>())).Returns(1);
        Context.GetApp<T>();
        foreach (var (setting, value) in values)
        {
            SetBrightness(setting, value);
        }
    }

    private void Press(ButtonDevice button, DateTime previous = default) => buttons.OnNext(new ButtonEvent(button, ButtonEventType.Single, previous));

    private void VerifyDaylight(LightEntity light, NumberSetting dark, NumberSetting bright) => LightControlMock.Verify(
        x => x.ButtonDefaultLuxBased(ButtonEventType.Single, It.Is<LightEntity>(l => l.EntityId == light.EntityId), values[dark], values[bright]), Times.Once);

    private void VerifyFixed(LightEntity light, NumberSetting setting) => LightControlMock.Verify(
        x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == light.EntityId), values[setting]), Times.Once);

    [Fact]
    public void RoomsWithOneLight_UseTheirOwnRange()
    {
        Check<Inkom>(ButtonAreas.Inkom.Buttons[0], Entities.Light.Inkom, BrightnessByDaylight.InkomDark, BrightnessByDaylight.InkomBright);
        Check<Washal>(ButtonAreas.Washal.Buttons[0], Entities.Light.Washal, BrightnessByDaylight.WashalDark, BrightnessByDaylight.WashalBright);
        Check<Eetkamer>(ButtonAreas.Eetkamer.Buttons[0], Entities.Light.Eetkamer, BrightnessByDaylight.EetkamerDark, BrightnessByDaylight.EetkamerBright);
        Check<SlaapkamerKen>(ButtonAreas.SlaapkamerKen.Buttons[0], Entities.Light.SlaapkamerKen, BrightnessByDaylight.SlaapkamerKenDark, BrightnessByDaylight.SlaapkamerKenBright);
        Check<SlaapkamerDamon>(ButtonAreas.SlaapkamerDamon.Buttons[0], Entities.Light.SlaapkamerDamon, BrightnessByDaylight.SlaapkamerDamonDark, BrightnessByDaylight.SlaapkamerDamonBright);
        Check<SlaapkamerCaitlyn>(ButtonAreas.SlaapkamerCaitlyn.Buttons[0], Entities.Light.SlaapkamerCaitlyn, BrightnessByDaylight.SlaapkamerCaitlynDark, BrightnessByDaylight.SlaapkamerCaitlynBright);
        Check<Rommelkamer>(ButtonAreas.Rommelkamer.Buttons[0], Entities.Light.Rommelkamer, BrightnessByDaylight.RommelkamerDark, BrightnessByDaylight.RommelkamerBright);
    }

    private void Check<T>(ButtonDevice button, LightEntity light, NumberSetting dark, NumberSetting bright)
    {
        Start<T>();
        Press(button);
        VerifyDaylight(light, dark, bright);
    }

    [Fact]
    public void HalBoven_BothLightsUseTheSameRange()
    {
        Start<HalBoven>();

        Press(ButtonAreas.HalBoven.HalBoven1);

        VerifyDaylight(Entities.Light.HalBoven, BrightnessByDaylight.HalBovenDark, BrightnessByDaylight.HalBovenBright);
        VerifyDaylight(Entities.Light.HalBovenZij, BrightnessByDaylight.HalBovenDark, BrightnessByDaylight.HalBovenBright);
    }

    [Fact]
    public void Badkamer_LightByDaylight_NisFixed()
    {
        Start<Badkamer>();

        Press(ButtonAreas.Badkamer.Badkamer);

        VerifyDaylight(Entities.Light.LightBadkamer, BrightnessByDaylight.BadkamerDark, BrightnessByDaylight.BadkamerBright);
        VerifyFixed(Entities.Light.LightBadkamerNis, BrightnessFixed.RoomButtonBadkamerNis);
    }

    [Fact]
    public void Keuken_UsesItsRange()
    {
        Start<Keuken>();

        Press(ButtonAreas.Keuken.Keuken1);

        LuxBasedBrightnessMock.Verify(x => x.GetBrightness(values[BrightnessByDaylight.KeukenAndEilandDark], values[BrightnessByDaylight.KeukenAndEilandBright]), Times.Once);
    }

    [Fact]
    public void Garage_SfeerFixed()
    {
        Start<Garage>();

        Press(ButtonAreas.Garage.Garage);

        VerifyFixed(Entities.Light.SfeerGarage, BrightnessFixed.RoomButtonGarageSfeer);
    }

    [Fact]
    public void Woonkamer_PrinterAndBankButton()
    {
        Start<Woonkamer>();

        Press(ButtonAreas.Woonkamer._3dPrinter);
        Press(ButtonAreas.Woonkamer.Bank, Scheduler.Now.UtcDateTime.AddSeconds(-1));

        VerifyDaylight(Entities.Light.Printhoek, BrightnessByDaylight.WoonkamerPrinthoekDark, BrightnessByDaylight.WoonkamerPrinthoekBright);
        VerifyFixed(Entities.Light.WoonkamerNis, BrightnessFixed.BankButtonNis);
        VerifyFixed(Entities.Light.WoonkamerBank, BrightnessFixed.BankButtonBankAndBureau);
        VerifyFixed(Entities.Light.WoonkamerBureau, BrightnessFixed.BankButtonBankAndBureau);
    }

    [Fact]
    public void Woonkamer_OtherButton_BankAndBureauByDaylight()
    {
        Start<Woonkamer>();

        Press(ButtonAreas.Woonkamer.Buttons.First(b => b != ButtonAreas.Woonkamer._3dPrinter && b != ButtonAreas.Woonkamer.Bank && b != ButtonAreas.Woonkamer.Gordijn));

        VerifyDaylight(Entities.Light.WoonkamerBank, BrightnessByDaylight.WoonkamerBankAndBureauDark, BrightnessByDaylight.WoonkamerBankAndBureauBright);
        VerifyDaylight(Entities.Light.WoonkamerBureau, BrightnessByDaylight.WoonkamerBankAndBureauDark, BrightnessByDaylight.WoonkamerBankAndBureauBright);
    }

    [Fact]
    public void House_HomeFromInkom()
    {
        Start<HouseStateApp>();

        houseStates.OnNext(new HouseStateEvent(HouseStateEnum.Home, new ButtonEvent(ButtonAreas.House.Inkom, ButtonEventType.Single, DateTime.MinValue)));

        VerifyFixed(Entities.Light.Inkom, BrightnessFixed.HomeInkom);
        VerifyFixed(Entities.Light.LightKeukenEiland, BrightnessFixed.HomeEiland);
        VerifyFixed(Entities.Light.WoonkamerNis, BrightnessFixed.HomeWoonkamerNis);
    }

    [Fact]
    public void House_BankButtonAndNightAndSleeping()
    {
        Start<HouseStateApp>();

        Press(ButtonAreas.Woonkamer.Bank);
        dayNight.OnNext(new DayNightEvent(DayNightEnum.Night));
        houseStates.OnNext(new HouseStateEvent(HouseStateEnum.Sleeping, new ButtonEvent(ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue)));

        VerifyFixed(Entities.Light.LightKeukenEiland, BrightnessFixed.HomeEiland);
        VerifyFixed(Entities.Light.WandlampVoordeur, BrightnessFixed.NightVoordeur);
        VerifyFixed(Entities.Light.SlaapkamerKen, BrightnessFixed.SleepingSlaapkamerKen);
    }
}
