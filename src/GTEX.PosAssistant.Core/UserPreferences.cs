using System.Text.Json;

namespace GTEX.PosAssistant.Core;

public sealed record UserPreferences
{
    public PortFilter Filter { get; init; } = PortFilter.Connected;
    public PortSort Sort { get; init; } = PortSort.FirstInstall;
    public DiagnosticSort DiagnosticsSort { get; init; } = DiagnosticSort.LastArrivalNewest;
    public bool AutoRefresh { get; init; } = true;
    public bool DiagnosticsAutoRefresh { get; init; } = true;
    public double Width { get; init; } = 1040;
    public double Height { get; init; } = 720;
    public bool Maximized { get; init; }
    public string FromDate { get; init; } = "";
    public string ToDate { get; init; } = "";

    public UserPreferences Normalize()
    {
        var filter = Enum.IsDefined(Filter) ? Filter : PortFilter.Connected;
        var validRange = PortDateRange.TryParse(FromDate, ToDate, out _, out _);
        if ((filter is PortFilter.InstalledRange or PortFilter.ArrivedRange) && !validRange)
            filter = PortFilter.Connected;
        return this with {
            Filter = filter,
            Sort = Enum.IsDefined(Sort) ? Sort : PortSort.FirstInstall,
            DiagnosticsSort = Enum.IsDefined(DiagnosticsSort) ? DiagnosticsSort : DiagnosticSort.LastArrivalNewest,
            Width = double.IsFinite(Width) ? Math.Clamp(Width, 780, 5000) : 1040,
            Height = double.IsFinite(Height) ? Math.Clamp(Height, 480, 3000) : 720,
            FromDate = validRange ? FromDate ?? "" : "",
            ToDate = validRange ? ToDate ?? "" : ""
        };
    }
}

public static class PreferencesStore
{
    public static string DefaultPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GTEX", "POS Assistant", "settings.json");

    public static UserPreferences Load(string path, out string? error)
    {
        error = null;
        try
        {
            if (!File.Exists(path)) return new();
            return (JsonSerializer.Deserialize<UserPreferences>(File.ReadAllText(path)) ?? new()).Normalize();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        { error = "Settings could not be read; defaults used."; return new(); }
    }

    public static bool Save(string path, UserPreferences value, out string? error)
    {
        error = null;
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(temp, JsonSerializer.Serialize(value.Normalize(), new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, path, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        { error = "Settings could not be saved."; return false; }
        finally { try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
