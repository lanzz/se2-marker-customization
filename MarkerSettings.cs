using System.Text.Json;
using SE2Core;

namespace SE2MarkerCustomization;

/// <summary>
/// The player's marker settings. Plain data, no game types: the Settings > Interface page edits
/// <see cref="Current"/> and the marker hooks in Game\ read it every frame.
///
/// Saved as JSON in the plugin's own folder under %APPDATA% (not next to the DLL, so a new
/// version of the plugin keeps the player's settings).
/// </summary>
public sealed record MarkerSettings
{
    /// <summary>Multiplier on marker icon size. 1 = vanilla.</summary>
    public float IconScale { get; init; } = 1f;

    /// <summary>Multiplier on marker text size (names, distances, counts). 1 = vanilla.</summary>
    public float TextScale { get; init; } = 1f;

    /// <summary>
    /// Read-only migration from the first version's single "Scale" setting: sets both scales.
    /// Never written back (it reads as null). A file has either the old "Scale" or the two new
    /// names, never both, so assignment order doesn't matter.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public float? Scale
    {
        get => null;
        init { if (value is float v) { IconScale = v; TextScale = v; } }
    }

    /// <summary>Marker opacity, 0..1. 1 = vanilla.</summary>
    public float Opacity { get; init; } = 1f;

    /// <summary>Markers farther than this many metres are hidden. 0 = no limit (vanilla).</summary>
    public float MaxDistance { get; init; } = 0f;

    /// <summary>Icon scale for the arrows at the HUD edge that point to off-screen markers. 1 = vanilla.</summary>
    public float ArrowIconScale { get; init; } = 1f;

    /// <summary>Text scale for the off-screen arrows' labels. 1 = vanilla.</summary>
    public float ArrowTextScale { get; init; } = 1f;

    /// <summary>Opacity of the off-screen arrows and their labels, 0..1. 1 = vanilla, 0 = hidden.</summary>
    public float ArrowOpacity { get; init; } = 1f;

    /// <summary>
    /// Diameter of the marker-free circle at the screen centre, as a fraction of screen height.
    /// 0 = off (vanilla), 1 = as tall as the screen. See ClearZone.
    /// </summary>
    public float ClearZone { get; init; } = 0f;

    public const float ScaleMin = 0.25f, ScaleMax = 3f;
    public const float OpacityMin = 0.05f, OpacityMax = 1f;
    public const float DistanceMax = 500_000f; // 500 km (a planet and its moon); 0 means off

    public static readonly MarkerSettings Default = new();

    private static volatile MarkerSettings _current = Default;

    /// <summary>The settings in effect. Immutable snapshot, safe to read from any thread.</summary>
    public static MarkerSettings Current => _current;

    /// <summary>Raised (on the caller's thread) after <see cref="Current"/> changes.</summary>
    public static event Action<MarkerSettings>? Changed;

    public MarkerSettings Clamped() => this with
    {
        IconScale = Math.Clamp(Finite(IconScale, 1f), ScaleMin, ScaleMax),
        TextScale = Math.Clamp(Finite(TextScale, 1f), ScaleMin, ScaleMax),
        Opacity = Math.Clamp(Finite(Opacity, 1f), OpacityMin, OpacityMax),
        MaxDistance = Math.Clamp(Finite(MaxDistance, 0f), 0f, DistanceMax),
        ClearZone = Math.Clamp(Finite(ClearZone, 0f), 0f, 1f),
        ArrowIconScale = Math.Clamp(Finite(ArrowIconScale, 1f), ScaleMin, ScaleMax),
        ArrowTextScale = Math.Clamp(Finite(ArrowTextScale, 1f), ScaleMin, ScaleMax),
        ArrowOpacity = Math.Clamp(Finite(ArrowOpacity, 1f), 0f, OpacityMax), // 0 = arrows hidden
    };

    /// <summary>True if a marker this far away (metres) should be drawn.</summary>
    public bool InRange(double distance) => MaxDistance <= 0f || distance <= MaxDistance;

    private static float Finite(float v, float fallback) => float.IsFinite(v) ? v : fallback;

    // ---- persistence ----

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "SpaceEngineers2", "MarkerCustomization", "settings.json");

    /// <summary>Loads the saved settings (defaults if there is no file or it can't be read).</summary>
    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<MarkerSettings>(File.ReadAllText(FilePath), Json);
                _current = (loaded ?? Default).Clamped();
                _saved = _current;
            }
            Log.Write($"Settings: {_current}");
        }
        catch (Exception ex)
        {
            _current = Default;
            Log.Write($"Settings: could not read {FilePath} ({ex.Message}); using defaults.");
        }
    }

    private static MarkerSettings? _saved;

    /// <summary>Makes <paramref name="value"/> current (takes effect next frame); saves it if asked.</summary>
    public static void Apply(MarkerSettings value, bool save = true)
    {
        value = value.Clamped();
        if (value != _current)
        {
            _current = value;
            Changed?.Invoke(value);
        }
        if (save)
            Save();
    }

    /// <summary>Writes the current settings to disk if they changed since the last save or load.</summary>
    public static void Save()
    {
        var value = _current;
        if (value == (_saved ?? Default))
            return; // nothing new (no file yet + still defaults counts as nothing new)
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(value, Json));
            _saved = value;
            Log.Write($"Settings saved: {value}");
        }
        catch (Exception ex)
        {
            Log.Write($"Settings: could not save ({ex.Message}).");
        }
    }
}
