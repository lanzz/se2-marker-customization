using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Render.Contracts;

namespace SE2MarkerCustomization.Game;

/// <summary>
/// Applies <see cref="MarkerSettings"/> to the HUD markers (GPS, antennas, ore detector, mission
/// markers - everything <c>GPSMarkerRenderSessionComponent.DrawHUDMarkers</c> draws).
///
/// How: DrawHUDMarkers builds one <c>GPSMarkerHelpers.MarkerDrawSettings</c> per frame and passes
/// it BY VALUE to <c>GPSMarkerHelpers.DisplayMarker</c> once per marker bunch. A void prefix on
/// DisplayMarker rewrites its own copy: sizes x Scale, Opacity, and opacity 0 for a bunch whose
/// markers are all past the distance cutoff. No game code is skipped.
///
/// The map screen calls DisplayMarker too, so the prefix only acts while DrawHUDMarkers runs
/// (thread-static flag; both run on the same client job thread).
/// </summary>
internal static class MarkerHooks
{
    [ThreadStatic] private static bool _inHud;
    private static bool _loggedFirst;

    public static void DrawHUDMarkersPrefix() => _inHud = true;

    public static void DrawHUDMarkersPostfix() => _inHud = false;

    public static void DisplayMarkerPrefix(ref GPSMarkerHelpers.MarkerDrawSettings settings, ImmediateDrawBatch drawBatch,
        ref MarkerBunch bunch, ref Vector2 reticlePosition)
    {
        if (!_inHud)
            return;

        var s = MarkerSettings.Current;
        if (!_loggedFirst)
        {
            _loggedFirst = true;
            SE2Core.Log.Write($"Markers: first HUD marker drawn (iconHalf {settings.IconHalfSize:F1}px, font {settings.RegularFontSize:F2}); settings {s}");
        }

        if (s.MaxDistance > 0f && !DropOutOfRange(ref bunch, s))
        {
            settings.Opacity = 0f; // everything still runs, just invisible
            return;
        }

        // Off-screen markers are drawn as an arrow on the HUD edge (DrawIcon draws ArrowIcon at
        // IconHalfSize and labels it in OutsideScreenFontSize): they get their own set of values.
        bool arrow = bunch.OutsideScreen;
        float iconScale = arrow ? s.ArrowIconScale : s.IconScale;
        float textScale = arrow ? s.ArrowTextScale : s.TextScale;
        float opacity = arrow ? s.ArrowOpacity : s.Opacity;

        if (iconScale != 1f)
        {
            float k = iconScale;
            settings.IconHalfSize *= k;
            settings.MarkerBBInflateAmount *= k; // icon box inflated for the focus/hover test
        }

        if (textScale != 1f)
        {
            float k = textScale;
            settings.RegularFontSize *= k;
            settings.FocusFontSize *= k;
            settings.OutsideScreenFontSize *= k;
            settings.Margin *= k;           // gap between icon and text
            settings.NewLineMargin *= k;    // line spacing in bunch lists
            settings.TextShadowOffset *= k;
        }

        settings.Opacity *= opacity;

        if (s.ClearZone > 0f && !bunch.OutsideScreen)
            PushOutOfClearZone(ref settings, drawBatch, ref bunch, ref reticlePosition, s.ClearZone);
    }

    // ---- clear zone ----

