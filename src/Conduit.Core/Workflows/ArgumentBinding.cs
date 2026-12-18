using System.Text.Json.Serialization;

namespace Conduit.Core.Workflows;

/// <summary>
/// The value supplied to a tool parameter. Bindings are resolved at execution time:
/// a literal resolves to itself, while the others are late-bound against run state.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(LiteralBinding), "literal")]
[JsonDerivedType(typeof(StepOutputBinding), "stepOutput")]
[JsonDerivedType(typeof(LoopItemBinding), "loopItem")]
[JsonDerivedType(typeof(WorkflowInputBinding), "input")]
public abstract record ArgumentBinding;

/// <summary>A constant written straight onto the command line.</summary>
public sealed record LiteralBinding(string Value) : ArgumentBinding;

/// <summary>The value of a named output of an upstream step.</summary>
public sealed record StepOutputBinding(string StepId, string OutputName) : ArgumentBinding;

/// <summary>
/// The current item of the enclosing ForEach. Only valid on a step that declares
/// <see cref="WorkflowStep.ForEach"/>.
/// </summary>
public sealed record LoopItemBinding : ArgumentBinding;

/// <summary>A value supplied when the run is started.</summary>
public sealed record WorkflowInputBinding(string InputName) : ArgumentBinding;
