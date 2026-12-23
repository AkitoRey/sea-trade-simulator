using Godot;
using SeaTradeSimulator;

namespace SeaTrade;

/// <summary>Рисование парусников кодом (вид сверху, нос вдоль +X). Один код для карты и для карточек выбора судна.</summary>
public static class ShipArt
{
    public sealed record Look(
        float Len, float Beam, Color Hull, Color Edge, Color Deck, Color Sail, Color SailEdge, Color Flag,
        float[] Masts, float[] SailHalf, bool GunPorts, bool GoldTrim);

    private static readonly Vector2[] HullShape =
    {
        new(48, 0), new(36, -9), new(22, -14), new(-8, -17), new(-30, -15),
        new(-42, -9), new(-44, 0), new(-42, 9), new(-30, 15), new(-8, 17),
        new(22, 14), new(36, 9),
    };

    private static Color H(string hex) => Color.FromHtml(hex);

    public static Look For(ShipKind kind) => kind switch
    {
        ShipKind.Sloop => new Look(0.75f, 0.72f, H("6b3f1d"), H("3e2410"), H("b07c45"), H("f4ecd6"), H("c9b88f"), H("2f9e8f"),
            new[] { 8f, -14f }, new[] { 11f, 9f }, false, false),
        ShipKind.Frigate => new Look(1f, 1f, H("3a4a63"), H("1d2736"), H("a58257"), H("f1f4fa"), H("b9c3d6"), H("c8322b"),
            new[] { 20f, -1f, -22f }, new[] { 15f, 17f, 13f }, true, false),
        _ => new Look(1.22f, 1.28f, H("5a1f22"), H("2c0d10"), H("b0804a"), H("f4ecd6"), H("d2b36a"), H("e8b923"),
            new[] { 26f, 6f, -15f, -34f }, new[] { 17f, 20f, 20f, 15f }, true, true),
    };

    /// <summary>Пиратский бриг: чёрный корпус и тёмные паруса.</summary>
    public static readonly Look Pirate = new(1.05f, 1f, H("1d1c24"), H("08080c"), H("4a3a2a"), H("2b2a34"), H("55546a"), H("e8e8e8"),
        new[] { 22f, 0f, -22f }, new[] { 15f, 17f, 13f }, true, false);

    public static void Draw(CanvasItem c, Look look, float speedFrac, float time, float sailAngle, Vector2 shadowOffset)
    {
        Vector2[] hull = Scaled(HullShape, look.Len, look.Beam);

        c.DrawColoredPolygon(Offset(hull, shadowOffset), new Color(0f, 0.08f, 0.18f, 0.30f));
        c.DrawColoredPolygon(hull, look.Hull);
        c.DrawPolyline(Closed(hull), look.Edge, 2.5f, true);
        if (look.GoldTrim)
        {
            c.DrawPolyline(Closed(Scaled(HullShape, look.Len * 0.94f, look.Beam * 0.94f)), new Color(0.91f, 0.73f, 0.14f), 1.5f, true);
        }
        c.DrawColoredPolygon(Scaled(HullShape, look.Len * 0.80f, look.Beam * 0.70f), look.Deck);

        Color plank = look.Deck.Darkened(0.22f);
        for (float x = -30f * look.Len; x <= 26f * look.Len; x += 8f)
        {
            c.DrawLine(new Vector2(x, -9f * look.Beam), new Vector2(x, 9f * look.Beam), plank, 1f, true);
        }

        if (look.GunPorts)
        {
            for (float x = -24f * look.Len; x <= 24f * look.Len; x += 10f)
            {
                c.DrawCircle(new Vector2(x, -14.5f * look.Beam), 1.8f, look.Edge);
                c.DrawCircle(new Vector2(x, 14.5f * look.Beam), 1.8f, look.Edge);
            }
        }

        c.DrawLine(new Vector2(46f * look.Len, 0f), new Vector2(62f * look.Len, 0f), look.Edge, 3f, true);

        if (speedFrac > 0.1f)
        {
            var foam = new Color(1f, 1f, 1f, 0.55f * speedFrac);
            c.DrawLine(new Vector2(50f * look.Len, 0f), new Vector2(30f * look.Len, -20f * look.Beam), foam, 2f, true);
            c.DrawLine(new Vector2(50f * look.Len, 0f), new Vector2(30f * look.Len, 20f * look.Beam), foam, 2f, true);
        }

        float billow = 2f + 6f * speedFrac;
        for (int i = 0; i < look.Masts.Length; i++)
        {
            DrawSail(c, look, look.Masts[i], look.SailHalf[i], billow + (i == 1 ? 1f : 0f), sailAngle);
        }

        float wave = Mathf.Sin(time * 8f) * 2f;
        float fx = -40f * look.Len;
        c.DrawColoredPolygon(new[]
        {
            new Vector2(fx, 0f), new Vector2(fx - 14f, -3f + wave), new Vector2(fx - 12f, 3f + wave),
        }, look.Flag);
    }

    private static void DrawSail(CanvasItem c, Look look, float mastX, float halfWidth, float billow, float angle)
    {
        const int n = 10;
        Vector2 pivot = new(mastX, 0f);
        Vector2[] pts = new Vector2[n * 2];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            Vector2 front = new(mastX + billow * Mathf.Sin(Mathf.Pi * t), Mathf.Lerp(-halfWidth, halfWidth, t));
            pts[i] = pivot + (front - pivot).Rotated(angle);
            Vector2 back = new(mastX - 4f, Mathf.Lerp(-halfWidth, halfWidth, 1f - t));
            pts[n + i] = pivot + (back - pivot).Rotated(angle);
        }
        c.DrawColoredPolygon(pts, look.Sail);
        c.DrawPolyline(pts[..n], look.SailEdge, 1.5f, true);
        c.DrawCircle(pivot, 3f, look.Edge);
    }

    private static Vector2[] Offset(Vector2[] src, Vector2 by)
    {
        Vector2[] r = new Vector2[src.Length];
        for (int i = 0; i < src.Length; i++) r[i] = src[i] + by;
        return r;
    }

    private static Vector2[] Scaled(Vector2[] src, float sx, float sy)
    {
        Vector2[] r = new Vector2[src.Length];
        for (int i = 0; i < src.Length; i++) r[i] = new Vector2(src[i].X * sx, src[i].Y * sy);
        return r;
    }

    private static Vector2[] Closed(Vector2[] src)
    {
        Vector2[] r = new Vector2[src.Length + 1];
        src.CopyTo(r, 0);
        r[src.Length] = src[0];
        return r;
    }
}