    /// <summary>
    /// <summary>
    /// Moves the bunch out of the circle around the screen centre (<paramref name="centre"/>: the
    /// true centre; DisplayMarker's other "center" is offset by the HUD ellipse margins). Moving
    /// <c>bunch.ScreenPosition</c> moves the icon and its text together.
    ///
    /// Focus (the enlarged label the game shows for the marker under the crosshair) is decided by
    /// whether <c>reticlePosition</c> falls in the icon's inflated box - that's its only use in
    /// DisplayMarker. For a moved marker we pass a stand-in: the icon's own new position if the
    /// marker's ORIGINAL spot (its dot) is under the crosshair, else a point far off screen. So the
    /// label shows exactly when it would without the clear zone.
    ///
    /// If the marker itself was inside the circle, a dot is left where it was, with a line to the
    /// icon's edge, drawn as one fill whose parts don't overlap, so opacity is uniform.
    /// </summary>
    private static void PushOutOfClearZone(ref GPSMarkerHelpers.MarkerDrawSettings settings, ImmediateDrawBatch drawBatch,
        ref MarkerBunch bunch, ref Vector2 reticlePosition, float zone)
    {
        Vector2 centre = reticlePosition;
        float screenHeight = centre.Y * 2f;
        float radius = zone * screenHeight * 0.5f; // 100% = circle as tall as the screen
        Vector2 original = bunch.ScreenPosition;

        // Cheap reject before measuring text (allocates + 2 MeasureString): a marker's footprint
        // never reaches more than a quarter of the screen height from its icon.
        if ((original - centre).Length() > radius + 0.25f * screenHeight)
            return;

        // Same test as the game's DrawIcon, at the original position.
        float focusHalf = settings.IconHalfSize + settings.MarkerBBInflateAmount;
        Vector2 off = centre - original;
        bool focused = MathF.Abs(off.X) < focusHalf && MathF.Abs(off.Y) < focusHalf;

        var fp = EstimateFootprint(in settings, ref bunch, focused);
        GPSMarker key = bunch.Markers[0].Marker;
        if (!ClearZone.TryPush(centre, radius, original, fp, out Vector2 pushed))
        {
            Smoothing.Forget(key);
            return;
        }
        // Near the centre a tiny move of the dot swings the push direction a lot: ease the
        // direction there (lag fades out with distance from the centre; dot itself never lags).
        Vector2 off2 = original - centre;
        float dist = off2.Length();
        float w = 1f - Math.Clamp(dist / (radius * SmoothZone), 0f, 1f);
        float rawAngle = dist > 1e-3f ? MathF.Atan2(off2.Y, off2.X) : -MathF.PI / 2f;
        float angle = Smoothing.Step(key, rawAngle, SmoothTau * w * w);
        if (angle != rawAngle)
            pushed = ClearZone.PushAlong(centre, radius, new Vector2(MathF.Cos(angle), MathF.Sin(angle)), fp);
        // Keep the icon on screen (big zones push top/bottom markers past the edge); it may then
        // overlap the circle a little, which beats vanishing.
        float h = settings.IconHalfSize;
        pushed = new Vector2(
            Math.Clamp(pushed.X, h, MathF.Max(h, centre.X * 2f - h)),
            Math.Clamp(pushed.Y, h, MathF.Max(h, screenHeight - h)));
        bunch.ScreenPosition = pushed;
        reticlePosition = focused ? pushed : new Vector2(-1e6f, -1e6f);

        if (!ClearZone.Inside(centre, radius, original) || settings.Opacity <= 0f)
            return; // only the text reached in: no dot needed

        ColorSRGB color = GPSMarkerHelpers.ApplyOpacity(
            bunch.Markers.Count > 1 ? settings.BunchColor : bunch.Markers[0].Marker.Color, settings.Opacity);
        float px = screenHeight / 1080f; // 1 px at 1080p
        DrawDotAndLine(drawBatch, original, pushed, h, dotRadius: 2f * px, lineWidth: 1f * px, color);
    }

    /// <summary>
    /// Icon plus the text block the game draws to its right: name and distance on two lines (name
    /// capped at MaxNameWidth line heights, as the game does), in the focus font if focused.
    /// Approximate for expanded bunch lists and for detail levels that hide text.
    /// </summary>
    private static ClearZone.Footprint EstimateFootprint(in GPSMarkerHelpers.MarkerDrawSettings settings, ref MarkerBunch bunch, bool focused)
    {
        Font font = settings.Font;
        float size = focused ? settings.FocusFontSize : settings.RegularFontSize;
        Vector2 name = font.MeasureString(bunch.GetBunchName()) * size;
        if (settings.MaxNameWidth > 0f)
            name.X = MathF.Min(name.X, settings.MaxNameWidth * name.Y);
        Vector2 distance = font.MeasureString("999.9 km") * size;
        return new ClearZone.Footprint(
            settings.IconHalfSize,
            settings.Margin,
            MathF.Max(name.X, distance.X),
            name.Y + settings.NewLineMargin + distance.Y);
    }

    /// <summary>Smoothing applies while the dot is within this fraction of the clear-zone radius.</summary>
    private const float SmoothZone = 0.5f;
    /// <summary>Time constant (s) at dead centre: ~90% of a direction change within 0.1 s.</summary>
    private const float SmoothTau = 0.045f;

    /// <summary>
    /// Per-marker eased push direction. Keyed by the bunch's first GPSMarker (reference identity,
    /// stable across frames). An entry unused for a moment is dropped, so a marker that comes
    /// back snaps to its real direction instead of sweeping from a stale one.
    /// </summary>
    private static class Smoothing
    {
        private struct State { public float Angle; public long Ticks; }

        private static readonly Dictionary<GPSMarker, State> States = new(ReferenceEqualityComparer.Instance);
        private static readonly object Gate = new();
        private static long _lastPrune;
        private static readonly long Stale = System.Diagnostics.Stopwatch.Frequency / 4; // 0.25 s

