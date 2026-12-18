using System.Globalization;

namespace GTEX.PosAssistant.Core;

public sealed record PortDateRange(DateOnly? From, DateOnly? To)
{
    public bool Contains(DateTimeOffset? value, TimeZoneInfo zone)
    {
        if (value is null || (From is null && To is null) || (From.HasValue && To.HasValue && From.Value > To.Value)) return false;
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value.Value, zone).DateTime);
        return (!From.HasValue || day >= From.Value) && (!To.HasValue || day <= To.Value);
    }

    public static bool TryParse(string? from, string? to, out PortDateRange? range, out string? error)
    {
        range = null;
        error = null;
        static bool Parse(string? text, out DateOnly? day)
        {
            day = null;
            if (string.IsNullOrWhiteSpace(text)) return true;
            if (!DateOnly.TryParseExact(text.Trim(), "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) return false;
            day = parsed;
            return true;
        }
        if (!Parse(from, out var start) || !Parse(to, out var end))
            error = "Use DD.MM.YYYY for each date.";
        else if (start is null && end is null)
            error = "Enter at least one date.";
        else if (start.HasValue && end.HasValue && start.Value > end.Value)
            error = "From date must not be after To date.";
        else { range = new(start, end); return true; }
        return false;
    }
}
