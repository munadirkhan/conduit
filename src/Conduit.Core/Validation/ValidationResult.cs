namespace Conduit.Core.Validation;

public enum ValidationSeverity
{
    Warning,
    Error
}

/// <summary>
/// A single problem found in a workflow definition. Codes are stable so the UI can link
/// a message to the node that caused it.
/// </summary>
public sealed record ValidationIssue
{
    public required string Code { get; init; }
    public required string Message { get; init; }
    public ValidationSeverity Severity { get; init; } = ValidationSeverity.Error;

    /// <summary>The step the issue belongs to, when it can be attributed to one.</summary>
    public string? StepId { get; init; }

    public override string ToString() =>
        StepId is null ? $"{Code}: {Message}" : $"{Code} [{StepId}]: {Message}";
}

public sealed record ValidationResult
{
    public IReadOnlyList<ValidationIssue> Issues { get; init; } = [];

    public bool IsValid => !Issues.Any(i => i.Severity == ValidationSeverity.Error);

    public IEnumerable<ValidationIssue> Errors =>
        Issues.Where(i => i.Severity == ValidationSeverity.Error);

    public IEnumerable<ValidationIssue> Warnings =>
        Issues.Where(i => i.Severity == ValidationSeverity.Warning);

    public static ValidationResult Success() => new();

    public static ValidationResult FromIssues(IEnumerable<ValidationIssue> issues) =>
        new() { Issues = issues.ToList() };
}