        public static float Step(GPSMarker key, float raw, float tau)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            lock (Gate)
            {
                if (now - _lastPrune > Stale * 4)
                {
                    _lastPrune = now;
                    List<GPSMarker>? dead = null;
                    foreach (var (k, v) in States)
                        if (now - v.Ticks > Stale) (dead ??= new()).Add(k);
                    if (dead != null) foreach (var k in dead) States.Remove(k);
                }

                float angle = raw;
                if (tau > 0f && States.TryGetValue(key, out var st) && now - st.Ticks <= Stale)
                {
                    float dt = (now - st.Ticks) / (float)System.Diagnostics.Stopwatch.Frequency;
                    float delta = MathF.IEEERemainder(raw - st.Angle, 2f * MathF.PI); // shortest way round
                    angle = st.Angle + delta * (1f - MathF.Exp(-dt / tau));
                }
                States[key] = new State { Angle = angle, Ticks = now };
                return angle;
            }
        }

        public static void Forget(GPSMarker key)
        {
            lock (Gate) States.Remove(key);
        }
    }

    private static readonly float Cos22 = MathF.Cos(MathF.PI / 8f);

    /// <summary>
    /// Dot at <paramref name="dot"/> plus a line from the dot's rim to the edge of the square icon
    /// centred at <paramref name="icon"/>, in ONE fill call. The parts only touch (the line starts
    /// on the rim, ends on the icon's edge), so nothing is covered twice and a translucent colour
    /// looks the same everywhere - no darker spots where pieces overlap.
    /// </summary>
    private static void DrawDotAndLine(ImmediateDrawBatch drawBatch, Vector2 dot, Vector2 icon, float iconHalf,
        float dotRadius, float lineWidth, ColorSRGB color)
    {
        Span<QuadraticBezier2> segs = stackalloc QuadraticBezier2[12];
        int n = 0;

        float rc = dotRadius / Cos22; // control radius so each arc touches the circle mid-way
        for (int i = 0; i < 8; i++)
        {
            float a0 = i * MathF.PI / 4f, a1 = a0 + MathF.PI / 4f, am = a0 + MathF.PI / 8f;
            segs[n++] = new QuadraticBezier2(
                dot + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * dotRadius,
                dot + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * dotRadius,
                dot + new Vector2(MathF.Cos(am), MathF.Sin(am)) * rc);
        }

        Vector2 d = icon - dot;
        float len = d.Length();
        if (len > 1e-3f)
        {
            d /= len;
            // the ray from the dot enters the icon's square at icon - d * t
            float t = iconHalf / MathF.Max(MathF.Abs(d.X), MathF.Max(MathF.Abs(d.Y), 1e-3f));
            float from = dotRadius, to = len - t;
            if (to > from + 0.5f)
            {
                Vector2 a = dot + d * from, b = dot + d * to;
                Vector2 nrm = new Vector2(-d.Y, d.X) * (lineWidth * 0.5f);
                Vector2 p0 = a + nrm, p1 = b + nrm, p2 = b - nrm, p3 = a - nrm;
                segs[n++] = new QuadraticBezier2(p0, p1);
                segs[n++] = new QuadraticBezier2(p1, p2);
                segs[n++] = new QuadraticBezier2(p2, p3);
                segs[n++] = new QuadraticBezier2(p3, p0);
            }
        }
        drawBatch.DrawFill(segs[..n], color);
    }

    /// <summary>
    /// Removes the bunch's markers that are past the cutoff, so names and "[N]"/"+ N More" counts
    /// only cover the near ones. The bunch is rebuilt by the game every frame (GetCleanBunches),
    /// so editing it here is safe. Returns false if none is in range: then one marker is left in
    /// (the game reads Markers[0] unconditionally) and the caller draws the bunch invisible.
    /// The bunch's screen position stays the game's average over all its markers.
    /// </summary>
    private static bool DropOutOfRange(ref MarkerBunch bunch, MarkerSettings s)
    {
        int n = bunch.Markers.Count;
        int inRange = 0;
        double sum = 0;
        for (int i = 0; i < n; i++)
        {
            double d = bunch.Markers[i].Distance;
            if (s.InRange(d)) { inRange++; sum += d; }
        }
        if (inRange == n)
            return true;
        if (inRange == 0)
            return false;

        for (int i = n - 1; i >= 0; i--)
        {
            if (!s.InRange(bunch.Markers[i].Distance))
                bunch.Markers.RemoveAt(i); // keeps order (priority marker stays first)
        }
        bunch.BunchDistance = sum / inRange;
        return true;
    }
}
