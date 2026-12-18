using System.Text.Json;
using Conduit.Core.Cases;
using Conduit.Core.Nodes;
using Conduit.Core.Runs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Conduit.Data;

public sealed class ConduitDbContext(DbContextOptions<ConduitDbContext> options) : DbContext(options)
{
    public DbSet<StoredWorkflow> Workflows => Set<StoredWorkflow>();
    public DbSet<WorkflowRun> Runs => Set<WorkflowRun>();
    public DbSet<StepExecution> StepExecutions => Set<StepExecution>();
    public DbSet<Case> Cases => Set<Case>();
    public DbSet<EvidenceSource> EvidenceSources => Set<EvidenceSource>();
    public DbSet<ExecutionNode> Nodes => Set<ExecutionNode>();
    public DbSet<RegisteredApplication> Applications => Set<RegisteredApplication>();

    /// <summary>
    /// Applies the UTC-ticks conversion to every timestamp in the model, including the
    /// nullable ones, so no individual property can be forgotten.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<StoredWorkflow>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.DefinitionJson).IsRequired();
            e.HasIndex(x => x.Name);
        });

        b.Entity<WorkflowRun>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.WorkflowId).HasMaxLength(100).IsRequired();
            e.Property(x => x.WorkflowName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

            // Run inputs are an opaque bag supplied by the operator; nothing queries
            // inside them, so they travel as a single JSON column.
            e.Property(x => x.Inputs)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => JsonSerializer.Deserialize<Dictionary<string, string>>(v, JsonOptions)
                         ?? new Dictionary<string, string>())
                .Metadata.SetValueComparer(DictionaryComparer);

            e.HasMany(x => x.Steps)
                .WithOne()
                .HasForeignKey(x => x.RunId)
                .OnDelete(DeleteBehavior.Cascade);

            // Run history is read newest-first on every page that shows it.
            e.HasIndex(x => x.QueuedAt).IsDescending();
            e.Ignore(x => x.Duration);
        });

        b.Entity<StepExecution>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.StepId).HasMaxLength(100).IsRequired();
            e.Property(x => x.StepName).HasMaxLength(200).IsRequired();
            e.Property(x => x.ToolId).HasMaxLength(100).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.NodeName).HasMaxLength(200);
            e.Property(x => x.ApplicationVersion).HasMaxLength(100);

            // EF Core maps a primitive collection to a JSON array natively.
            e.PrimitiveCollection(x => x.Arguments);

            e.HasIndex(x => x.RunId);
            e.Ignore(x => x.Duration);
            e.Ignore(x => x.Key);
        });

        b.Entity<Case>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.CaseNumber).HasMaxLength(100).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

            // A lab's case number is its primary human identifier; two cases sharing one
            // is a data-entry error that must fail loudly rather than silently merge.
            e.HasIndex(x => x.CaseNumber).IsUnique();

            e.HasMany(x => x.EvidenceSources)
                .WithOne()
                .HasForeignKey(x => x.CaseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<EvidenceSource>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.EvidenceNumber).HasMaxLength(100).IsRequired();
            e.Property(x => x.Path).IsRequired();
            e.Property(x => x.Format).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.HashBeforeTransfer).HasMaxLength(64);
            e.Property(x => x.HashAfterTransfer).HasMaxLength(64);
            e.Ignore(x => x.TransferVerified);
        });

        b.Entity<ExecutionNode>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Address).HasMaxLength(255).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.Name).IsUnique();

            e.HasMany(x => x.Applications)
                .WithOne()
                .HasForeignKey(x => x.NodeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<RegisteredApplication>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ToolId).HasMaxLength(100).IsRequired();
            e.Property(x => x.ExecutablePath).IsRequired();
            e.Property(x => x.Version).HasMaxLength(100);

            // One installation of a given tool per node.
            e.HasIndex(x => new { x.NodeId, x.ToolId }).IsUnique();
        });
    }

    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Without an explicit comparer EF compares the dictionary by reference, so a change
    /// made in place is never detected and the update is silently dropped.
    /// </summary>
    private static readonly ValueComparer<Dictionary<string, string>> DictionaryComparer = new(
        (a, c) => a != null && c != null && a.Count == c.Count && !a.Except(c).Any(),
        v => v.Aggregate(0, (acc, kv) => HashCode.Combine(acc, kv.Key.GetHashCode(), kv.Value.GetHashCode())),
        v => new Dictionary<string, string>(v, StringComparer.OrdinalIgnoreCase));
}
