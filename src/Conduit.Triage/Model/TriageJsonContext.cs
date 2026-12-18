using System.Text.Json.Serialization;

namespace Conduit.Triage.Model;

/// <summary>
/// Source-generated serialization metadata for every type that crosses the JSON boundary.
/// </summary>
/// <remarks>
/// Source generation rather than reflection keeps the serializer allocation-light and leaves the
/// tool trimmable and AOT-publishable, which matters for a binary that may be carried onto an
/// examination machine as a single file.
/// </remarks>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(ScanManifest))]
[JsonSerializable(typeof(FileEntry))]
[JsonSerializable(typeof(VerifyReport))]
public sealed partial class TriageJsonContext : JsonSerializerContext
{
}
