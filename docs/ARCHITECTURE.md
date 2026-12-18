# Architecture

How Conduit is put together, and why each significant decision went the way it did.

---

## 1. The problem

A forensic examination of a single exhibit runs several command-line tools in sequence:
acquire an image, hash it, verify the hash survived the transfer, process it, render a
report. Different vendors, different argument conventions, different exit-code meanings.

Labs automate this with batch files. That works until it does not:

- Argument strings are assembled by hand, so a typo is discovered on the node, after the
  examiner has already committed to the run.
- Nothing records what actually executed. Months later, "it was run with the standard
  settings" is the best anyone can offer.
- A pipeline built for one case is not reusable for the next without editing a script.
- A tool installed at different versions on two lab machines produces results that are
  hard to compare, and nothing records which machine ran what.

Conduit makes the pipeline itself a first-class, versioned artifact, and makes every run
reconstructable from its own record.

---

## 2. Project layout

| Project | Depends on | Role |
|---|---|---|
| `Conduit.Core` | — | Domain model and contracts |
| `Conduit.Engine` | Core | Planner, validator, command generator, executor |
| `Conduit.Data` | Core | EF Core model, SQLite provider, migrations |
| `Conduit.Server` | Core, Engine, Data | Blazor Web App + REST API |
| `Conduit.Triage` | — | The `conduit-triage` CLI |
| `Conduit.Engine.Tests` | Core, Engine | 133 xUnit tests |

`Conduit.Core` deliberately contains no code that touches a process, the file system or
the clock. It is types and rules. That constraint is what lets the engine be tested
without a process runner and lets the planner be exercised against workflows that could
never run.

`Conduit.Triage` references nothing. It is a standalone executable that happens to ship
in the same solution — it knows nothing about Conduit, exactly as a third-party tool
would not. If the orchestrator could reach into it, the demo would prove nothing.

---

## 3. Describing a tool

The whole design rests on one idea: an executable is described *declaratively*, and a
generic generator turns that description plus bound values into a command line.

```csharp
public sealed record ToolDefinition
{
    public required string Id { get; init; }
    public required string Executable { get; init; }
    public string? Verb { get; init; }
    public ArgumentStyle ArgumentStyle { get; init; }
    public bool ArgumentsUndocumented { get; init; }
    public IReadOnlyList<ToolParameter> Parameters { get; init; } = [];
    public IReadOnlyList<ToolOutput> Outputs { get; init; } = [];
    public IReadOnlyList<int> SuccessExitCodes { get; init; } = [0];
}
```

Three argument conventions are supported, because real forensic tools use all three:

| `ArgumentStyle` | Renders as | Seen in |
|---|---|---|
| `GnuSpaceSeparated` | `--output C:\out` | most cross-platform tools |
| `GnuEquals` | `--output=C:\out` | tools built on GNU-style parsers |
| `WindowsColon` | `/output:C:\out` | Windows-native utilities |

A parameter is an `Option` (flag plus value), a `Switch` (flag alone, emitted only when
true), or `Positional` (no flag, ordered by `Position`).

### Outputs

A step is only useful if a later step can consume what it produced. `ToolOutput` says
where a value comes from:

| `OutputSource` | Meaning |
|---|---|
| `StdoutJson` | parse stdout as JSON and walk a dotted path |
| `StdoutText` | the whole of stdout, trimmed |
| `JsonFile` | read the file a named parameter pointed at, then walk a path |
| `ParameterEcho` | the value that was passed to a named parameter |

`ParameterEcho` is the one that is easy to miss and does the most work. When
`conduit-triage scan --out C:\case\manifest.json` runs, the manifest path is already
known — it was in the command. Echoing it back as an output means the next step can bind
to `scan.manifest` without the scan having to print anything. The executor reads the
value back off the generated `argv`, so the echo cannot disagree with what was issued.

---

## 4. Command generation

`CommandGenerator.Generate` is a pure function. It takes a tool definition, an executable
path and a dictionary of values, and returns a `CommandLine`. No file system, no clock,
no process, no logging.

Order of emission:

