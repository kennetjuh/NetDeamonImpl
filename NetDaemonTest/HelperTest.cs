using Moq;
using NetDaemonImpl;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using Xunit;

namespace NetDaemonTest;

public class HelperTest
{
    [Fact]
    public void GetDayNightState_Day_ReturnsDay()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.InputSelect.DayOrNight, DayNightEnum.Day.ToString());

        // Act
        var result = Helper.GetDayNightState(entities);

        // Assert
        Assert.Equal(DayNightEnum.Day, result);
    }

    [Fact]
    public void GetDayNightState_Night_ReturnsNight()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.InputSelect.DayOrNight, DayNightEnum.Night.ToString());

        // Act
        var result = Helper.GetDayNightState(entities);

        // Assert
        Assert.Equal(DayNightEnum.Night, result);
    }

    [Fact]
    public void GetDayNightState_InvalidState_ReturnsDay()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.InputSelect.DayOrNight, "invalid");

        // Act
        var result = Helper.GetDayNightState(entities);

        // Assert
        Assert.Equal(DayNightEnum.Day, result);
    }

    [Fact]
    public void GetHouseState_Home_ReturnsHome()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.InputText.Housestate, HouseStateEnum.Home.ToString());

        // Act
        var result = Helper.GetHouseState(entities);

        // Assert
        Assert.Equal(HouseStateEnum.Home, result);
    }

    [Fact]
    public void GetHouseState_Away_ReturnsAway()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.InputText.Housestate, HouseStateEnum.Away.ToString());

        // Act
        var result = Helper.GetHouseState(entities);

        // Assert
        Assert.Equal(HouseStateEnum.Away, result);
    }

    [Fact]
    public void GetHouseState_Sleeping_ReturnsSleeping()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.InputText.Housestate, HouseStateEnum.Sleeping.ToString());

        // Act
        var result = Helper.GetHouseState(entities);

        // Assert
        Assert.Equal(HouseStateEnum.Sleeping, result);
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("Awake")] // the old name of Home, still in the helper after the rename
    public void GetHouseState_InvalidState_ReturnsHome(string state)
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.InputText.Housestate, state);

        // Act
        var result = Helper.GetHouseState(entities);

        // Assert
        Assert.Equal(HouseStateEnum.Home, result);
    }

    [Theory]
    [InlineData("Disarmed", AlarmStateEnum.Disarmed)]
    [InlineData("Arming", AlarmStateEnum.Arming)]
    [InlineData("Armed", AlarmStateEnum.Armed)]
    [InlineData("Triggering", AlarmStateEnum.Triggering)]
    [InlineData("Triggered", AlarmStateEnum.Triggered)]
    [InlineData("nonsense", AlarmStateEnum.Disarmed)]
    public void GetAlarmState_ReadsAlarmStateSetting(string stored, AlarmStateEnum expected)
    {
        // Arrange
        var settings = new Mock<ISettingsProvider>(MockBehavior.Strict);
        settings.Setup(x => x.Get(Settings.Alarm.State)).Returns(stored);

        // Act
        var result = Helper.GetAlarmState(settings.Object);

        // Assert
        Assert.Equal(expected, result);
    }
}
