using System.Globalization;

namespace Cookbook.Web;

/// <summary><c>Ui:TimeZone</c> (SPEC §2.6): timestamps are stored in UTC and shown in this zone.</summary>
public sealed class DisplayTimeZone(TimeZoneInfo zone)
{
    public string Format(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, zone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