1. the verb, if the tool has one (`scan`, `verify`)
2. options and switches, in declaration order
3. positionals, ordered by `Position`
4. `__rawArguments` pass-through, split on whitespace while respecting quotes

A required parameter with no bound value and no default throws
`InvalidOperationException`. That is not expected to reach a user: `WorkflowValidator`
reports the same condition as `CND007` first. The throw is the backstop for a caller that
skipped validation.

**This purity is the single most important decision in the codebase.** The designer's
"Preview commands" button and the executor call the same function. There is no separate
preview path that can drift. An operator approving a run is looking at the command that
will actually be issued, not at a reconstruction of it.

### Windows quoting

`CommandLine` holds the executable and a `IReadOnlyList<string>` of arguments. The real
launch uses `ProcessStartInfo.ArgumentList`, which hands each argument to Windows
separately and never round-trips through a string — so the usual quoting bugs cannot
occur at launch time.

`ToDisplayString()` exists only for humans and logs, and implements the Windows CRT
rules: backslashes are doubled only when they precede a quote, and an argument with no
separator and no quote is emitted verbatim. That second rule matters more than it looks:
`C:\evidence\` must render as `C:\evidence\`, not `"C:\evidence\\"`.

The implementation is verified by round-tripping through an independent CRT `argv` parser
written for the test suite (`tests/Conduit.Engine.Tests/Fixtures/WindowsCommandLineParser.cs`)
over a set of deliberately nasty arguments. The renderer is proven correct rather than
merely self-consistent — a test that checked the renderer against itself would pass with
both halves wrong.

---

## 5. Planning

`ExecutionPlanner.Plan` topologically sorts the graph with Kahn's algorithm, levelled:

```csharp
stage[next] = Math.Max(stage[next], stage[current] + 1);
```

Taking the maximum rather than the first assignment means a step waits for its *slowest*
dependency, not its first. Everything sharing a stage number has no dependency on
anything else in that stage and can run in parallel.

The planner also computes each step's transitive ancestors in a single pass over the
topological order, which the validator uses to reject a binding that reads from a step
that may not have run yet.

### Planning is total

`Plan` never throws. A cycle is reported as data — `HasCycle` and `CyclicStepIds` — and
duplicate step ids are resolved first-wins rather than crashing the dictionary build.

This is a contract, not an accident. The designer calls the planner on every edit,
including while the graph is halfway through being rewired and is temporarily nonsense.
A planner that threw would show an exception dialog at exactly the moment the author
needs to see a red node.

A bug of precisely this shape was found during development: `WorkflowValidator` correctly
detected a duplicate step id, added `CND001`, and then called the planner, whose
`ToDictionary` threw on the duplicate key before the issue could be returned. The test
that caught it is still in the suite.

---

## 6. Validation

| Code | Severity | Meaning |
|---|---|---|
| CND001 | error | Duplicate step id |
| CND002 | error | Edge references a step that does not exist |
| CND003 | error | Step connected to itself |
| CND004 | error | Cycle in the graph |
| CND005 | error | Step uses an unregistered tool |
| CND006 | error | Argument bound to a parameter the tool does not have |
| CND007 | error | Required parameter not supplied |
| CND008 | error | Binding reads from a step or output that does not exist |
| CND009 | error | Binding reads from a step that is not an ancestor |
| CND010 | error | Loop-item binding on a step with no `ForEach` |
| CND011 | error | Binding reads an input the workflow does not declare |
| CND012 | warning | Step is not connected to anything |
| CND013 | warning | Tool's arguments are undocumented and passed through unchecked |
| CND014 | error | `ForEach` iterates over a step or output that does not exist |
| CND015 | error | `ForEach` iterates over a scalar output |
| CND016 | error | `ForEach` parallelism below 1 |

CND009 is worth dwelling on. Binding to a step that is not an ancestor is not a style
problem — the two steps may be in the same stage and running concurrently, so the value
may not exist when it is read. Rejecting it at design time turns a race into a red node.

CND013 is a warning rather than an error on purpose. A tool whose flags the vendor does
not publish is still worth driving; the author simply needs to know that Conduit cannot
check the arguments and a mistake will only surface on the node.

---

## 7. Execution

`WorkflowExecutor` walks the plan stage by stage. Within a stage, steps run under
`Parallel.ForEachAsync`. Within a `ForEach` step, items fan out under a second
`Parallel.ForEachAsync` bounded by `MaxParallelism`.

### Edge conditions

Every incoming edge's condition must be satisfied for a step to run — not any. A step
with two upstreams both marked `OnSuccess` runs only if both succeeded. The alternative
would make a merge point fire on partial results, which in a forensic pipeline means
reporting on evidence that was never verified.

A step that does not run is recorded as `Skipped` with the reason spelled out:

```
Upstream step 'verify' finished as Failed, which does not satisfy this step's
'OnSuccess' condition.
```

A skipped step with no explanation is indistinguishable from a bug.

### Exit codes are per tool

```csharp
private static bool IsSuccess(ToolDefinition tool, ProcessResult result) =>
    result.StartupError is null && !result.TimedOut && tool.IsSuccessExitCode(result.ExitCode);
