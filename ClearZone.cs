using Keen.VRage.Library.Mathematics;

namespace SE2MarkerCustomization;

/// <summary>
/// Geometry of the clear zone: a circle around the screen centre that HUD markers must stay out
/// of. A marker's footprint is its icon plus the text block to the icon's right (the game draws
/// name and distance starting at the icon's top edge). Plain math, no game types.
/// </summary>
public static class ClearZone
{
    /// <summary>Footprint of a marker relative to its icon centre (screen pixels, Y down).</summary>
    public readonly record struct Footprint(float IconHalf, float Margin, float TextWidth, float TextHeight)
    {
        public Vector2 Min => new(-IconHalf, -IconHalf);
        public Vector2 Max => new(IconHalf + (TextWidth > 0 ? Margin + TextWidth : 0), MathF.Max(IconHalf, -IconHalf + TextHeight));
    }

    /// <summary>
    /// If the footprint at <paramref name="icon"/> overlaps the circle, moves it straight away from
    /// the centre to the nearest position where it doesn't. Returns false (pushed = icon) if it
    /// was clear already.
    /// </summary>
    public static bool TryPush(Vector2 centre, float radius, Vector2 icon, in Footprint fp, out Vector2 pushed)
    {
        pushed = icon;
        if (radius <= 0f || !Overlaps(centre, radius, icon, fp))
            return false;

        Vector2 offset = icon - centre;
        float dist = offset.Length();
        Vector2 dir = dist > 1e-3f ? offset / dist : new Vector2(0f, -1f); // dead centre: push up
        pushed = PushAlong(centre, radius, dir, fp, dist);
        return true;
    }

    /// <summary>
    /// Nearest position along <paramref name="dir"/> (unit vector from the centre), at least
    /// <paramref name="minDist"/> out, where the footprint clears the circle.
    /// </summary>
    public static Vector2 PushAlong(Vector2 centre, float radius, Vector2 dir, in Footprint fp, float minDist = 0f)
    {
        // Distance along dir where the footprint is clear for sure: radius + the footprint's extent.
        float lo = minDist;
        float hi = radius + (fp.Max - fp.Min).Length() + 1f;
        if (!Overlaps(centre, radius, centre + dir * lo, fp))
            return centre + dir * lo;
        for (int i = 0; i < 16; i++) // bisection, sub-pixel after 16 steps on a 4K screen
        {
            float mid = 0.5f * (lo + hi);
            if (Overlaps(centre, radius, centre + dir * mid, fp))
                lo = mid;
            else
                hi = mid;
        }
        return centre + dir * hi;
    }

    /// <summary>True if the point lies inside the circle.</summary>
    public static bool Inside(Vector2 centre, float radius, Vector2 point) => (point - centre).LengthSquared() < radius * radius;

    /// <summary>True if the footprint rectangle at <paramref name="icon"/> intersects the circle.</summary>
    public static bool Overlaps(Vector2 centre, float radius, Vector2 icon, in Footprint fp)
    {
        Vector2 min = icon + fp.Min, max = icon + fp.Max;
        float cx = Math.Clamp(centre.X, min.X, max.X);
        float cy = Math.Clamp(centre.Y, min.Y, max.Y);
        float dx = centre.X - cx, dy = centre.Y - cy;
        return dx * dx + dy * dy < radius * radius;
    }
}
