using NetDaemonInterface;

namespace NetDaemonImpl.Modules
{
    public class DelayProvider(ISettingsProvider settingsProvider) : IDelayProvider
    {
        public TimeSpan MotionClear => TimeSpan.FromMinutes(settingsProvider.Get(Settings.Motion.LightsOffAfter));

        public TimeSpan MotionClearManual => TimeSpan.FromMinutes(10);

        public TimeSpan ManualOffTimeout => TimeSpan.FromSeconds(5);

        public TimeSpan MotionOnSequenceDelay => TimeSpan.FromSeconds(1);

        public TimeSpan ModeCycleTimeout => TimeSpan.FromSeconds(5);
    }
}