```

`conduit-triage scan` returns 1 when it *finds* an extension mismatch — a result, not a
malfunction — so its definition declares `SuccessExitCodes = [0, 1]`. Treating every
non-zero code as failure would abandon the workflow at the moment the scan found what it
was looking for.

`verify` keeps the default `[0]`, so a hash mismatch genuinely is a failure and drives
the `OnFailure` branch to an exception report. The distinction is the tool's to declare,
not the orchestrator's to guess.

A startup failure or a timeout is never a success regardless of the reported code.

### Dry runs

In a dry run the executor generates every command and executes none. Two deliberate
differences from a real run:

- Edge-condition gating is skipped, so **both sides of a branch are generated**. Which
  branch a real run takes depends on an exit code that does not exist yet; gating the
  preview on it would hide exactly the commands the author is checking.
- A dry-run step is recorded as `Succeeded` rather than `Skipped`, so downstream steps
  can resolve their bindings and generate too.

The designer states both of these next to the output rather than leaving the reader to
infer them.

---

## 8. Running a process

`ProcessRunner` is the only place in the codebase that starts a process.

- **`ArgumentList`, never a joined string.** Arguments reach Windows as discrete values,
  so a path containing a space or a quote cannot be re-split into something else.
- **stdout and stderr are read concurrently, asynchronously.** Reading one to completion
  before the other deadlocks the moment the child fills the other pipe's buffer — a bug
  that only appears under load, which is the worst time to find it.
- **Captured output is capped** at 256K characters per stream. A chatty tool on a large exhibit
  can emit far more than anyone will read, and an orchestrator that buffers all of it in
  memory falls over on the run that matters.
- **Timeouts use a linked `CancellationTokenSource`** and kill with
  `entireProcessTree: true`. A forensic tool that spawns children and is killed by its
  handle alone leaves those children holding file locks on evidence.
- **A missing executable is a `StartupError`**, distinct from a non-zero exit. "The tool
  is not installed on this node" and "the tool ran and failed" need different responses.

---

## 9. Persistence

Workflow definitions are stored as JSON documents in a single column. Run telemetry is
relational.

The split is intentional. A definition is read and written whole, is versioned, and its
shape changes as the product does — shredding it across tables buys nothing and makes
every schema change a migration. Run telemetry is queried by status, by date, by step,
and benefits from being rows.

### Timestamps are UTC ticks

SQLite has no date type. EF Core refuses to translate `ORDER BY` over a `DateTimeOffset`
because its default TEXT form embeds the offset, so two instants written from different
offsets would sort by local wall-clock reading rather than by when they actually
happened. This surfaced as a 500 on the runs list.

```csharp
public sealed class UtcTicksConverter() : ValueConverter<DateTimeOffset, long>(
    offset => offset.UtcTicks,
    ticks => new DateTimeOffset(ticks, TimeSpan.Zero));
