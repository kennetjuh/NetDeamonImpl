using NetDaemonImpl.Extensions;
using NetDaemonTest.Apps.Helpers;
using Xunit;

namespace NetDaemonTest;

public class EntityExtensionsTest
{
    [Fact]
    public void LightEntity_IsOn_StateOn_ReturnsTrue()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.Light.LightBadkamer1, "on");

        // Act & Assert
        Assert.True(entities.Light.LightBadkamer1.IsOn());
    }

    [Fact]
    public void LightEntity_IsOn_StateOff_ReturnsFalse()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.Light.LightBadkamer1, "off");

        // Act & Assert
        Assert.False(entities.Light.LightBadkamer1.IsOn());
    }

    [Fact]
    public void LightEntity_IsOff_StateOff_ReturnsTrue()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.Light.LightBadkamer1, "off");

        // Act & Assert
        Assert.True(entities.Light.LightBadkamer1.IsOff());
    }

    [Fact]
    public void LightEntity_IsOff_StateOn_ReturnsFalse()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.Light.LightBadkamer1, "on");

        // Act & Assert
        Assert.False(entities.Light.LightBadkamer1.IsOff());
    }

    [Fact]
    public void SwitchEntity_IsOn_StateOn_ReturnsTrue()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.Switch.PlugGarage, "on");

        // Act & Assert
        Assert.True(entities.Switch.PlugGarage.IsOn());
    }

    [Fact]
    public void SwitchEntity_IsOff_StateOff_ReturnsTrue()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.Switch.PlugGarage, "off");

        // Act & Assert
        Assert.True(entities.Switch.PlugGarage.IsOff());
    }

    [Fact]
    public void InputBooleanEntity_IsOn_StateOn_ReturnsTrue()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.InputBoolean.KidsBedReminderSpokenInTheHouse, "on");

        // Act & Assert
        Assert.True(entities.InputBoolean.KidsBedReminderSpokenInTheHouse.IsOn());
    }

    [Fact]
    public void InputBooleanEntity_IsOff_StateOff_ReturnsTrue()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);
        haMock.TriggerStateChange(entities.InputBoolean.KidsBedReminderSpokenInTheHouse, "off");

        // Act & Assert
        Assert.True(entities.InputBoolean.KidsBedReminderSpokenInTheHouse.IsOff());
    }

    [Fact]
    public void InputBooleanEntity_IsOn_StateNull_ReturnsFalse()
    {
        // Arrange
        var haMock = new HaContextMock(Moq.MockBehavior.Strict);
        haMock.CallBase = true;
        var entities = new Entities(haMock.Object);

        // Act & Assert (state is null by default)
        Assert.False(entities.InputBoolean.KidsBedReminderSpokenInTheHouse.IsOn());
    }

    [Fact]
    public void SetDatetime_SendsOnlyTheGivenValues()
    {
        // Arrange
        var haMock = new Moq.Mock<IHaContext>();
        var target = new InputDatetimeEntity(haMock.Object, "input_datetime.test");

        // Act
        EntityExtensions.SetDatetime(target, date: "2026-01-02", time: "03:04:05", datetime: "2026-01-02 03:04:05", timestamp: 42);

        // Assert
        haMock.Verify(x => x.CallService("input_datetime", "set_datetime",
            Moq.It.Is<NetDaemon.HassModel.Entities.ServiceTarget>(t => System.Linq.Enumerable.Single(t.EntityIds!) == "input_datetime.test"),
            new MyInputDatetimeSetDatetimeParameters { Date = "2026-01-02", Time = "03:04:05", Datetime = "2026-01-02 03:04:05", Timestamp = 42 }), Moq.Times.Once);
    }
}
