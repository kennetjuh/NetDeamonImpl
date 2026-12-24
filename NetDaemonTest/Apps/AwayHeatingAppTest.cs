using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps;
using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Apps;

public class AwayHeatingAppTest : TestBase
{
    private static readonly string[] AwayTexts = ["Away mode", "17°", "18°"];
    private readonly Subject<HouseStateEvent> _houseStates = new();
    private readonly Subject<NotifyActionEnum> _pressed = new();
    private readonly Subject<string> _scheduleChanges = new();
    private readonly List<(string Message, NotifyTagEnum Tag, (NotifyActionEnum Action, string Text)[] Choices)> _questions = [];
    private string _schedule = "Kids week";

    private void Start(string schedule = "Kids week", string houseState = "Awake", string tadoType = "three_day")
    {
        ResetAllMocks();
        _schedule = schedule;
        HaMock.Object.TriggerStateChange("input_text.housestate", houseState);
        HaMock.Object.TriggerStateChange("select.keuken_schedule_mode", tadoType);
        HouseStateEventsMock.Setup(x => x.Event).Returns(_houseStates);
        NotifyMock.Setup(x => x.ActionPressed).Returns(_pressed);
        NotifyMock.Setup(x => x.Clear(NotifyTagEnum.Heating));
        NotifyMock.Setup(x => x.NotifyGsmKenChoices(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<NotifyTagEnum>(), It.IsAny<IReadOnlyList<(NotifyActionEnum, string)>>()))
            .Callback<string, string, NotifyTagEnum, IReadOnlyList<(NotifyActionEnum, string)>>((_, m, t, c) => _questions.Add((m, t, c.ToArray())));
        SettingsProviderMock.Setup(x => x.Get(Settings.Heating.TadoSchedule)).Returns(() => _schedule);
        SettingsProviderMock.Setup(x => x.Changes(Settings.Heating.TadoSchedule)).Returns(_scheduleChanges);
        HaMock.Setup(x => x.CallService("input_select", "select_option", It.IsAny<ServiceTarget>(), It.IsAny<InputSelectSelectOptionParameters>()))
            .Callback<string, string, ServiceTarget?, object?>((_, _, target, data) =>
            {
                Assert.Equal("input_select.tado_schedule", target!.EntityIds!.Single());
                ChooseInDropdown((string)((InputSelectSelectOptionParameters)data!).Option!);
            });
        Context.GetApp<AwayHeatingApp>();
    }

    private void ChooseInDropdown(string option)
    {
        _schedule = option;
        _scheduleChanges.OnNext(option);
    }

    private void Press(HouseStateEnum state, bool inkom = true) =>
        _houseStates.OnNext(new HouseStateEvent(state,
            new ButtonEvent(inkom ? ButtonAreas.House.Inkom : ButtonAreas.House.Voordeur, ButtonEventType.Single, DateTime.MinValue)));

    [Fact]
    public void AwayWithInkom_AsksOncePerPress_SameTag()
    {
        Start();

        Press(HouseStateEnum.Away);
        Press(HouseStateEnum.Away);

        Assert.Equal(2, _questions.Count);
        Assert.All(_questions, q => Assert.Equal(NotifyTagEnum.Heating, q.Tag));
        Assert.Equal(AwayTexts, _questions[0].Choices.Select(x => x.Text));
        Assert.Equal("Kids week", _schedule);
    }

    [Fact]
    public void AwayWithVoordeur_OrSleeping_NoQuestion()
    {
        Start();

        Press(HouseStateEnum.Away, inkom: false);
        Press(HouseStateEnum.Sleeping);

        Assert.Empty(_questions);
    }

    [Theory]
    [InlineData(NotifyActionEnum.HeatingAway, "Away")]
    [InlineData(NotifyActionEnum.Heating17, "17°")]
    [InlineData(NotifyActionEnum.Heating18, "18°")]
    [InlineData(NotifyActionEnum.HeatingVakantie, "Vakantie")]
    [InlineData(NotifyActionEnum.HeatingKidsWeek, "Kids week")]
    [InlineData(NotifyActionEnum.HeatingKantoorWeek, "Kantoor week")]
    public void Answer_SetsDropdown_AndRemovesQuestion(NotifyActionEnum action, string option)
    {
        Start(schedule: "other");
        Press(HouseStateEnum.Away);

        _pressed.OnNext(action);

        Assert.Equal(option, _schedule);
        Assert.Contains(option, Settings.Heating.TadoSchedule.Options);
        NotifyMock.Verify(x => x.Clear(NotifyTagEnum.Heating), Times.Once);
    }

