using NetDaemonImpl.Modules;
using Moq;
using NetDaemonInterface;
using Xunit;

namespace NetDaemonTest.Modules
{
    public class DelayProviderTest
    {
        [Fact]
        public void GetDelays_Verifydelay()
        {
            // Arrange
            var settings = new Mock<ISettingsProvider>(MockBehavior.Strict);
            settings.Setup(x => x.Get(Settings.Motion.LightsOffAfter)).Returns(7);

            // Act
            var delayProvider = new DelayProvider(settings.Object);

            // Assert
            Assert.Equal(TimeSpan.FromMinutes(7), delayProvider.MotionClear);
            Assert.Equal(TimeSpan.FromMinutes(10), delayProvider.MotionClearManual);
            Assert.Equal(TimeSpan.FromSeconds(5), delayProvider.ManualOffTimeout);
            Assert.Equal(TimeSpan.FromSeconds(1), delayProvider.MotionOnSequenceDelay);
            Assert.Equal(TimeSpan.FromSeconds(5), delayProvider.ModeCycleTimeout);
        }
    }
}