```

Applied through `ConfigureConventions` so every timestamp in the model is covered,
including the nullable ones, rather than property by property where one can be forgotten.
Ticks sort correctly, index properly, and cost less per row. Everything Conduit records
is an instant rather than a local time, so normalising to UTC loses nothing an examiner
needs.

### Value comparers

`WorkflowRun.Inputs` is a dictionary persisted through a JSON value converter. It also
carries an explicit `ValueComparer`. Without one, EF compares the converted property by
reference, decides an in-place mutation changed nothing, and silently drops the write.

---

## 10. Queue and live updates

A run is not executed on the request thread.

1. `RunService.StartAsync` publishes a placeholder run and writes a `QueuedRun` into a
   bounded `Channel` (capacity 256). Publishing before queueing means a client that
   follows the returned id cannot race the worker and get a 404.
2. `RunWorker`, a `BackgroundService`, drains the channel and executes one run at a time.
   It catches every non-cancellation exception, because a single malformed workflow must
   not stop the queue from draining.
3. `RunBroadcaster`, a singleton, raises `RunChanged`, `StepChanged` and `OutputReceived`
   as the executor reports progress. Blazor components subscribe and call
   `InvokeAsync(StateHasChanged)`.

Components **must** unsubscribe in `Dispose`. The broadcaster is a singleton, so a
handler left attached keeps the component — and the entire circuit behind it — alive for
the lifetime of the process. This is noted in the broadcaster's own XML documentation
because it is the kind of leak that never shows up in a demo and always shows up in
production.

---

## 11. Testing

133 tests over the engine, covering:

- **Command generation** — all three argument styles, switches, positional ordering,
  defaults, raw pass-through, and the required-parameter failure.
- **Windows quoting** — round-tripped through an independent CRT `argv` parser over
  spaces, embedded quotes, trailing backslashes and empty arguments.
- **Planning** — stage assignment, diamond graphs, duplicate edges not inflating
  indegree, dangling edges ignored, cycle detection, ancestor computation.
- **Validation** — each issue code, including the duplicate-step-id case that used to
  crash the planner.
- **Output extraction** — dotted-path walking, projection across arrays, malformed JSON
  returning empty rather than throwing.

The engine is testable without a process runner because `IProcessRunner` is an interface
and nothing in `Conduit.Core` touches the operating system.

---

## 12. Trade-offs

**Blazor Server over React.** React would be closer to a typical modern web stack. Blazor
keeps the entire project in C#, which is the point of the exercise; it gives live run
updates over a connection that already exists rather than a second real-time transport;
and it was the lowest-risk path to something working within the time available. The REST
API is stack-agnostic and fully documented, so a React front end would be a swap, not a
rewrite.

**One host serving both the API and the UI.** A real deployment would separate them. For
a demo, `dotnet run` and one URL is worth more than architectural purity, and the
separation is a hosting change rather than a code change.

**SQLite.** Zero setup, and the EF model uses no provider-specific features beyond the
tick converter, which is itself provider-agnostic. Pointing it at PostgreSQL is a
connection string and a regenerated migration.

**Node drag handled in C#.** The canvas rect is read once per drag through JS interop,
then every pointer move is computed server-side. Over localhost this is imperceptible.
Over a high-latency link it would need to move client-side. It is the right call for what
this is and the wrong call for a product, which is worth saying out loud rather than
discovering later.

---

## 13. Scope

Built as a portfolio project over three days. It is not production software and has never
been used on real evidence.

The tool catalogue contains two third-party definitions. **Magnet RESPONSE** is
transcribed from Magnet's own publicly published CLI documentation, with the source URL
recorded in the definition. **Magnet AXIOM Process** is registered as an undocumented
pass-through with zero parameters, because Magnet does not publish its flags — Conduit
passes raw arguments through unchecked and says so in the UI.

Inventing plausible flags would have made the catalogue look more complete and would have
been wrong. A wrong flag is only discovered on the node, after the examiner has committed
to the run.

Conditional branching and loop fan-out are this project's own design, not a reproduction
of any vendor's feature set. Nothing here is based on any non-public information about
any company's software.
