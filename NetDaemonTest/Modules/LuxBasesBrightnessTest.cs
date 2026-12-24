using NetDaemon.HassModel.Entities;
using NetDaemonImpl.Modules;
using Xunit;

namespace NetDaemonTest.Modules
{
    public class LuxBasesBrightnessTest : HaContextTestBase
    {
        [Fact]
        public void GetLux_StateNull_VerifyReturn()
        {
            // Arrange 
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = null });

            // Act
            var sut = new LuxBasedBrightness(haContextMock.Object);
            var lux = sut.GetLux();

            // Assert
            Assert.Equal(500, lux);
        }

        [Fact]
        public void GetLux_StateOk_VerifyReturn()
        {
            // Arrange 
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = "10" });

            // Act
            var sut = new LuxBasedBrightness(haContextMock.Object);
            var lux = sut.GetLux();

            // Assert
            Assert.Equal(10, lux);
        }

        [Fact]
        public void GetLux_OnlySecondSensor_ReturnsSecondSensor()
        {
            // Arrange
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = null });
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux2.EntityId)).Returns(new EntityState() { State = "30" });

            // Act
            var sut = new LuxBasedBrightness(haContextMock.Object);
            var lux = sut.GetLux();

            // Assert
            Assert.Equal(30, lux);
        }

        [Fact]
        public void GetLux_BothSensors_ReturnsRoundedAverage()
        {
            // Arrange
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = "10" });
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux2.EntityId)).Returns(new EntityState() { State = "20.15" });

            // Act
            var sut = new LuxBasedBrightness(haContextMock.Object);
            var lux = sut.GetLux();

            // Assert
            Assert.Equal(15.1, lux);
        }

        [Theory]
        [InlineData(1, 100, 0, 1)]
        [InlineData(1, 100, 30, 17.5)]
        [InlineData(1, 100, 80, 34)]
        [InlineData(1, 100, 150, 50.5)]
        [InlineData(1, 100, 250, 67)]
        [InlineData(1, 100, 750, 83.5)]
        [InlineData(1, 100, 1500, 100)]
        public void GetBrightness_VariableLuxAndMinAndMax_VerifyResult(int min, int max, int lux, double expected)
        {
            // Arrange 
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = lux.ToString() });

            // Act
            var sut = new LuxBasedBrightness(haContextMock.Object);
            var actual = sut.GetBrightness(min, max);

            // Assert
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void GetBrightness_LuxNull_VerifyResult()
        {
            // Arrange 
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = null });

            // Act
            var sut = new LuxBasedBrightness(haContextMock.Object);
            var actual = sut.GetBrightness(1, 100);

            // Assert
            Assert.Equal(1, actual);
        }

        [Theory]
        [InlineData("19.9", 0)]
        [InlineData("20", 10)]
        [InlineData("50", 20)]
        public void GetBrightness_BorderOfARange_BelongsToTheBrighterStep(string lux, double expected)
        {
            // Arrange - six steps of 10
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = lux });

            // Act
            var brightness = new LuxBasedBrightness(haContextMock.Object).GetBrightness(0, 60);

            // Assert
            Assert.Equal(expected, brightness);
        }
    }
}
