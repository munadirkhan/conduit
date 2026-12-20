# Conduit

**Workflow orchestration for forensic command-line tools.**

An examiner draws a workflow on a canvas. Conduit generates the actual command lines,
runs them in dependency order across registered worker machines, and records exactly
what was issued, where, and by which build of each tool.

It wraps command-line tools rather than reimplementing them, and ships with its own
CLI — `conduit-triage` — as the tool it drives.

![Workflow designer](docs/images/designer.jpg)

**[Watch the 75-second demo →](docs/conduit-demo.mp4)** — building a run, watching it
execute live, reading the score, and previewing the generated commands.

---

## Why this exists

A forensic lab runs several vendor CLIs against every exhibit: acquire, hash, verify,
process, report. Stitched together by hand that becomes a pile of batch files — brittle
argument strings, no record of what actually ran, and nothing reusable from one case to
the next. When a result is challenged months later, "we think it ran with these flags"
is not an answer.

Conduit makes the pipeline itself the artifact. The workflow is a saved, versioned
document. Every run records the exact `argv` issued, the machine it ran on, the tool
version installed on that machine, the exit code, and the captured output.

---

## What it does

**Visual workflow design.** Drag tools from a palette onto a canvas, connect outputs to
inputs, and bind each argument to a literal, a workflow input, an upstream step's output,
or the current loop item.

**Command generation.** The generator turns a tool definition plus bound values into a
concrete command line. It handles three argument conventions — `--flag value`,
`--flag=value`, and `/flag:value` — plus positional arguments and raw pass-through for
tools whose flags are not published.

**Preview before you run.** The designer renders the commands a run would issue.

![Command preview](docs/images/command-preview.jpg)

Those commands come from *the same pure function the executor calls*. There is no second
code path, so the preview cannot drift from what actually executes. An operator approving
a run is looking at the real thing.

**Dependency-ordered execution.** Steps are topologically sorted into stages; everything
in a stage runs in parallel. Edges carry conditions (`OnSuccess`, `OnFailure`, `Always`),
so a workflow can route to an exception report when hash verification fails instead of
simply stopping.

**Fan-out.** A step can iterate over a collection produced by an earlier step — scan a
folder, then run a separate identification against every file it found, bounded by a
configured parallelism.

![Fan-out](docs/images/fan-out.jpg)

**Live monitoring and an audit trail.** Runs stream to the browser as they execute.

![Run detail](docs/images/run-detail.jpg)

**REST API.** Everything the UI does is available over HTTP, documented with OpenAPI at
`/api-docs`.

![Dashboard](docs/images/dashboard.jpg)

---

## Running it

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
git clone https://github.com/munadirkhan/conduit.git
cd conduit
dotnet run --project src/Conduit.Server
```

Open <http://localhost:5244>. The database is created on first start, a local node is
registered pointing at the `conduit-triage` build, and three sample workflows are seeded.

To try it against real files, point the `evidencePath` input at any folder and press
**Run**. `sample-evidence/` in this repository contains a prepared exhibit including two
executables renamed to `.jpg` and `.zip`.

Run the tests with:

```
dotnet test
```

---

## The bundled CLI

`conduit-triage` is a file-triage tool written for Conduit to drive. It has four verbs:

| Verb | What it does |
|---|---|
| `scan` | Walks a folder, streams a SHA-256 of every file, identifies each file's real type from its magic bytes, and writes a JSON manifest |
| `identify` | Identifies a single file |
| `verify` | Re-hashes everything in a manifest and reports mismatches, missing files and unreadable files |
| `report` | Renders a manifest as Markdown or CSV |

It detects 48 signatures, including formats that matter in forensics — EVTX, LNK,
Prefetch, registry hives, E01 and VHDX. Detection carries a confidence level, and the
extension-mismatch rule is deliberately conservative: an unknown type is never a
mismatch, and every type carries a *set* of legitimate extensions, because a false
positive sends an examiner chasing a file that is exactly what it says it is.

Hashing is constant-memory — a 2 GiB file hashes in a 64 KiB buffer — and a file locked
by another process is recorded as an error without aborting the scan.

### Exit codes are results, not just failures

`scan` returns 1 when it *finds* an extension mismatch. That is a finding, not a
malfunction. A tool definition therefore declares which exit codes count as success:

```csharp
SuccessExitCodes = [0, 1],
```

Without this the orchestrator would abandon the workflow at exactly the moment the scan
found what it was looking for. `verify` keeps the default of `[0]`, so a hash mismatch
*is* a failure and drives the `OnFailure` branch.

---

## Architecture

Six projects:

| Project | Role |
|---|---|
| `Conduit.Core` | Domain model and contracts. No I/O, no process handling |
| `Conduit.Engine` | Planner, validator, command generator, executor |
| `Conduit.Data` | EF Core model, SQLite provider, migrations |
| `Conduit.Server` | Blazor Web App + REST API |
| `Conduit.Triage` | The `conduit-triage` CLI |
| `Conduit.Engine.Tests` | 133 xUnit tests over the engine |

`docs/ARCHITECTURE.md` goes through the design in detail.

Two decisions worth stating up front:

**Command generation is a pure function.** It takes a tool definition and a dictionary of
values and returns a `CommandLine`. No file system, no clock, no process. That is what
makes the preview trustworthy and the behaviour testable.

**Planning is total.** `ExecutionPlanner.Plan` never throws — it reports cycles and
duplicate step ids as data. A broken graph has to be drawable, because that is precisely
when an author needs to see it. A validator bug was found during development where a
duplicate step id crashed the planner instead of surfacing as a red node; the test that
caught it is still in the suite.

---

## Scope and honesty

This was built as a portfolio project over three days. It is not production software and
has never been used on real evidence.

**Magnet RESPONSE** is registered using flags transcribed from Magnet's own publicly
published CLI documentation, with the source URL recorded in the tool definition.

**Magnet AXIOM Process** is registered as an *undocumented pass-through* with zero
parameters, because Magnet does not publish its command-line flags. Conduit passes raw
arguments through unchecked and says so in the UI. Inventing plausible-looking flags
would have made the tool catalogue look more complete and would have been wrong — a
wrong flag is only discovered on the node, at the point where the examiner has already
committed.

**Conditional branching and loop fan-out are this project's own design.** They are not a
reproduction of any vendor's feature set.

Nothing here is based on any non-public information about any company's software.

---

## Tech

.NET 10 · C# 14 · ASP.NET Core · Blazor Server · Entity Framework Core 10 · SQLite ·
xUnit · Serilog · Swashbuckle

Built by [Munadir Khan](https://github.com/munadirkhan).
