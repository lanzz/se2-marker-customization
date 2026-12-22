using Keen.Game2.Client.GameSystems.GPS;
using SE2Core;

namespace SE2MarkerCustomization.Game;

/// <summary>
/// The plugin's features and every game hook/member each one needs. SE2Core runs Declare() once
/// the engine is up, checks EVERYTHING exists before patching anything, then patches only the
/// features that are complete, logging one ON/OFF line per feature.
///
/// Rules: targets as literals (typeof / "Method", "New|Old" for renames), patch methods take only
/// the parameters they use (Harmony matches BY NAME), prefer postfixes / void prefixes, feature
/// code outside hooks goes through feature.Run(...).
/// </summary>
[FeatureDeclarations]
internal static class Hooks
{
    public static Feature Markers = null!, Settings = null!;
    public static Type? GuiViewType;

    public static void Declare()
    {
        // Scale / opacity / distance cutoff for HUD markers. See MarkerHooks.
        Markers = Feature.Define("HUD marker scale, opacity and distance", f =>
        {
            // Private, big (not inlined); called each frame through its job invocation stub.
            f.Prefix(typeof(GPSMarkerRenderSessionComponent), "DrawHUDMarkers", typeof(MarkerHooks), nameof(MarkerHooks.DrawHUDMarkersPrefix));
            f.Postfix(typeof(GPSMarkerRenderSessionComponent), "DrawHUDMarkers", typeof(MarkerHooks), nameof(MarkerHooks.DrawHUDMarkersPostfix));
            // Public static, ~25 lines with loops (not inlined). Settings struct passed by value.
            f.Prefix(typeof(GPSMarkerHelpers), "DisplayMarker", typeof(MarkerHooks), nameof(MarkerHooks.DisplayMarkerPrefix));
        });

        // Sliders in Settings > Interface. No Harmony patch: an Avalonia class handler on GUIView.
        Settings = Feature.Define("Settings > Interface sliders", f =>
        {
            // internal class: resolve by name. Must be a ContentControl (its Content is the row StackPanel).
            GuiViewType = f.NeedType("Keen.Game2.Client.UI.Menu.Options.GUIView");
            f.Need("GUIView is a ContentControl", () => GuiViewType != null && typeof(Avalonia.Controls.ContentControl).IsAssignableFrom(GuiViewType));
        }, Markers);
    }

    /// <summary>Engine thread, 1 Hz (called by the plugin's pump).</summary>
    public static void Tick() => Settings?.Run(SettingsPage.EnsureRegistered); // null if InstallAll failed early
}
