# Conduit

## What it is

A visual workflow orchestrator for digital-forensics command-line tooling. An
examiner draws a workflow on a canvas; Conduit compiles that graph into the
actual command lines, runs them in dependency order across registered worker
nodes, and records exactly what was issued, where, and by which build of each
tool.

The unique mechanism: **command generation is a pure function**, so the commands
shown by *Preview commands* in the designer are produced by the same code path
that executes them. An examiner approving a run is looking at what will really
be issued, not at a separate preview that can drift.

## Who uses it

Digital forensic examiners and lab technicians. They work in a lab, usually at
a desk with two monitors, for long sessions. Many are not programmers: the
point of the product is that they can compose a tool pipeline without writing
batch scripts. Their output is evidence that may be challenged in court, so
the record of what ran matters as much as the result.

## The tasks

1. **Start a run** against an evidence source and watch it.
2. **Compose or amend a workflow** on the canvas, and check what it will issue
   before committing to it.
3. **Read a finished run**: which step ran, on what node, with which tool
   version, what it printed, what failed and what was skipped because of it.
4. **Keep the registry straight**: cases, worker nodes, installed tool versions.

## Facts that constrain the design

- **Exit codes are results, not just failures.** `conduit-triage scan` exits 1
  when it *finds* an extension mismatch. Tools declare their own success exit
  codes; the UI must not read every non-zero code as a failure.
- **A skipped step is information.** When a step is skipped the run records why
  ("Upstream step 'verify' finished as Failed, which does not satisfy this
  step's 'OnSuccess' condition"). That reason is as important as a result.
- **Runs are a dependency graph, not a list.** Steps are levelled into stages;
  steps within a stage run in parallel. Fan-out is real: one scan can spawn
  seven parallel identifications.
- **Edges carry conditions**: OnSuccess, OnFailure, Always. A workflow has
  branches, so a run is not a straight line.
- **Live output streams.** A running step pushes stdout/stderr over SignalR as
  it is produced.
- **Validation is data, not exceptions.** 16 rules, each with a code
  (CND001–CND016), reported as a list the UI can point at a node with.

## Scope and honesty

A three-day portfolio project. It has never been used on real evidence. The
Magnet AXIOM Process tool entry is registered with zero invented parameters,
because its CLI surface is not public. Branching and fan-out are this
project's own design, not a description of any shipped product.

## Technical constraints

Blazor Web App on .NET 10, `InteractiveServer` render mode over a SignalR
circuit. No build step for CSS: a single hand-written `wwwroot/app.css`.
No JS framework. Icons are authored inline SVG in `Shared/Icon.razor`.
The canvas is authored SVG, not a library.
