using System.Collections.Concurrent;
using Conduit.Core.Nodes;
using Conduit.Core.Runs;
using Conduit.Core.Tools;
using Conduit.Core.Workflows;
using Conduit.Engine.Planning;

namespace Conduit.Engine.Execution;

/// <summary>
/// Runs a validated workflow: walks the plan stage by stage, resolves each step's
/// arguments against what earlier steps produced, generates the command, and executes it
/// on a node that has the tool installed.
/// </summary>
public sealed class WorkflowExecutor
{
    private readonly ToolRegistry _tools;
    private readonly IProcessRunner _runner;
    private readonly CommandGenerator _generator = new();
    private readonly OutputExtractor _extractor = new();
    private readonly ExecutionPlanner _planner = new();

    public WorkflowExecutor(ToolRegistry tools, IProcessRunner runner)
    {
        _tools = tools ?? throw new ArgumentNullException(nameof(tools));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    }

    /// <summary>Reads a file produced by a tool. Replaceable so remote nodes can be supported.</summary>
    public Func<string, string?> FileReader { get; init; } = DefaultFileReader;

    public async Task<WorkflowRun> ExecuteAsync(
        ExecutionRequest request,
        IRunObserver? observer = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        observer ??= NullRunObserver.Instance;

        var run = new WorkflowRun
        {
            Id = request.RunId ?? Guid.CreateVersion7(),
            WorkflowId = request.Workflow.Id,
            WorkflowName = request.Workflow.Name,
            DryRun = request.DryRun,
            StartedAt = DateTimeOffset.UtcNow,
            Status = ExecutionStatus.Running,
            Inputs = new Dictionary<string, string>(request.Inputs, StringComparer.OrdinalIgnoreCase)
        };

        await observer.RunStartedAsync(run, cancellationToken).ConfigureAwait(false);

        var plan = _planner.Plan(request.Workflow);
        if (plan.HasCycle)
        {
            run.Status = ExecutionStatus.Failed;
            run.FailureReason =
                "Workflow contains a cycle: " + string.Join(", ", plan.CyclicStepIds.Order(StringComparer.Ordinal));
            run.CompletedAt = DateTimeOffset.UtcNow;
            await observer.RunCompletedAsync(run, cancellationToken).ConfigureAwait(false);
            return run;
        }

        var state = new RunState(request.Workflow, request.Inputs);

        try
        {
            foreach (var stage in plan.Stages)
            {
                if (run.Status == ExecutionStatus.Failed)
                {
                    MarkRemainingSkipped(run, stage, state, "An earlier stage failed.");
                    continue;
                }

                cancellationToken.ThrowIfCancellationRequested();

                // Steps within a stage have no dependency on each other by construction,
                // so they are safe to run together.
                var stageTasks = stage
                    .Select(p => ExecuteStepAsync(run, p, state, request, observer, cancellationToken))
                    .ToList();

                await Task.WhenAll(stageTasks).ConfigureAwait(false);

                if (run.Steps.Any(s => s.Status == ExecutionStatus.Failed
                                       && !IsContinueOnError(request.Workflow, s.StepId)))
                {
                    run.Status = ExecutionStatus.Failed;
                    run.FailureReason ??= "One or more steps failed.";
                }
            }

            if (run.Status != ExecutionStatus.Failed)
            {
                run.Status = ExecutionStatus.Succeeded;
            }
        }
        catch (OperationCanceledException)
        {
            run.Status = ExecutionStatus.Cancelled;
            run.FailureReason = "The run was cancelled.";

            foreach (var s in run.Steps.Where(s => !s.Status.IsTerminal()))
            {
                s.Status = ExecutionStatus.Cancelled;
                s.CompletedAt = DateTimeOffset.UtcNow;
            }
        }

        run.CompletedAt = DateTimeOffset.UtcNow;
        await observer.RunCompletedAsync(run, cancellationToken).ConfigureAwait(false);
        return run;
    }

