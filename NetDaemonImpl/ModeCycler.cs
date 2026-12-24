namespace NetDaemonImpl
{
    public class ModeCycler
    {
        private readonly TimeSpan timeout;
        private readonly Action[] Actions;
        private int mode = -1;
        private readonly IScheduler scheduler;
        private DateTimeOffset lastCycleTime;

        public ModeCycler(IScheduler scheduler, TimeSpan timeout, params Action[] actions)
        {
            this.scheduler = scheduler;
            this.timeout = timeout;
            Actions = actions;
            lastCycleTime = scheduler.Now;
        }

        public void Cycle()
        {
            if (scheduler.Now - lastCycleTime > timeout)
            {
                mode = -1;
            }
            mode++;
            if (mode > Actions.Length - 1)
            {
                mode = 0;
            }
            Actions[mode]();
            lastCycleTime = scheduler.Now;
        }
    }
}
