using System.Text.Json.Serialization;

namespace Conduit.Triage.Detection;

/// <summary>
/// How much weight a content-based type identification carries.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DetectionConfidence>))]
public enum DetectionConfidence
{
    /// <summary>No signature matched, or the file is empty.</summary>
    Unknown,

    /// <summary>
    /// The signature is short or weak enough that an unrelated file could produce it by chance,
    /// e.g. a bare MP3 frame sync or a two-byte <c>BM</c>.
    /// </summary>
    Probable,

    /// <summary>More than one unrelated type claims the same leading bytes, e.g. <c>CA FE BA BE</c>.</summary>
    Ambiguous,

    /// <summary>A long, distinctive magic matched, optionally confirmed by a structural check.</summary>
    Certain,
}