    private async Task ExecuteStepAsync(
        WorkflowRun run,
        PlannedStep planned,
        RunState state,
        ExecutionRequest request,
        IRunObserver observer,
        CancellationToken ct)
    {
        var step = planned.Step;

        // A preview generates a command for every step, including both sides of a
        // branch. Which branch a real run takes depends on an exit code nobody has yet,
        // so gating a preview on it would hide exactly the commands an author is
        // checking. The Designer says as much next to the output.
        if (!request.DryRun && !ShouldRun(planned, state, out var skipReason))
        {
            var skipped = NewExecution(step, planned.Stage, run.Id);
            skipped.Status = ExecutionStatus.Skipped;
            skipped.SkipReason = skipReason;
            skipped.CompletedAt = DateTimeOffset.UtcNow;
            Record(run, state, skipped);
            await observer.StepCompletedAsync(run, skipped, ct).ConfigureAwait(false);
            return;
        }

        var tool = _tools.Find(step.ToolId);
        if (tool is null)
        {
            await FailStepAsync(run, state, step, planned.Stage,
                $"Tool '{step.ToolId}' is not registered.", observer, ct).ConfigureAwait(false);
            return;
        }

        var node = request.Nodes.FirstOrDefault(n => n.CanRun(step.ToolId));

        // A dry run is a preview of the commands, so it must work before any node has the
        // tool installed: that is exactly when an author wants to check what a workflow
        // would do. Only a real run requires somewhere to run it.
        if (node is null && !request.DryRun)
        {
            await FailStepAsync(run, state, step, planned.Stage,
                $"No available node has '{tool.Name}' installed.", observer, ct).ConfigureAwait(false);
            return;
        }

        // A ForEach step becomes one invocation per item of the referenced collection.
        // In a dry run the collection does not exist yet, so a single representative
        // invocation is generated instead and labelled as such.
        var items = ResolveLoopItems(step, state, request.DryRun);
        var executions = new List<StepExecution>();

        if (items is null)
        {
            executions.Add(NewExecution(step, planned.Stage, run.Id));
        }
        else
        {
            for (var i = 0; i < items.Count; i++)
            {
                var exec = NewExecution(step, planned.Stage, run.Id);
                exec.LoopIndex = i;
                exec.LoopItem = items[i];
                executions.Add(exec);
            }
        }

        var parallelism = step.ForEach?.MaxParallelism ?? 1;
        var completed = new ConcurrentBag<StepExecution>();

        await Parallel.ForEachAsync(
            executions,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, parallelism), CancellationToken = ct },
            async (exec, token) =>
            {
                await RunOneAsync(run, exec, step, tool, node, state, request, observer, token).ConfigureAwait(false);
                completed.Add(exec);
            }).ConfigureAwait(false);

        foreach (var exec in executions)
        {
            Record(run, state, exec);
        }

        CaptureOutputs(step, tool, executions, state);
        state.SetStatus(step.Id, Aggregate(executions));
    }

    private async Task RunOneAsync(
        WorkflowRun run,
        StepExecution exec,
        WorkflowStep step,
        ToolDefinition tool,
        ExecutionNode? node,
        RunState state,
        ExecutionRequest request,
        IRunObserver observer,
        CancellationToken ct)
    {
        exec.NodeName = node?.Name ?? "(unassigned)";
        var application = node?.Application(step.ToolId);
        exec.ApplicationVersion = application?.Version ?? "unknown";

        IReadOnlyDictionary<string, string> values;
        try
        {
            values = ResolveArguments(step, state, exec.LoopItem, request.DryRun);
        }
        catch (BindingException ex)
        {
            exec.Status = ExecutionStatus.Failed;
            exec.Stderr = ex.Message;
            exec.CompletedAt = DateTimeOffset.UtcNow;
            await observer.StepCompletedAsync(run, exec, ct).ConfigureAwait(false);
            return;
        }

        var executablePath = application?.ExecutablePath ?? tool.Executable;

        CommandLine command;
        try
        {
            command = _generator.Generate(tool, executablePath, values);
        }
        catch (InvalidOperationException ex)
        {
            exec.Status = ExecutionStatus.Failed;
            exec.Stderr = ex.Message;
            exec.CompletedAt = DateTimeOffset.UtcNow;
            await observer.StepCompletedAsync(run, exec, ct).ConfigureAwait(false);
            return;
        }

        exec.Executable = command.Executable;
        exec.Arguments = [.. command.Arguments];
        exec.CommandLine = command.ToDisplayString();

        if (request.DryRun)
        {
            // Succeeded, not Skipped: later steps bind against this one's outputs, and a
            // skipped step would stop the rest of the preview from generating at all.
            exec.Status = ExecutionStatus.Succeeded;
            exec.SkipReason = "Dry run: the command was generated but not executed.";
            exec.CompletedAt = DateTimeOffset.UtcNow;
            await observer.StepCompletedAsync(run, exec, ct).ConfigureAwait(false);
            return;
        }

        exec.Status = ExecutionStatus.Running;
        exec.StartedAt = DateTimeOffset.UtcNow;
        await observer.StepStartedAsync(run, exec, ct).ConfigureAwait(false);

        var progress = new Progress<ProcessOutputLine>(line =>
            _ = observer.StepOutputAsync(run, exec, line, ct));

        var attempts = Math.Max(1, step.Retry.MaxAttempts);
        ProcessResult? result = null;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            exec.Attempt = attempt;

            result = await _runner.RunAsync(
                command,
                node?.WorkingDirectory ?? string.Empty,
                TimeSpan.FromSeconds(Math.Max(1, step.TimeoutSeconds)),
                progress,
                ct).ConfigureAwait(false);

            if (IsSuccess(tool, result) || attempt == attempts)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, step.Retry.DelaySeconds)), ct)
                .ConfigureAwait(false);
        }

        exec.ExitCode = result!.ExitCode;
        exec.Stdout = result.Stdout;
        exec.Stderr = result.StartupError is { } startup
            ? string.IsNullOrEmpty(result.Stderr) ? startup : $"{startup}{Environment.NewLine}{result.Stderr}"
            : result.Stderr;
        exec.Status = IsSuccess(tool, result) ? ExecutionStatus.Succeeded : ExecutionStatus.Failed;
        exec.CompletedAt = DateTimeOffset.UtcNow;

        if (result.TimedOut)
        {
            exec.Stderr = $"Timed out after {step.TimeoutSeconds}s and was terminated.{Environment.NewLine}{exec.Stderr}";
        }

        await observer.StepCompletedAsync(run, exec, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// A step runs only when every incoming edge's condition is satisfied by how its
    /// source finished. "All", not "any": a join that fired as soon as one branch
    /// succeeded would start work whose other input is still missing.
    /// </summary>
    private static bool ShouldRun(PlannedStep planned, RunState state, out string skipReason)
    {
        foreach (var edge in planned.Incoming)
        {
            var sourceStatus = state.StatusOf(edge.FromStepId);

            var satisfied = edge.Condition switch
            {
                EdgeCondition.Always => sourceStatus.IsTerminal() && sourceStatus != ExecutionStatus.Skipped,
                EdgeCondition.OnSuccess => sourceStatus == ExecutionStatus.Succeeded,
                EdgeCondition.OnFailure => sourceStatus == ExecutionStatus.Failed,
                _ => false
            };

            if (!satisfied)
            {
                skipReason =
                    $"Upstream step '{edge.FromStepId}' finished as {sourceStatus}, which does not satisfy " +
                    $"this step's '{edge.Condition}' condition.";
                return false;
            }
        }

        skipReason = string.Empty;
        return true;
    }

    private IReadOnlyList<string>? ResolveLoopItems(WorkflowStep step, RunState state, bool dryRun)
    {
        if (step.ForEach is not { } spec)
        {
            return null;
        }

        if (dryRun)
        {
            return [$"<each item of {spec.SourceStepId}.{spec.SourceOutputName}>"];
        }

        return state.GetOutput(spec.SourceStepId, spec.SourceOutputName) ?? [];
    }

    private static IReadOnlyDictionary<string, string> ResolveArguments(
        WorkflowStep step,
        RunState state,
        string? loopItem,
        bool dryRun)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;

        foreach (var (parameter, binding) in step.Arguments)
        {
            values[parameter] = binding switch
            {
                LiteralBinding l => BindingTemplate.Expand(
                    l.Value,
                    state.GetInput,
                    (stepId, output) => state.GetOutput(stepId, output) is { Count: > 0 } v ? v[0] : null,
                    loopItem,
                    now),

                LoopItemBinding => loopItem ?? string.Empty,

                WorkflowInputBinding w =>
                    state.GetInput(w.InputName)
                    ?? (dryRun
                        ? $"<input:{w.InputName}>"
                        : throw new BindingException(
                            $"Parameter '{parameter}' needs workflow input '{w.InputName}', which was not supplied.")),

                StepOutputBinding s => ResolveStepOutput(parameter, s, state, dryRun),

                _ => throw new BindingException($"Parameter '{parameter}' uses an unsupported binding.")
            };
        }

        return values;
    }

    private static string ResolveStepOutput(
        string parameter,
        StepOutputBinding binding,
        RunState state,
        bool dryRun)
    {
        var values = state.GetOutput(binding.StepId, binding.OutputName);

        if (values is { Count: > 0 })
        {
            return values[0];
        }

        if (dryRun)
        {
            return $"<{binding.StepId}.{binding.OutputName}>";
        }

        throw new BindingException(
            $"Parameter '{parameter}' reads '{binding.OutputName}' from step '{binding.StepId}', " +
            "but that step produced no such value.");
    }

    private void CaptureOutputs(
        WorkflowStep step,
        ToolDefinition tool,
        IReadOnlyList<StepExecution> executions,
        RunState state)
    {
        foreach (var output in tool.Outputs)
        {
            var collected = new List<string>();

            foreach (var exec in executions.Where(e => e.Status == ExecutionStatus.Succeeded))
            {
                var parameterLookup = BuildParameterLookup(tool, exec);

                collected.AddRange(_extractor.Extract(
                    output,
                    exec.Stdout,
                    parameterLookup,
                    FileReader));
            }

            state.SetOutput(step.Id, output.Name, collected);
        }
    }

    /// <summary>
    /// Recovers the value a parameter was given by reading it back off the generated
    /// argument vector, so a <see cref="OutputSource.ParameterEcho"/> output reflects
    /// exactly what the process was told rather than what the definition defaulted to.
    /// </summary>
    private static Func<string, string?> BuildParameterLookup(ToolDefinition tool, StepExecution exec)
    {
        return name =>
        {
            var parameter = tool.FindParameter(name);
            if (parameter is null)
            {
                return null;
            }

            var args = exec.Arguments;

            for (var i = 0; i < args.Count; i++)
            {
                switch (tool.ArgumentStyle)
                {
                    case ArgumentStyle.GnuSpaceSeparated
                        when args[i].Equals(parameter.Flag, StringComparison.OrdinalIgnoreCase)
                             && i + 1 < args.Count:
                        return args[i + 1];

                    case ArgumentStyle.GnuEquals
                        when args[i].StartsWith(parameter.Flag + "=", StringComparison.OrdinalIgnoreCase):
                        return args[i][(parameter.Flag.Length + 1)..];

                    case ArgumentStyle.WindowsColon
                        when args[i].StartsWith(parameter.Flag + ":", StringComparison.OrdinalIgnoreCase):
                        return args[i][(parameter.Flag.Length + 1)..];
                }
            }

            return parameter.Default;
        };
    }

    /// <summary>
    /// Whether the process counts as having succeeded, according to the tool's own
    /// definition of a successful exit code. A startup failure or a timeout is never a
    /// success regardless of what code was reported.
    /// </summary>
    private static bool IsSuccess(ToolDefinition tool, ProcessResult result) =>
        result.StartupError is null && !result.TimedOut && tool.IsSuccessExitCode(result.ExitCode);

    private static ExecutionStatus Aggregate(IReadOnlyList<StepExecution> executions)
    {
        if (executions.Count == 0)
        {
            return ExecutionStatus.Skipped;
        }

        if (executions.Any(e => e.Status == ExecutionStatus.Failed))
        {
            return ExecutionStatus.Failed;
        }

        if (executions.All(e => e.Status == ExecutionStatus.Skipped))
        {
            return ExecutionStatus.Skipped;
        }

        return ExecutionStatus.Succeeded;
    }

    private static bool IsContinueOnError(WorkflowDefinition workflow, string stepId) =>
        workflow.FindStep(stepId)?.ContinueOnError ?? false;

    private static void MarkRemainingSkipped(
        WorkflowRun run,
        IEnumerable<PlannedStep> stage,
        RunState state,
        string reason)
    {
        foreach (var planned in stage)
        {
            var exec = NewExecution(planned.Step, planned.Stage, run.Id);
            exec.Status = ExecutionStatus.Skipped;
            exec.SkipReason = reason;
            exec.CompletedAt = DateTimeOffset.UtcNow;
            Record(run, state, exec);
        }
    }

    private async Task FailStepAsync(
        WorkflowRun run,
        RunState state,
        WorkflowStep step,
        int stage,
        string message,
        IRunObserver observer,
        CancellationToken ct)
    {
        var exec = NewExecution(step, stage, run.Id);
        exec.Status = ExecutionStatus.Failed;
        exec.Stderr = message;
        exec.CompletedAt = DateTimeOffset.UtcNow;
        Record(run, state, exec);
        await observer.StepCompletedAsync(run, exec, ct).ConfigureAwait(false);
    }

    private static StepExecution NewExecution(WorkflowStep step, int stage, Guid runId) => new()
    {
        RunId = runId,
        StepId = step.Id,
        StepName = step.Name,
        ToolId = step.ToolId,
        Stage = stage
    };

    private static void Record(WorkflowRun run, RunState state, StepExecution exec)
    {
        lock (run)
        {
            run.Steps.Add(exec);
        }
        state.SetStatus(exec.StepId, exec.Status);
    }

    private static string? DefaultFileReader(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>Raised when a step's arguments cannot be resolved from run state.</summary>
public sealed class BindingException(string message) : Exception(message);
