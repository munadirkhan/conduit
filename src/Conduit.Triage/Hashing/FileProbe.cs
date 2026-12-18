namespace Conduit.Triage.Hashing;

/// <summary>
/// What a single read-only pass over a file produced.
/// </summary>
/// <param name="Sha256">Lowercase hex digest, or <see langword="null"/> when hashing was skipped.</param>
/// <param name="Header">Snapshot of the file's leading bytes, used for type detection.</param>
public readonly record struct FileProbe(string? Sha256, ReadOnlyMemory<byte> Header);
