using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Collections.Generic;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Apps;

public class CardSettingsAppTest : TestBase
{
    private readonly Subject<ButtonSetting> presses = new();

    private Dictionary<string, (string Service, string Data)> Press(ButtonSetting button)
    {
        ResetAllMocks();
        SettingsProviderMock.Setup(x => x.Presses(It.IsAny<ButtonSetting>())).Returns<ButtonSetting>(b => presses.Where(p => p == b).Select(_ => Unit.Default));
        HaMock.Setup(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget?>(), It.IsAny<object?>()));
        Context.GetApp<CardSettingsApp>();
        presses.OnNext(button);
        return HaMock.Invocations.Where(i => i.Method.Name == "CallService").ToDictionary(
            i => ((ServiceTarget)i.Arguments[2]!).EntityIds!.Single(), i => ((string)i.Arguments[1]!, i.Arguments[3]?.ToString() ?? ""));
    }

    [Fact]
    public void ResetPrinter_EveryKindOfSettingBackToItsDefault()
    {
        // Act
        var calls = Press(Settings.CardPrinter.Reset);

        // Assert
        Assert.Equal(("set_value", "{ value = 3 }"), calls[Settings.CardPrinter.WaitingPrints.EntityId]);
        Assert.Equal(("turn_on", ""), calls[Settings.CardPrinter.PrintTime.EntityId]);
        Assert.Equal(("set_datetime", "{ time = 22:00:00 }"), calls[Settings.CardPrinter.DryingAt.EntityId]);
        Assert.Equal(SettingCatalog.Of(typeof(Settings.CardPrinter)).Count - 1, calls.Count);
    }

    [Fact]
    public void ResetFilament_AlsoTheSpools_NotTheOtherPages()
    {
        // Act
        var calls = Press(Settings.CardSpools.Reset);

        // Assert
        Assert.Equal(("turn_off", ""), calls[Settings.CardFilament.UsedPartInPopup.EntityId]);
        Assert.Equal(("select_option", "{ option = Name }"), calls[Settings.CardSpools.Sort.EntityId]);
        Assert.DoesNotContain(Settings.CardPrinter.WaitingPrints.EntityId, calls.Keys);
        Assert.DoesNotContain(Settings.CardGeneral.Height.EntityId, calls.Keys);
    }

    [Fact]
    public void ResetHouse_AlsoTheGeneralLook_NotTheOtherPages()
    {
        // Act
        var calls = Press(Settings.CardHouse.Reset);

        // Assert
        Assert.Equal(("set_value", "{ value = 10 }"), calls[Settings.CardHouse.Bedtimer1.EntityId]);
        Assert.Equal(("select_option", "{ option = Normal }"), calls[Settings.CardGeneral.Height.EntityId]);
        Assert.Equal(SettingCatalog.Of(typeof(Settings.CardHouse)).Count - 1 + SettingCatalog.Of(typeof(Settings.CardGeneral)).Count, calls.Count);
    }
}
