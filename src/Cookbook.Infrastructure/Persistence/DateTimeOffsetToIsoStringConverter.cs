using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Cookbook.Infrastructure.Persistence;

/// <summary>Persists timestamps as UTC ISO-8601 text with a fixed width, so string order equals time order.</summary>
internal sealed class DateTimeOffsetToIsoStringConverter() : ValueConverter<DateTimeOffset, string>(
    value => value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture),
    text => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal));
