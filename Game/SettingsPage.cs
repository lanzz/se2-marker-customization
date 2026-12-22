using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Keen.Game2.Client.UI.Library.Controls.ContentControls;
using SE2Core;

namespace SE2MarkerCustomization.Game;

/// <summary>
/// Adds the marker sliders to Settings > Interface (the game's <c>GUIView</c> tab).
///
/// GUIView is compiled XAML whose root content is one StackPanel of <c>DescriptionControl</c>
/// rows (label + <c>SliderControl</c>). Its ctor may be inlined (ReadyToRun), so instead of a
/// Harmony patch this uses an Avalonia class handler on <c>Control.LoadedEvent</c> for GUIView,
/// and appends rows built the same way, copying layout values from the first stock row.
///
/// Like the stock Interface options, changes apply live (there's no Apply button on this tab);
/// the file is saved when the page closes.
/// </summary>
internal static class SettingsPage
{
    private const string RowsName = "SE2MarkerCustomization_Rows";
    private const string ScrollerName = "SE2MarkerCustomization_Scroller";
    private static int _registered;

    /// <summary>Any thread. Registers the class handler once, on the UI thread.</summary>
    public static void EnsureRegistered()
    {
        if (Application.Current == null || Interlocked.Exchange(ref _registered, 1) == 1)
            return;
        Dispatcher.UIThread.Post(() => Hooks.Settings.Run(() =>
        {
            Control.LoadedEvent.AddClassHandler(Hooks.GuiViewType!, (sender, _) => Hooks.Settings.Run(() => Inject((ContentControl)sender!)));
            Log.Write("Settings page: handler registered.");
        }));
    }

    private static void Inject(ContentControl view)
    {
        StackPanel? stack = view.Content switch
        {
            StackPanel sp => sp,
            ScrollViewer { Name: ScrollerName, Content: StackPanel sp } => sp, // wrapped by us earlier
            _ => null,
        };
        if (stack == null)
        {
            Log.Write($"Settings page: GUIView content is {view.Content?.GetType().Name ?? "null"}, not a StackPanel; rows not added.");
            return;
        }
        if (stack.Children.OfType<Control>().Any(c => c.Name == RowsName))
            return; // already added to this view instance

        // The stock Interface page has no scrolling (it was short); with our rows it overflows.
        // Wrap it like the game's own Graphics page: ScrollViewer, no horizontal scrolling, 11 px
        // right margin for the scrollbar.
        if (view.Content == stack)
        {
            view.Content = null; // detach before re-parenting
            stack.Margin = new Thickness(stack.Margin.Left, stack.Margin.Top, stack.Margin.Right + 11, stack.Margin.Bottom);
            view.Content = new ScrollViewer
            {
                Name = ScrollerName,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                Content = stack,
            };
            foreach (var child in stack.Children)
                StopBringIntoView(child);
        }

        var stockRow = stack.Children.OfType<DescriptionControl>().FirstOrDefault();
        var stockGrid = stockRow?.Content as Grid;
        var stockLabel = stockGrid?.Children.OfType<TextBlock>().FirstOrDefault();

        var s = MarkerSettings.Current;
        var rows = new StackPanel { Name = RowsName };

        rows.Children.Add(Row(stockGrid, stockLabel,
            "HUD marker icon scale (%)",
            "Size of HUD marker icons. 100 = default.",
            min: MarkerSettings.ScaleMin * 100, max: MarkerSettings.ScaleMax * 100, step: 5, rounding: 0, format: "F0",
            value: s.IconScale * 100,
            v => MarkerSettings.Apply(MarkerSettings.Current with { IconScale = (float)(v / 100) }, save: false)));

        rows.Children.Add(Row(stockGrid, stockLabel,
            "HUD marker text scale (%)",
            "Size of HUD marker names and distances. 100 = default.",
            min: MarkerSettings.ScaleMin * 100, max: MarkerSettings.ScaleMax * 100, step: 5, rounding: 0, format: "F0",
            value: s.TextScale * 100,
            v => MarkerSettings.Apply(MarkerSettings.Current with { TextScale = (float)(v / 100) }, save: false)));

        rows.Children.Add(Row(stockGrid, stockLabel,
            "HUD marker opacity (%)",
            "How opaque HUD markers are. 100 = default.",
            min: MarkerSettings.OpacityMin * 100, max: MarkerSettings.OpacityMax * 100, step: 5, rounding: 0, format: "F0",
            value: s.Opacity * 100,
            v => MarkerSettings.Apply(MarkerSettings.Current with { Opacity = (float)(v / 100) }, save: false)));

        rows.Children.Add(Row(stockGrid, stockLabel,
            "HUD arrow icon scale (%)",
            "Size of the arrows at the edge of the HUD that point to markers off screen. 100 = default.",
            min: MarkerSettings.ScaleMin * 100, max: MarkerSettings.ScaleMax * 100, step: 5, rounding: 0, format: "F0",
            value: s.ArrowIconScale * 100,
            v => MarkerSettings.Apply(MarkerSettings.Current with { ArrowIconScale = (float)(v / 100) }, save: false)));

        rows.Children.Add(Row(stockGrid, stockLabel,
            "HUD arrow text scale (%)",
            "Size of the names and distances next to off-screen arrows. 100 = default.",
            min: MarkerSettings.ScaleMin * 100, max: MarkerSettings.ScaleMax * 100, step: 5, rounding: 0, format: "F0",
            value: s.ArrowTextScale * 100,
            v => MarkerSettings.Apply(MarkerSettings.Current with { ArrowTextScale = (float)(v / 100) }, save: false)));

        rows.Children.Add(Row(stockGrid, stockLabel,
            "HUD arrow opacity (%)",
            "How opaque the off-screen arrows and their labels are. 100 = default, 0 = hidden.",
            min: 0, max: MarkerSettings.OpacityMax * 100, step: 5, rounding: 0, format: "F0",
            value: s.ArrowOpacity * 100,
            v => MarkerSettings.Apply(MarkerSettings.Current with { ArrowOpacity = (float)(v / 100) }, save: false)));

        rows.Children.Add(Row(stockGrid, stockLabel,
            "HUD marker max distance (km)",
            "Hide HUD markers farther away than this. 0 = no limit (default).",
            min: 0, max: MarkerSettings.DistanceMax / 1000, step: 1, rounding: 1, format: "F1",
            value: s.MaxDistance / 1000,
            v => MarkerSettings.Apply(MarkerSettings.Current with { MaxDistance = (float)(v * 1000) }, save: false)));

        rows.Children.Add(Row(stockGrid, stockLabel,
            "HUD marker clear zone (%)",
            "Keep a circle at the screen centre free of HUD markers: markers inside it are moved to its edge, with a dot and a line showing where they really are. Size as a share of screen height; 0 = off (default).",
            min: 0, max: 100, step: 5, rounding: 0, format: "F0",
            value: s.ClearZone * 100,
            v => MarkerSettings.Apply(MarkerSettings.Current with { ClearZone = (float)(v / 100) }, save: false)));

        foreach (var child in rows.Children)
            StopBringIntoView(child);
        StopBringIntoView(rows);

        rows.DetachedFromVisualTree += (_, _) => Hooks.Settings.Run(MarkerSettings.Save);
        stack.Children.Add(rows);
        Log.Write($"Settings page: rows added ({(stockGrid != null ? "stock layout copied" : "no stock row found, default layout")}).");
    }

