using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Conduit.Data;

/// <summary>
/// Stores a <see cref="DateTimeOffset"/> as UTC ticks.
/// </summary>
/// <remarks>
/// SQLite has no date type, and EF Core refuses to translate ORDER BY over a
/// <see cref="DateTimeOffset"/> because its default TEXT form embeds the offset — two
/// instants written from different offsets would sort by their local wall-clock reading
/// rather than by when they actually happened. Ticks sort correctly, index properly, and
/// cost less per row. Everything Conduit records is an instant rather than a local time,
/// so normalising to UTC loses nothing an examiner needs.
/// </remarks>
public sealed class UtcTicksConverter() : ValueConverter<DateTimeOffset, long>(
    offset => offset.UtcTicks,
    ticks => new DateTimeOffset(ticks, TimeSpan.Zero));