    [Fact]
    public void OtherNotificationButton_Ignored()
    {
        Start();

        _pressed.OnNext(NotifyActionEnum.AlarmDisarm);

        Assert.Equal("Kids week", _schedule);
    }

    [Fact]
    public void AfterAnswer_FirstAwakeWithInkom_OffersLastScheduleFirst_Once()
    {
        Start();
        Press(HouseStateEnum.Away);
        _pressed.OnNext(NotifyActionEnum.Heating17);
        _questions.Clear();

        // Coming in through the veranda does not use up the offer
        Press(HouseStateEnum.Awake, inkom: false);
        Assert.Empty(_questions);
        Press(HouseStateEnum.Awake);
        Press(HouseStateEnum.Awake);

        var question = Assert.Single(_questions);
        Assert.Contains("17°", question.Message);
        Assert.Equal(["Back to Kids week", "Vakantie", "Kantoor week"], question.Choices.Select(x => x.Text));
        Assert.Equal([NotifyActionEnum.HeatingKidsWeek, NotifyActionEnum.HeatingVakantie, NotifyActionEnum.HeatingKantoorWeek], question.Choices.Select(x => x.Action));
        // A second press leaves the unanswered question on the phone
        NotifyMock.Verify(x => x.Clear(NotifyTagEnum.Heating), Times.Once);
    }

    [Fact]
    public void ScheduleTypeUnknown_ThreeSchedulesWithoutBack()
    {
        Start(schedule: "Away", houseState: "Away", tadoType: "unavailable");

        Press(HouseStateEnum.Awake);

        Assert.Equal(["Vakantie", "Kids week", "Kantoor week"], Assert.Single(_questions).Choices.Select(x => x.Text));
    }

    [Fact]
    public void NoAnswer_AwakeRemovesQuestion_NoOffer()
    {
        Start();
        Press(HouseStateEnum.Away);
        _questions.Clear();

        Press(HouseStateEnum.Awake);
        Press(HouseStateEnum.Awake);

        Assert.Empty(_questions);
        NotifyMock.Verify(x => x.Clear(NotifyTagEnum.Heating), Times.Once);
    }

    [Fact]
    public void Holiday_HeatingAwayWithoutQuestion_OfferAtReturn()
    {
        Start();

        Press(HouseStateEnum.Holiday, inkom: false);
        Assert.Equal("Away", _schedule);
        Assert.Empty(_questions);
        Press(HouseStateEnum.Awake);

        Assert.Equal("Back to Kids week", Assert.Single(_questions).Choices[0].Text);
    }

    [Fact]
    public void BackToScheduleInDropdown_NoOffer()
    {
        Start();
        Press(HouseStateEnum.Holiday, inkom: false);

        ChooseInDropdown("Vakantie");
        Press(HouseStateEnum.Awake);

        Assert.Empty(_questions);
    }

    [Theory]
    [InlineData("Holiday", "Away", 1)]
    [InlineData("Away", "17°", 1)]
    [InlineData("Away", "Kids week", 0)]
    [InlineData("Awake", "17°", 0)]
    public void Restart_OfferOnlyWhenAwayWithoutSchedule(string houseState, string schedule, int questions)
    {
        Start(schedule, houseState);

        Press(HouseStateEnum.Awake);

        Assert.Equal(questions, _questions.Count);
    }

    [Fact]
    public void LeavingQuestionOff_NothingAskedOrChanged()
    {
        Start();
        SetToggle(Settings.Notifications.HeatingLeaving, false);

        Press(HouseStateEnum.Away);
        Press(HouseStateEnum.Awake);

        Assert.Empty(_questions);
        Assert.Equal("Kids week", _schedule);
    }

    [Fact]
    public void ComingHomeQuestionOff_HolidayStillSetsAway_NothingHappensAtReturn()
    {
        Start();
        SetToggle(Settings.Notifications.HeatingComingHome, false);

        Press(HouseStateEnum.Holiday, inkom: false);
        Assert.Equal("Away", _schedule);
        Press(HouseStateEnum.Awake);

        Assert.Empty(_questions);
        Assert.Equal("Away", _schedule);
        NotifyMock.Verify(x => x.Clear(It.IsAny<NotifyTagEnum>()), Times.Never);
    }

    [Fact]
    public void ComingHomeQuestionOff_OpenLeavingQuestionIsRemoved()
    {
        Start();
        SetToggle(Settings.Notifications.HeatingComingHome, false);
        Press(HouseStateEnum.Away);
        Press(HouseStateEnum.Holiday, inkom: false);

        Press(HouseStateEnum.Awake);

        NotifyMock.Verify(x => x.Clear(NotifyTagEnum.Heating), Times.Once);
    }
}
