using NetDaemon.HassModel.Entities;
using NetDaemonImpl.Modules;
using Moq;
using NetDaemonInterface;
using NetDaemonTest.Apps.Helpers;
using System.Linq;
using Xunit;

namespace NetDaemonTest.Modules
{
    public class LuxBasesBrightnessTest : HaContextTestBase
    {
        private readonly Mock<ISettingsProvider> settings = new(MockBehavior.Strict);
        private readonly BrightnessDefaults brightness = new();

        public LuxBasesBrightnessTest() => brightness.Apply(settings);

        [Fact]
        public void GetLux_StateNull_VerifyReturn()
        {
            // Arrange 
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = null });

            // Act
            var sut = new LuxBasedBrightness(haContextMock.Object, settings.Object);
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
            var sut = new LuxBasedBrightness(haContextMock.Object, settings.Object);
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
            var sut = new LuxBasedBrightness(haContextMock.Object, settings.Object);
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
            var sut = new LuxBasedBrightness(haContextMock.Object, settings.Object);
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
            var sut = new LuxBasedBrightness(haContextMock.Object, settings.Object);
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
            var sut = new LuxBasedBrightness(haContextMock.Object, settings.Object);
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
            var brightness = new LuxBasedBrightness(haContextMock.Object, settings.Object).GetBrightness(0, 60);

            // Assert
            Assert.Equal(expected, brightness);
        }

        [Theory]
        [InlineData(new double[] { 1, 2, 3, 4, 5, 6 }, 40)] // lower steps: brighter at the same light
        [InlineData(new double[] { 6, 1, 5, 2, 4, 3 }, 40)] // the order does not matter
        [InlineData(new double[] { 5, 6, 7, 8, 9, 10 }, 0)]
        public void GetBrightness_ChangedSteps_UsedAtOnce(double[] steps, double expected)
        {
            // Arrange - the steps change after the start
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = "4" });
            var sut = new LuxBasedBrightness(haContextMock.Object, settings.Object);
            foreach (var (setting, value) in Settings.BrightnessDaylightSteps.All.Zip(steps))
            {
                brightness.Set(setting, value);
            }

            // Act
            var actual = sut.GetBrightness(0, 60);

            // Assert
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void GetBrightness_DarkBrighterThanBright_GoesDown()
        {
            haContextMock.Setup(x => x.GetState(entities.Sensor.SensorLux1.EntityId)).Returns(new EntityState() { State = "50" });

            Assert.Equal(40, new LuxBasedBrightness(haContextMock.Object, settings.Object).GetBrightness(60, 0));
        }
    }
}