    /// <summary>
    /// Same as the game's Graphics page does for each row: swallow RequestBringIntoView so
    /// clicking or focusing a slider doesn't make the list jump.
    /// </summary>
    private static void StopBringIntoView(Control c) =>
        c.AddHandler(Control.RequestBringIntoViewEvent, (_, e) => e.Handled = true,
            RoutingStrategies.Direct | RoutingStrategies.Bubble, handledEventsToo: true);

    /// <summary>One row like the stock ones: DescriptionControl { Grid [label | gap | slider] }.</summary>
    private static Control Row(Grid? stockGrid, TextBlock? stockLabel, string label, string description,
        double min, double max, double step, int rounding, string format, double value, Action<double> onChange)
    {
        var grid = new Grid();
        if (stockGrid != null)
        {
            grid.Margin = stockGrid.Margin;
            foreach (var col in stockGrid.ColumnDefinitions)
                grid.ColumnDefinitions.Add(new ColumnDefinition(col.Width));
        }
        else
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(20)));
            grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(400)));
        }

        var text = new TextBlock
        {
            Text = label,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        text.Classes.Add("OptionSubTitle");
        if (stockLabel != null)
            text.Margin = stockLabel.Margin;
        Grid.SetColumn(text, 0);
        grid.Children.Add(text);

        var slider = new SliderControl
        {
            Minimum = min,
            Maximum = max,
            Increment = step,
            Rounding = rounding,
            FormatString = format,
            Value = Math.Clamp(Math.Round(value, rounding), min, max),
        };
        slider.Classes.Add("OptionSubTitle");
        slider.ValueChanged += (_, e) => Hooks.Settings.Run(() => onChange(e.NewValue));

        var sliderHost = new Grid();
        Grid.SetColumn(sliderHost, Math.Min(2, grid.ColumnDefinitions.Count - 1));
        sliderHost.Children.Add(slider);
        grid.Children.Add(sliderHost);

        return new DescriptionControl { DescriptionKey = description, Content = grid };
    }
}
