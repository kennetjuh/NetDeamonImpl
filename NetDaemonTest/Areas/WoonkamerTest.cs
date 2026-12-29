using NetDaemonInterface;
using NetDaemonInterface.Buttons;
using Moq;
using NetDaemon.HassModel.Entities;
using NetDaemonImpl.apps.Areas;
using NetDaemonInterface.Enums;
using NetDaemonInterface.Observable;
using NetDaemonTest.Apps.Helpers;
using System.Linq;
using System.Reactive.Subjects;
using Xunit;

namespace NetDaemonTest.Areas;

public class WoonkamerTest : TestBase
{
    private readonly Subject<ButtonEvent> buttonSubject = new();

    private void SetupMocks(double open = 90, double closed = 25)
    {
        // Conditional: only the tests of the curtains use them
        SettingsProviderMock.When(() => true).Setup(x => x.Get(Settings.Curtains.PositionButtonUp)).Returns(open);
        SettingsProviderMock.When(() => true).Setup(x => x.Get(Settings.Curtains.PositionButtonDown)).Returns(closed);
        DeconzButtonEventsMock.Setup(x => x.Event).Returns(buttonSubject);
        LightControlMock.Setup(x => x.AddMaxWhiteLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerBureau.EntityId)));
        LightControlMock.Setup(x => x.AddMaxWhiteLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerBank.EntityId)));
    }

    [Fact]
    public void Woonkamer_3dPrinterButton_Single_ControlsLight()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        LightControlMock.Setup(x => x.ButtonDefaultLuxBased(ButtonEventType.Single, It.Is<LightEntity>(l => l.EntityId == Entities.Light.Printhoek.EntityId), 150, 255)).Returns(true);

        var app = Context.GetApp<Woonkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer._3dPrinter, ButtonEventType.Single, DateTime.MinValue));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Woonkamer_WoonkamerButton_Single_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        HaMock.Setup(x => x.CallService("light", "turn_off", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Light.Printhoek.EntityId), It.IsAny<object>()));
        LightControlMock.Setup(x => x.ButtonDefaultLuxBased(ButtonEventType.Single, It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerBank.EntityId), 1, 255)).Returns(true);
        LightControlMock.Setup(x => x.ButtonDefaultLuxBased(ButtonEventType.Single, It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerBureau.EntityId), 1, 255)).Returns(true);

        var app = Context.GetApp<Woonkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Woonkamer, ButtonEventType.Single, DateTime.MinValue));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Woonkamer_BankButton_Single_RecentPress_LightsOn()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        HaMock.Setup(x => x.CallService("light", "turn_off", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Light.Printhoek.EntityId), It.IsAny<object>()));
        LightControlMock.Setup(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerNis.EntityId), 100)).Returns(true);
        HaMock.Setup(x => x.CallService("switch", "turn_on", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Switch.PlugWoonkamerKast.EntityId), null));
        LightControlMock.Setup(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerBank.EntityId), 1)).Returns(true);
        LightControlMock.Setup(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerBureau.EntityId), 1)).Returns(true);

        var app = Context.GetApp<Woonkamer>();

        // Act - previousEvent is recent (less than 2 seconds ago)
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Bank, ButtonEventType.Single, Scheduler.Now.UtcDateTime.AddSeconds(-1)));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Woonkamer_BankButton_Single_OldPress_LightsOff()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        HaMock.Setup(x => x.CallService("light", "turn_off", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Light.Printhoek.EntityId), It.IsAny<object>()));
        LightControlMock.Setup(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerNis.EntityId), 100)).Returns(true);
        HaMock.Setup(x => x.CallService("switch", "turn_on", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Switch.PlugWoonkamerKast.EntityId), null));
        LightControlMock.Setup(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerBank.EntityId), 0)).Returns(false);
        LightControlMock.Setup(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerBureau.EntityId), 0)).Returns(false);

        var app = Context.GetApp<Woonkamer>();

        // Act - previousEvent is old (more than 2 seconds ago)
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Bank, ButtonEventType.Single, DateTime.MinValue));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Woonkamer_BankButton_Double_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        HaMock.Setup(x => x.CallService("light", "turn_off", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Light.Printhoek.EntityId), It.IsAny<object>()));
        LightControlMock.Setup(x => x.ButtonDefault(ButtonEventType.Double, It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerNis.EntityId))).Returns(true);

        var app = Context.GetApp<Woonkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Bank, ButtonEventType.Double, DateTime.MinValue));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Woonkamer_BankButton_LongPress_VerifyCalls()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        HaMock.Setup(x => x.CallService("light", "turn_off", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == Entities.Light.Printhoek.EntityId), It.IsAny<object>()));
        LightControlMock.Setup(x => x.ButtonDefault(ButtonEventType.LongPress, It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerNis.EntityId))).Returns(true);

        var app = Context.GetApp<Woonkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Bank, ButtonEventType.LongPress, DateTime.MinValue));

        // Assert
        VerifyAllMocks();
    }

    [Fact]
    public void Woonkamer_GordijnButton_UpOpen_MovesCoverTo90()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        HaMock.Setup(x => x.CallService("cover", "set_cover_position", It.IsAny<ServiceTarget>(), It.IsAny<CoverSetCoverPositionParameters>()));

        var app = Context.GetApp<Woonkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Gordijn, ButtonEventType.up_open, DateTime.MinValue));

        // Assert - all four curtains go to 90
        VerifyAllMocks();
        foreach (var gordijn in new[] { Entities.Cover.WoonkamerGordijn1, Entities.Cover.WoonkamerGordijn2, Entities.Cover.WoonkamerGordijn3, Entities.Cover.WoonkamerGordijn4 })
        {
            HaMock.Verify(x => x.CallService("cover", "set_cover_position",
                It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == gordijn.EntityId),
                It.Is<CoverSetCoverPositionParameters>(p => p.Position == 90)), Times.Once);
        }
    }

    [Fact]
    public void Woonkamer_GordijnButton_DownClose_MovesCoverTo25()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        HaMock.Setup(x => x.CallService("cover", "set_cover_position", It.IsAny<ServiceTarget>(), It.IsAny<CoverSetCoverPositionParameters>()));

        var app = Context.GetApp<Woonkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Gordijn, ButtonEventType.down_close, DateTime.MinValue));

        // Assert - all four curtains go to 25
        VerifyAllMocks();
        foreach (var gordijn in new[] { Entities.Cover.WoonkamerGordijn1, Entities.Cover.WoonkamerGordijn2, Entities.Cover.WoonkamerGordijn3, Entities.Cover.WoonkamerGordijn4 })
        {
            HaMock.Verify(x => x.CallService("cover", "set_cover_position",
                It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == gordijn.EntityId),
                It.Is<CoverSetCoverPositionParameters>(p => p.Position == 25)), Times.Once);
        }
    }

    private CoverEntity[] Gordijnen => [Entities.Cover.WoonkamerGordijn1, Entities.Cover.WoonkamerGordijn2, Entities.Cover.WoonkamerGordijn3, Entities.Cover.WoonkamerGordijn4];

    private void SetPositions(params int[] positions)
    {
        foreach (var (gordijn, position) in Gordijnen.Zip(positions))
        {
            HaMock.TriggerStateChange(gordijn, "open", new { current_position = position });
        }
    }

    private void CreateWoonkamerWithCurtains(params int[] positions)
    {
        ResetAllMocks();
        SetupMocks();
        HaMock.Setup(x => x.CallService("cover", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        SetPositions(positions);
        Context.GetApp<Woonkamer>();
    }

    private void PressGordijn(ButtonEventType press) =>
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Gordijn, press, DateTime.MinValue));

    private void VerifyStopped(Times times)
    {
        foreach (var gordijn in Gordijnen)
        {
            HaMock.Verify(x => x.CallService("cover", "stop_cover", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == gordijn.EntityId), null), times);
        }
    }

    /// <summary>All four curtains moved once to this position, and to no other position.</summary>
    private void VerifyMovedOnlyTo(long position)
    {
        foreach (var gordijn in Gordijnen)
        {
            HaMock.Verify(x => x.CallService("cover", "set_cover_position", It.Is<ServiceTarget>(s => s.EntityIds!.SingleOrDefault()! == gordijn.EntityId),
                It.Is<CoverSetCoverPositionParameters>(p => p.Position == position)), Times.Once);
        }
        VerifyMoves(Times.Exactly(4));
    }

    private void VerifyMoves(Times times) =>
        HaMock.Verify(x => x.CallService("cover", "set_cover_position", It.IsAny<ServiceTarget>(), It.IsAny<object>()), times);

    [Theory]
    [InlineData(50, ButtonEventType.up_open, 80)]
    [InlineData(80, ButtonEventType.up_open, 100)] // already open: completely open
    [InlineData(90, ButtonEventType.up_open, 80)] // the default is not special any more
    [InlineData(50, ButtonEventType.down_close, 10)]
    public void Woonkamer_GordijnButton_UsesThePositionsOfTheSettings(int from, ButtonEventType press, int expected)
    {
        // Arrange
        ResetAllMocks();
        SetupMocks(open: 80, closed: 10);
        HaMock.Setup(x => x.CallService("cover", It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        SetPositions(from, from, from, from);
        Context.GetApp<Woonkamer>();

        // Act
        PressGordijn(press);

        // Assert
        VerifyMovedOnlyTo(expected);
    }

    [Fact]
    public void Woonkamer_GordijnButton_UpAt90_MovesTo100()
    {
        // Arrange
        CreateWoonkamerWithCurtains(90, 90, 90, 90);

        // Act
        PressGordijn(ButtonEventType.up_open);

        // Assert
        VerifyMovedOnlyTo(100);
    }

    [Theory]
    [InlineData(new[] { 25, 25, 25, 25 }, new[] { 40, 50, 45, 45 }, 50)] // opening: align on the highest
    [InlineData(new[] { 90, 90, 90, 90 }, new[] { 60, 50, 55, 55 }, 50)] // closing: align on the lowest
    public void Woonkamer_GordijnButton_WhileMoving_StopsAndAligns(int[] before, int[] during, int expected)
    {
        // Arrange - the position check runs every second
        CreateWoonkamerWithCurtains(before);
        SetPositions(during);
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);

        // Act
        PressGordijn(ButtonEventType.down_close);

        // Assert - stop right away, align after 2 seconds
        VerifyStopped(Times.Once());
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks - 1);
        VerifyMoves(Times.Never());
        Scheduler.AdvanceBy(1);
        VerifyMovedOnlyTo(expected);
    }

    [Fact]
    public void Woonkamer_GordijnButton_AfterMovementEnded_MovesInsteadOfStops()
    {
        // Arrange - moved, then one check without a change
        CreateWoonkamerWithCurtains(90, 90, 90, 90);
        SetPositions(60, 60, 60, 60);
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks);

        // Act
        PressGordijn(ButtonEventType.down_close);

        // Assert
        VerifyStopped(Times.Never());
        VerifyMovedOnlyTo(25);
    }

    [Theory]
    [InlineData(new[] { 25, 25, 25, 25 }, new[] { 30, 20, 25, 25 }, 20)] // average unchanged: counts as closing
    [InlineData(new[] { 25, 25, 25, 25 }, new[] { 25, 50, 45, 45 }, 50)] // one has not started yet, the average opens
    [InlineData(new[] { 20, 90, 90, 90 }, new[] { 20, 60, 60, 60 }, 20)] // one was already down, the average closes
    public void Woonkamer_GordijnButton_CurtainsNotInStep_DirectionFromAverage(int[] before, int[] during, int expected)
    {
        // Arrange
        CreateWoonkamerWithCurtains(before);
        SetPositions(during);
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(1).Ticks);

        // Act
        PressGordijn(ButtonEventType.down_close);
        Scheduler.AdvanceBy(TimeSpan.FromSeconds(2).Ticks);

        // Assert
        VerifyMovedOnlyTo(expected);
    }

    [Fact]
    public void Woonkamer_GordijnButton_UpWithOnlyOneAt90_MovesAllTo90()
    {
        // Arrange
        CreateWoonkamerWithCurtains(90, 100, 100, 100);

        // Act
        PressGordijn(ButtonEventType.up_open);

        // Assert
        VerifyMovedOnlyTo(90);
    }

    [Fact]
    public void Woonkamer_BankButton_SecondPressAfterExactly2Seconds_LightsOn()
    {
        // Arrange
        ResetAllMocks();
        SetupMocks();
        HaMock.Setup(x => x.CallService(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ServiceTarget>(), It.IsAny<object>()));
        LightControlMock.Setup(x => x.SetLight(It.IsAny<LightEntity>(), It.IsAny<double?>())).Returns(true);
        var app = Context.GetApp<Woonkamer>();

        // Act
        buttonSubject.OnNext(new ButtonEvent(ButtonAreas.Woonkamer.Bank, ButtonEventType.Single, Scheduler.Now.UtcDateTime.AddSeconds(-2)));

        // Assert
        LightControlMock.Verify(x => x.SetLight(It.Is<LightEntity>(l => l.EntityId == Entities.Light.WoonkamerBank.EntityId), 1), Times.Once);
    }
}
