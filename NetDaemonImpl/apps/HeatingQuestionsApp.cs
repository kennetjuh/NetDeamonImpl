using NetDaemon.HassModel.Entities;
using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Observable;
using System.Collections.Generic;
using System.Linq;

namespace NetDaemonImpl.apps;

/// <summary>
/// Asks on the phone what the heating must do when the house goes to Away with the Inkom button, and offers the way
/// back to a schedule at the first Home with that button. Holiday sets the heating to away without asking.
/// The answers only set the dropdown Heating mode: HeatingModeApp does the rest. Both questions share one tag,
/// so there is never more than one on the phone. Each question has its own toggle (Settings.Notifications).
/// </summary>
[NetDaemonApp]
public class HeatingQuestionsApp : MyNetDaemonBaseApp
{
    private static readonly SelectSetting Schedule = Settings.Heating.Mode;

    private static readonly IReadOnlyList<(NotifyActionEnum Action, string Text)> AwayChoices =
    [
        (NotifyActionEnum.HeatingAway, "Afwezig"),
        (NotifyActionEnum.Heating17, "17°"),
        (NotifyActionEnum.Heating18, "18°"),
    ];

    private static readonly IReadOnlyDictionary<NotifyActionEnum, string> Options = new Dictionary<NotifyActionEnum, string>
    {
        [NotifyActionEnum.HeatingAway] = HeatingModeApp.Away,
        [NotifyActionEnum.Heating17] = "17°",
        [NotifyActionEnum.Heating18] = "18°",
        [NotifyActionEnum.HeatingVakantie] = "Vakantie",
        [NotifyActionEnum.HeatingKidsWeek] = "Kids week",
        [NotifyActionEnum.HeatingKantoorWeek] = "Kantoor week",
    };

    private readonly INotify notify;
    private bool offerReturn;
    private bool awayQuestionOpen;

    public HeatingQuestionsApp(IHaContext haContext, IScheduler scheduler, ILogger<HeatingQuestionsApp> logger, ISettingsProvider settingsProvider,
        INotify notify, IHouseStateEvents houseStateEvents)
        : base(haContext, scheduler, logger, settingsProvider)
    {
        this.notify = notify;

        // After a restart while nobody is home the way back is still offered
        offerReturn = !IsSchedule(_settingsProvider.Get(Schedule))
            && Helper.GetHouseState(_entities) is HouseStateEnum.Away or HouseStateEnum.Holiday;

        SubscribeToShared(houseStateEvents.Event, HouseStateChanged);
        SubscribeToShared(notify.ActionPressed.Where(Options.ContainsKey), Chosen);
        // Back on a schedule in another way, for example the dropdown: nothing to offer any more
        SubscribeToSetting(Schedule, name => offerReturn &= !IsSchedule(name));
    }

    private static bool IsSchedule(string name) => HeatingModeApp.TadoTypes.ContainsKey(name);

    private void HouseStateChanged(HouseStateEvent x)
    {
        var inkom = x.button.Button == ButtonAreas.House.Inkom;
        switch (x.State)
        {
            case HouseStateEnum.Away when inkom && _settingsProvider.Get(Settings.Heating.AskWhenLeaving):
                awayQuestionOpen = true;
                notify.NotifyGsmKenChoices("Verwarming", "Niemand thuis. Wat doen we met de verwarming?", NotifyTagEnum.Heating, AwayChoices);
                break;
            case HouseStateEnum.Holiday:
                offerReturn = true;
                Select(HeatingModeApp.Away);
                break;
            case HouseStateEnum.Home when inkom && offerReturn:
                offerReturn = false;
                if (_settingsProvider.Get(Settings.Heating.AskWhenComingHome))
                {
                    AskReturn();
                }
                else if (awayQuestionOpen)
                {
                    ClearQuestion();
                }
                break;
            case HouseStateEnum.Home when awayQuestionOpen && !offerReturn:
                // Home again without an answer
                ClearQuestion();
                break;
        }
    }

    /// <summary>All schedules, the one from before first. Tado keeps its schedule type during away and a fixed temperature.</summary>
    private void AskReturn()
    {
        var last = HeatingModeApp.ScheduleName(_entities.Select.KeukenScheduleMode.State);
        var choices = Options.Where(x => IsSchedule(x.Value))
            .OrderByDescending(x => x.Value == last)
            .Select(x => (x.Key, x.Value == last ? $"Terug naar {x.Value}" : x.Value))
            .ToList();
        notify.NotifyGsmKenChoices("Verwarming", $"Welkom thuis. De verwarming staat op {HeatingModeApp.DisplayName(_settingsProvider.Get(Schedule))}.", NotifyTagEnum.Heating, choices);
    }

    private void Chosen(NotifyActionEnum action)
    {
        var option = Options[action];
        offerReturn = !IsSchedule(option);
        ClearQuestion();
        Select(option);
    }

    private void ClearQuestion()
    {
        awayQuestionOpen = false;
        notify.Clear(NotifyTagEnum.Heating);
    }

    private void Select(string option)
    {
        _logger.LogInformation("Heating: {Option}", option);
        _services.InputSelect.SelectOption(ServiceTarget.FromEntity(Schedule.EntityId), option);
    }
}
