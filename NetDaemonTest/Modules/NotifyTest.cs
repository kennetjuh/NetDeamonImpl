using Microsoft.Extensions.Options;
using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.Modules.Notify;
using NetDaemonInterface;
using NetDaemonInterface.Models;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace NetDaemonTest.Modules
{
    public class NotifyTest : HaContextTestBase
    {
        private const string VoordeurUrl = "https://frigate.example.com/#voordeur";
        private static readonly IOptions<FrigateSettings> FrigateOptions = Options.Create(new FrigateSettings { VoordeurUrl = VoordeurUrl });
        private readonly Mock<IThinginoClient> thinginoClientMock = new();

        [Theory]
        [InlineData("title", "message")]
        public void NotifyGsmKen_Notify_VerifyMocks(string title, string message)
        {
            // Arrange 
            SetupMocks();
            haContextMock.Setup(x => x.CallService("notify", "mobile_app_a53", null,
                It.Is<NotifyMobileAppA53Parameters>(y =>
                    y.Title == title &&
                    y.Message == message)));

            var optionsMock = new Mock<IOptions<ThinginoSettings>>();
            optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
            var sut = new Notify(haContextMock.Object, thinginoClientMock.Object, optionsMock.Object, FrigateOptions);

            // Act
            sut.NotifyGsmKen(title, message, NotifyPriorityEnum.high);

            // Assert
            VerifyAllMocks();
        }

        [Theory]
        [InlineData("/local/deurbel.png", "/local/deurbel.png")]
        [InlineData("", null)]
        public void NotifyGsmKenDeurbel_Image_OnlyWhenGiven(string image, string? expectedImage)
        {
            // Arrange
            SetupMocks();
            haContextMock.Setup(x => x.CallService("notify", "mobile_app_a53", null,
                It.Is<NotifyMobileAppA53Parameters>(y =>
                    y.Title == "De deurbel gaat!" &&
                    ((RecordNotifyData)y.Data!).image == expectedImage)));

            var optionsMock = new Mock<IOptions<ThinginoSettings>>();
            optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
            var sut = new Notify(haContextMock.Object, thinginoClientMock.Object, optionsMock.Object, FrigateOptions);

            // Act
            sut.NotifyGsmKenDeurbel(image);

            // Assert
            VerifyAllMocks();
        }

        [Fact]
        public void NotifyGsmKenChoices_OwnTextsInGivenOrder()
        {
            // Arrange
            SetupMocks();
            RecordNotifyData? data = null;
            haContextMock.Setup(x => x.CallService("notify", "mobile_app_a53", null, It.IsAny<NotifyMobileAppA53Parameters>()))
                .Callback<string, string, ServiceTarget?, object?>((_, _, _, p) => data = (RecordNotifyData)((NotifyMobileAppA53Parameters)p!).Data!);
            var optionsMock = new Mock<IOptions<ThinginoSettings>>();
            optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
            var sut = new Notify(haContextMock.Object, thinginoClientMock.Object, optionsMock.Object, FrigateOptions);

            // Act
            sut.NotifyGsmKenChoices("Heating", "Question", NotifyTagEnum.Heating,
                [(NotifyActionEnum.HeatingKidsWeek, "Back to Kids week"), (NotifyActionEnum.Heating17, "17°")]);

            // Assert
            Assert.Equal("Heating", data!.tag);
            Assert.Equal([("HeatingKidsWeek", "Back to Kids week"), ("Heating17", "17°")], data.actions!.Select(x => (x.action!, x.title!)));
        }

        [Theory]
        [InlineData("message")]
        public void NotifyGsmKenTTS_Notify_VerifyMocks(string message)
        {
            // Arrange 
            SetupMocks();
            haContextMock.Setup(x => x.CallService("notify", "mobile_app_a53", null,
                It.Is<NotifyMobileAppA53Parameters>(y =>
                    y.Title == message &&
                    y.Message == "TTS")));

            var optionsMock = new Mock<IOptions<ThinginoSettings>>();
            optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
            var sut = new Notify(haContextMock.Object, thinginoClientMock.Object, optionsMock.Object, FrigateOptions);

            // Act
            sut.NotifyGsmKenTTS(message);

            // Assert
            VerifyAllMocks();
        }


        [Theory]
        [InlineData("message")]
        public void NotifyHouse_Notify_VerifyMocks(string message)
        {
            // Arrange 
            SetupMocks();
            haContextMock.Setup(x => x.CallService("tts", "google_translate_say", null,
                It.Is<TtsGoogleTranslateSayParameters>(y => y.EntityId == entities.MediaPlayer.Keuken.EntityId && y.Message == message)));
            haContextMock.Setup(x => x.CallService("tts", "google_translate_say", null,
                It.Is<TtsGoogleTranslateSayParameters>(y => y.EntityId == entities.MediaPlayer.Woonkamer.EntityId && y.Message == message)));

            var optionsMock = new Mock<IOptions<ThinginoSettings>>();
            optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
            var sut = new Notify(haContextMock.Object, thinginoClientMock.Object, optionsMock.Object, FrigateOptions);

            // Act
            sut.NotifyHouse(message);

            // Assert
            VerifyAllMocks();
        }

        [Fact]
        public void NotifyClear_Notify_VerifyMocks()
        {
            // Arrange 
            SetupMocks();
            haContextMock.Setup(x => x.CallService("notify", "mobile_app_a53", null,
                It.Is<NotifyMobileAppA53Parameters>(y =>
                    y.Title == "" &&
                    y.Message == "clear_notification")));

            var optionsMock = new Mock<IOptions<ThinginoSettings>>();
            optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
            var sut = new Notify(haContextMock.Object, thinginoClientMock.Object, optionsMock.Object, FrigateOptions);

            // Act
            sut.Clear(NotifyTagEnum.OpenCloseTuindeur);

            // Assert
            VerifyAllMocks();
        }

        [Theory]
        [MemberData(nameof(NotifyTagEnumValues))]
        public void Notify_NotifyWithTags_VerifyMocks(NotifyTagEnum tag)
        {
            // Arrange 
            NotifyMobileAppA53Parameters parameters = new NotifyMobileAppA53Parameters();
            SetupMocks();
            haContextMock.Setup(x => x.CallService("notify", "mobile_app_a53", null,
                It.IsAny<NotifyMobileAppA53Parameters>()))
                .Callback<string, string, ServiceTarget, object>((a, b, c, d) => parameters = (NotifyMobileAppA53Parameters)d);

            var optionsMock = new Mock<IOptions<ThinginoSettings>>();
            optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
            var sut = new Notify(haContextMock.Object, thinginoClientMock.Object, optionsMock.Object, FrigateOptions);

            // Act
            sut.NotifyGsmKen("", "", NotifyPriorityEnum.high, tag, null);

            // Assert
            AssertRecordNotifyData(parameters.Data as RecordNotifyData, "default", null, NotifyPriorityEnum.high, tag, null);
            VerifyAllMocks();
        }

        [Fact]
        public void Notify_NotifyHouseState_VerifyMocks()
        {
            // Arrange 
            NotifyMobileAppA53Parameters parameters = new NotifyMobileAppA53Parameters();
            SetupMocks();
            haContextMock.Setup(x => x.CallService("notify", "mobile_app_a53", null,
                It.IsAny<NotifyMobileAppA53Parameters>()))
                .Callback<string, string, ServiceTarget, object>((a, b, c, d) => parameters = (NotifyMobileAppA53Parameters)d);

            var optionsMock = new Mock<IOptions<ThinginoSettings>>();
            optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
            var sut = new Notify(haContextMock.Object, thinginoClientMock.Object, optionsMock.Object, FrigateOptions);

            // Act
            sut.NotifyHouseStateGsmKen("", "", "image", NotifyPriorityEnum.high, null);

            // Assert
            AssertRecordNotifyData(parameters.Data as RecordNotifyData, "default", "image", NotifyPriorityEnum.high, NotifyTagEnum.HouseStateChanged, null);
            VerifyAllMocks();
        }

        [Theory]
        [MemberData(nameof(NotifyActionEnumValues))]
        public void Notify_NotifyWithAction_VerifyMocks(NotifyActionEnum action)
        {
            // Arrange 
            NotifyMobileAppA53Parameters parameters = new NotifyMobileAppA53Parameters();
            SetupMocks();
            haContextMock.Setup(x => x.CallService("notify", "mobile_app_a53", null,
                It.IsAny<NotifyMobileAppA53Parameters>()))
                .Callback<string, string, ServiceTarget, object>((a, b, c, d) => parameters = (NotifyMobileAppA53Parameters)d);

            var optionsMock = new Mock<IOptions<ThinginoSettings>>();
            optionsMock.Setup(o => o.Value).Returns(new ThinginoSettings());
            var sut = new Notify(haContextMock.Object, thinginoClientMock.Object, optionsMock.Object, FrigateOptions);

            // Act
            sut.NotifyGsmKen("", "", NotifyPriorityEnum.high, null, new() { action });

            // Assert
            AssertRecordNotifyData(parameters.Data as RecordNotifyData, "default", null, NotifyPriorityEnum.high, null, action);
            VerifyAllMocks();
        }

        private Notify CreateNotify(ThinginoSettings? settings = null, string? voordeurUrl = VoordeurUrl)
        {
            SetupMocks();
            return new Notify(haContextMock.Object, thinginoClientMock.Object, Options.Create(settings ?? new ThinginoSettings()), Options.Create(new FrigateSettings { VoordeurUrl = voordeurUrl }));
        }

        private List<IInvocation> ServiceCalls() => haContextMock.Invocations.Where(i => i.Method.Name == nameof(IHaContext.CallService)).ToList();

        [Fact]
        public void NotifyGsmAlarm_SendsMessageAndSpokenAlarm()
        {
            // Arrange
            var sut = CreateNotify();

            // Act
            sut.NotifyGsmAlarm();

            // Assert - a normal notification and one that is spoken at full volume
            var calls = ServiceCalls();
            Assert.Equal(2, calls.Count);
            Assert.All(calls, c => Assert.Equal("mobile_app_a53", c.Arguments[1]));
            var message = (NotifyMobileAppA53Parameters)calls[0].Arguments[3]!;
            Assert.Equal("Alarm triggered", message.Title);
            Assert.Equal("high", ((RecordNotifyData)message.Data!).importance);
            var spoken = (NotifyMobileAppA53Parameters)calls[1].Arguments[3]!;
            Assert.Equal("TTS", spoken.Message);
            Assert.Equal("alarm_stream_max", ((RecordNotifyData)spoken.Data!).media_stream);
            Assert.Equal("Huis alarm is geactiveerd, ik herhaal het huis alarm is geactiveerd", ((RecordNotifyData)spoken.Data!).tts_text);
        }

        [Fact]
        public void HandleNotificationEvent_Refresh_ReportedOnActionPressed_NoServiceCall()
        {
            // Arrange
            var sut = CreateNotify();
            var pressed = new List<NotifyActionEnum>();
            using var _ = sut.ActionPressed.Subscribe(pressed.Add);

            // Act
            sut.HandleNotificationEvent(NotifyActionEnum.RefreshHouseState);
            sut.HandleNotificationEvent(NotifyActionEnum.AnswerCall);

            // Assert
            Assert.Equal([NotifyActionEnum.RefreshHouseState, NotifyActionEnum.AnswerCall], pressed);
            Assert.Empty(ServiceCalls());
        }

        [Fact]
        public void HandleNotificationEvent_AnswerCall_AnswersDoorbellCamera()
        {
            // Arrange
            var sut = CreateNotify(new ThinginoSettings { Voordeur = "camera" });

            // Act
            sut.HandleNotificationEvent(NotifyActionEnum.AnswerCall);

            // Assert
            thinginoClientMock.Verify(x => x.AnswerDeurbelAsync("camera"), Times.Once);
            Assert.Empty(ServiceCalls());
        }

        [Theory]
        [InlineData(NotifyActionEnum.UriDashboard)]
        [InlineData(NotifyActionEnum.UriDeurbel)]
        public void HandleNotificationEvent_Uri_DoesNothing(NotifyActionEnum action)
        {
            // Arrange - the phone opens the link itself
            var sut = CreateNotify();

            // Act
            sut.HandleNotificationEvent(action);

            // Assert
            Assert.Empty(ServiceCalls());
            thinginoClientMock.VerifyNoOtherCalls();
        }

        [Fact]
        public void NotifyGsmKenDeurbel_OpenCameraButton_OpensConfiguredUrl()
        {
            // Arrange
            var sut = CreateNotify();

            // Act
            sut.NotifyGsmKenDeurbel("");

            // Assert
            var actions = DoorbellButtons();
            Assert.Equal(["AnswerCall", "URI"], actions.Select(x => x.action));
            Assert.Equal("Open Camera", actions[1].title);
            Assert.Equal(VoordeurUrl, actions[1].uri);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void NotifyGsmKenDeurbel_NoUrlConfigured_OnlyAnswerButton(string? url)
        {
            // Arrange
            var sut = CreateNotify(voordeurUrl: url);

            // Act
            sut.NotifyGsmKenDeurbel("");
            sut.HandleNotificationEvent(NotifyActionEnum.UriDeurbel); // must not throw

            // Assert - no button that opens nothing
            Assert.Equal(["AnswerCall"], DoorbellButtons().Select(x => x.action));
        }

        [Fact]
        public void NotifyAlarm_StickyWithImageTagAndButtons()
        {
            // Arrange
            var sut = CreateNotify();

            // Act
            sut.NotifyAlarm("Alarm triggered", "OpenClose Inkom opened at 02:13", "/local/alarm.jpg?t=1");

            // Assert
            var parameters = (NotifyMobileAppA53Parameters)Assert.Single(ServiceCalls()).Arguments[3]!;
            var data = (RecordNotifyData)parameters.Data!;
            Assert.Equal("Alarm triggered", parameters.Title);
            Assert.Equal("OpenClose Inkom opened at 02:13", parameters.Message);
            Assert.Equal("/local/alarm.jpg?t=1", data.image);
            Assert.Equal(nameof(NotifyTagEnum.Alarm), data.tag);
            Assert.Equal("true", data.sticky);
            Assert.Equal(["AlarmDisarm", "URI", "URI"], data.actions!.Select(x => x.action));
            Assert.Equal(["Disarm", "Dashboard", "Frigate"], data.actions!.Select(x => x.title));
            Assert.Equal("/dashboard-alarm/alarm", data.actions![1].uri);
            Assert.Equal("https://frigate.example.com/", data.actions![2].uri);
        }

        [Fact]
        public void NotifyAlarm_NoFrigateUrl_NoFrigateButtonAndNoImage()
        {
            // Arrange
            var sut = CreateNotify(voordeurUrl: null);

            // Act
            sut.NotifyAlarm("Alarm triggered", "x", null);

            // Assert
            var data = (RecordNotifyData)((NotifyMobileAppA53Parameters)Assert.Single(ServiceCalls()).Arguments[3]!).Data!;
            Assert.Null(data.image);
            Assert.Equal(["Disarm", "Dashboard"], data.actions!.Select(x => x.title));
        }

        private List<RecordNotifyAction> DoorbellButtons()
        {
            var parameters = (NotifyMobileAppA53Parameters)Assert.Single(ServiceCalls()).Arguments[3]!;
            return ((RecordNotifyData)parameters.Data!).actions!;
        }

        public static IEnumerable<object[]> NotifyActionEnumValues()
        {
            foreach (var value in Enum.GetValues(typeof(NotifyActionEnum)))
            {
                yield return new object[] { value };
            }
        }

        public static IEnumerable<object[]> NotifyTagEnumValues()
        {
            foreach (var value in Enum.GetValues(typeof(NotifyTagEnum)))
            {
                yield return new object[] { value };
            }
        }

        private void AssertRecordNotifyData(RecordNotifyData? data, string? channel, string? image, NotifyPriorityEnum priority, NotifyTagEnum? tag, NotifyActionEnum? action)
        {
            Assert.NotNull(data);
            if (data != null)
            {
                Assert.Equal("", data.color);
                Assert.Equal("high", data.priority);
                Assert.Equal("true", data.sticky);
                Assert.Equal(0, data.ttl);

                Assert.Equal(tag?.ToString(), data.tag);
                Assert.Equal(channel, data.channel);
                Assert.Equal(image, data.image);
                Assert.Equal(priority.ToString(), data.importance);

                if (action != null)
                {
                    var actionString = action.ToString()!;
                    if (actionString.StartsWith("Uri"))
                    {
                        actionString = "URI";
                    }
                    Assert.Equal(actionString, data.actions!.Single().action);
                }
                else
                {
                    Assert.Null(data.actions);
                }
            }
        }

        private NotifyMobileAppA53Parameters SingleNotification() =>
            (NotifyMobileAppA53Parameters)Assert.Single(ServiceCalls()).Arguments[3]!;

        [Fact]
        public void NotifyHouse_BothSpeakersAtFullVolumeBeforeSpeaking()
        {
            // Arrange
            var sut = CreateNotify();

            // Act
            sut.NotifyHouse("message");

            // Assert
            var calls = ServiceCalls();
            Assert.Equal(["volume_set", "volume_set", "google_translate_say", "google_translate_say"], calls.Select(c => (string)c.Arguments[1]!));
            Assert.Equal([entities.MediaPlayer.Keuken.EntityId, entities.MediaPlayer.Woonkamer.EntityId],
                calls.Take(2).Select(c => ((ServiceTarget)c.Arguments[2]!).EntityIds!.Single()));
            Assert.All(calls.Take(2), c => Assert.Equal(1, ((MediaPlayerVolumeSetParameters)c.Arguments[3]!).VolumeLevel));
        }

        public static TheoryData<string, Action<Notify>> SilentNotifications() => new()
        {
            { "NotifyGsm", x => x.NotifyGsm("title", "message", NotifyPriorityEnum.high) },
            { "NotifyGsmKen", x => x.NotifyGsmKen("title", "message", NotifyPriorityEnum.high) },
            { "NotifyHouseStateGsmKen", x => x.NotifyHouseStateGsmKen("title", "message", "image", NotifyPriorityEnum.high) },
            { "Clear", x => x.Clear(NotifyTagEnum.Alarm) },
            { "NotifyAlarm", x => x.NotifyAlarm("title", "message", null) },
            { "NotifyGsmKenDeurbel", x => x.NotifyGsmKenDeurbel("") },
        };

        [Theory]
        [MemberData(nameof(SilentNotifications), DisableDiscoveryEnumeration = true)]
        public void Notifications_AreNotSpoken(string name, Action<Notify> send)
        {
            // Arrange
            var sut = CreateNotify();

            // Act
            send(sut);

            // Assert - one notification, without the spoken alarm stream
            Assert.True(((RecordNotifyData)SingleNotification().Data!).media_stream is null, name);
        }

        [Theory]
        [InlineData(NotifyPriorityEnum.high, "default")]
        [InlineData(NotifyPriorityEnum.low, "silent")]
        public void NotifyGsm_ChannelFollowsPriority(NotifyPriorityEnum priority, string channel)
        {
            // Arrange
            var sut = CreateNotify();

            // Act
            sut.NotifyGsm("title", "message", priority);

            // Assert
            var notification = SingleNotification();
            Assert.Equal("title", notification.Title);
            Assert.Equal("message", notification.Message);
            Assert.Equal(channel, ((RecordNotifyData)notification.Data!).channel);
        }

        [Fact]
        public void NotifyGsmKenDeurbel_OwnChannelAndNoText()
        {
            // Arrange
            var sut = CreateNotify();

            // Act
            sut.NotifyGsmKenDeurbel("");

            // Assert
            Assert.Equal("", SingleNotification().Message);
            Assert.Equal("Deurbel", ((RecordNotifyData)SingleNotification().Data!).channel);
        }

        [Fact]
        public void NotifyGsmAlarm_MessageHasText()
        {
            // Arrange
            var sut = CreateNotify();

            // Act
            sut.NotifyGsmAlarm();

            // Assert
            Assert.Equal("Alarm triggered", ((NotifyMobileAppA53Parameters)ServiceCalls()[0].Arguments[3]!).Message);
        }
    }
}
