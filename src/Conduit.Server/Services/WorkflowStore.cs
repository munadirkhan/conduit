using System.Text.Json;
using Conduit.Core.Workflows;
using Conduit.Data;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Server.Services;

/// <summary>Reads and writes workflow definitions, handling the JSON round trip.</summary>
public sealed class WorkflowStore(ConduitDbContext db)
{
    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        // Enum names rather than ordinals, so a stored definition stays readable and
        // survives a member being inserted into an enum. The converter still accepts
        // numbers on read, so definitions written before this change still load.
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public async Task<IReadOnlyList<StoredWorkflow>> ListAsync(CancellationToken ct = default) =>
        await db.Workflows.AsNoTracking().OrderBy(w => w.Name).ToListAsync(ct);

    public async Task<WorkflowDefinition?> GetAsync(string id, CancellationToken ct = default)
    {
        var stored = await db.Workflows.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct);
        return stored is null ? null : Deserialize(stored);
    }

    public async Task<StoredWorkflow?> GetStoredAsync(string id, CancellationToken ct = default) =>
        await db.Workflows.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct);

    public async Task SaveAsync(WorkflowDefinition definition, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(definition, SerializerOptions);
        var existing = await db.Workflows.FirstOrDefaultAsync(w => w.Id == definition.Id, ct);

        if (existing is null)
        {
            db.Workflows.Add(new StoredWorkflow
            {
                Id = definition.Id,
                Name = definition.Name,
                Description = definition.Description,
                DefinitionJson = json
            });
        }
        else
        {
            existing.Name = definition.Name;
            existing.Description = definition.Description;
            existing.DefinitionJson = json;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
            existing.Revision++;
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken ct = default)
    {
        var deleted = await db.Workflows.Where(w => w.Id == id).ExecuteDeleteAsync(ct);
        return deleted > 0;
    }

    public static WorkflowDefinition Deserialize(StoredWorkflow stored) =>
        JsonSerializer.Deserialize<WorkflowDefinition>(stored.DefinitionJson, SerializerOptions)
        ?? throw new InvalidOperationException(
            $"Workflow '{stored.Id}' is stored but could not be deserialised. The record may predate a schema change.");
}
