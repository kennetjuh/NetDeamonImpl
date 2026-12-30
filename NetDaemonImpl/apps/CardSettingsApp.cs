using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using System.Globalization;
using System.Linq;

namespace NetDaemonImpl.apps;

/// <summary>
/// The Reset buttons on the dashboard Card settings: every setting of that page goes back to its default.
/// The cards read the settings themselves, so nothing else in NetDaemon uses them.
/// </summary>
[NetDaemonApp]
public class CardSettingsApp : MyNetDaemonBaseApp
{
    public CardSettingsApp(IHaContext haContext, IScheduler scheduler, ILogger<CardSettingsApp> logger, ISettingsProvider settingsProvider)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        ResetWith(Settings.CardSpools.Reset, typeof(Settings.CardFilament), typeof(Settings.CardSpools));
        ResetWith(Settings.CardPrinter.Reset, typeof(Settings.CardPrinter));
        ResetWith(Settings.CardHouse.Reset, typeof(Settings.CardHouse), typeof(Settings.CardGeneral));
    }

    private void ResetWith(ButtonSetting button, params Type[] pages) => SubscribeToShared(_settingsProvider.Presses(button), _ =>
    {
        _logger.LogInformation("{Button}: back to the defaults", button.Name);
        foreach (var setting in pages.SelectMany(SettingCatalog.Of))
        {
            SetDefault(setting);
        }
    });

    private void SetDefault(Setting setting)
    {
        (string Service, object? Data)? call = setting switch
        {
            NumberSetting n => ("set_value", new { value = n.Default }),
            ToggleSetting t => (t.Default ? "turn_on" : "turn_off", null),
            TimeSetting t => ("set_datetime", new { time = t.Default.ToString("HH:mm:ss", CultureInfo.InvariantCulture) }),
            SelectSetting s => ("select_option", new { option = s.Default }),
            _ => null,
        };
        if (call is { } c)
        {
            _haContext.CallService(setting.Domain, c.Service, ServiceTarget.FromEntity(setting.EntityId), c.Data);
        }
    }
}
