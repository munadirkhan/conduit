using Conduit.Core.Workflows;

namespace Conduit.Data;

/// <summary>
/// A saved workflow definition.
/// </summary>
/// <remarks>
/// The graph is persisted as a JSON document rather than shredded into step and edge
/// tables. A definition is read and written whole, is versioned whole, and has no
/// queries run against its interior, so normalising it would buy nothing and would make
/// adding a field to a step a schema migration.
/// </remarks>
public sealed class StoredWorkflow
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>The serialised <see cref="WorkflowDefinition"/>.</summary>
    public required string DefinitionJson { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Incremented on every save, so a run can record which revision it used.</summary>
    public int Revision { get; set; } = 1;
}
