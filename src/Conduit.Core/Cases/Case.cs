namespace Conduit.Core.Cases;

/// <summary>
/// The unit of work an examiner is accountable for. Workflow runs hang off a case so
/// that every generated command, exit code and hash can be traced back to the matter it
/// was performed under.
/// </summary>
public sealed class Case
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Lab-assigned reference, e.g. "26-004182". Unique within the installation.</summary>
    public required string CaseNumber { get; set; }

    public string Description { get; set; } = string.Empty;
    public CaseStatus Status { get; set; } = CaseStatus.Pending;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<EvidenceSource> EvidenceSources { get; set; } = [];
}

public enum CaseStatus
{
    /// <summary>
    /// Arrived with information missing, so it is held for an examiner to complete
    /// before any processing starts rather than being processed with a bad case number.
    /// </summary>
    Pending,

    Ready,
    Processing,
    Complete,
    Failed
}

/// <summary>
/// One acquisition attached to a case: a disk image, a logical container, a memory
/// capture or a directory of collected files.
/// </summary>
public sealed class EvidenceSource
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid CaseId { get; set; }

    /// <summary>Examiner-assigned exhibit reference within the case, e.g. "001A".</summary>
    public required string EvidenceNumber { get; set; }

    /// <summary>Path to the image or collection as the node sees it.</summary>
    public required string Path { get; set; }

    public EvidenceFormat Format { get; set; } = EvidenceFormat.Unknown;
    public long SizeBytes { get; set; }

    /// <summary>
    /// SHA-256 recorded before the source was moved or copied by a workflow.
    /// </summary>
    public string? HashBeforeTransfer { get; set; }

    /// <summary>
    /// SHA-256 recomputed after the move or copy completed. A mismatch against
    /// <see cref="HashBeforeTransfer"/> fails the run rather than being logged and ignored.
    /// </summary>
    public string? HashAfterTransfer { get; set; }

    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Null until both hashes exist; false means the transfer altered the data.</summary>
    public bool? TransferVerified =>
        HashBeforeTransfer is null || HashAfterTransfer is null
            ? null
            : string.Equals(HashBeforeTransfer, HashAfterTransfer, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Container formats a forensic image may arrive in.</summary>
public enum EvidenceFormat
{
    Unknown,

    /// <summary>Raw / dd image (.dd, .img, .raw). Carries no embedded metadata.</summary>
    Raw,

    /// <summary>EnCase evidence file (.E01, .Ex01).</summary>
    EnCase,

    /// <summary>EnCase logical evidence file (.L01, .Lx01).</summary>
    EnCaseLogical,

    /// <summary>AccessData logical image (.AD1).</summary>
    AccessData,

    /// <summary>AFF4 physical or AFF4-L logical container.</summary>
    Aff4,

    /// <summary>A directory of files collected by a triage or response tool.</summary>
    FileCollection,

    /// <summary>A memory capture.</summary>
    MemoryImage
}
