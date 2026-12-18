namespace Conduit.Core.Runs;

public enum ExecutionStatus
{
    Pending,
    Running,
    Succeeded,
    Failed,

    /// <summary>An upstream condition was not met, so the step was never attempted.</summary>
    Skipped,

    Cancelled
}

public static class ExecutionStatusExtensions
{
    public static bool IsTerminal(this ExecutionStatus status) =>
        status is ExecutionStatus.Succeeded or ExecutionStatus.Failed
               or ExecutionStatus.Skipped or ExecutionStatus.Cancelled;
}
