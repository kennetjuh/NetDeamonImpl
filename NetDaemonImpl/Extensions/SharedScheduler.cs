namespace NetDaemonImpl.Extensions;

/// <summary>
/// Scheduler for singleton modules. NetDaemon's own IScheduler is scoped per app, so singletons
/// get this one as a keyed service. Like NetDaemon's scheduler, it logs errors in scheduled
/// actions instead of crashing the process.
/// </summary>
public static class SharedScheduler
{
    public const string Key = "shared";

    public static IScheduler Create(IScheduler inner, ILogger logger)
    {
        return inner.Catch<Exception>(ex =>
        {
            logger.LogError(ex, "Error in scheduled task");
            return true;
        });
    }
}
