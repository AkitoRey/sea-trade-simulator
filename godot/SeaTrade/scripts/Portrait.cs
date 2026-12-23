using Godot;
using System;
using System.Collections.Generic;

namespace SeaTrade;

/// <summary>Портрет собеседника, нарисованный кодом: дышит, моргает и шевелит ртом, пока идёт речь.</summary>
public partial class Portrait : Control
{
    public NpcLook Look;
    public bool Talking;

    private float _time;
    private float _blinkAt = 2.5f;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(240f, 290f);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (_time > _blinkAt + 0.14f)
        {
            _blinkAt = _time + 2f + GD.Randf() * 3f;
        }
        QueueRedraw();
    }

    private static Vector2[] Arc(Vector2 c, float rx, float ry, float from, float to, int steps)
    {
        var pts = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float a = from + (to - from) * i / steps;
            pts[i] = c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
        }
        return pts;
    }

    public override void _Draw()
    {
        if (Look == null) return;
        float w = Size.X, h = Size.Y;
        float cx = w / 2f;
        float bob = Mathf.Sin(_time * 1.6f) * 2f;

        // фон: тёплая стена с рамкой
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.16f, 0.12f, 0.1f));
        DrawRect(new Rect2(0, 0, w, h * 0.55f), new Color(0.22f, 0.17f, 0.13f));
        DrawRect(new Rect2(Vector2.Zero, Size), Gui.Gold.Darkened(0.2f), false, 3f);

        Color skin = Look.Skin;
        Color skinDark = skin.Darkened(0.18f);
        Color hair = Look.Hair;
        Color ink = new Color(0.1f, 0.07f, 0.05f);

        float headY = h - 172f + bob;
        Vector2 head = new(cx, headY);

        // длинные волосы сзади
        if (Look.HairStyle == 2)
        {
            DrawColoredPolygon(new[]
            {
                new Vector2(cx - 54, headY - 10), new Vector2(cx + 54, headY - 10),
                new Vector2(cx + 64, h - 80 + bob), new Vector2(cx - 64, h - 80 + bob),
            }, hair.Darkened(0.1f));
        }

        // плечи и одежда
        DrawColoredPolygon(new[]
        {
            new Vector2(cx - 112, h), new Vector2(cx - 100, h - 72 + bob), new Vector2(cx - 52, h - 100 + bob),
            new Vector2(cx + 52, h - 100 + bob), new Vector2(cx + 100, h - 72 + bob), new Vector2(cx + 112, h),
        }, Look.Coat);
        DrawPolyline(new[]
        {
            new Vector2(cx - 100, h - 72 + bob), new Vector2(cx - 52, h - 100 + bob),
            new Vector2(cx + 52, h - 100 + bob), new Vector2(cx + 100, h - 72 + bob),
        }, Look.Coat.Darkened(0.35f), 3f);
        // рубаха у ворота
        DrawColoredPolygon(new[]
        {
            new Vector2(cx - 24, h - 102 + bob), new Vector2(cx + 24, h - 102 + bob), new Vector2(cx, h - 66 + bob),
        }, new Color(0.93f, 0.9f, 0.82f));
        // пуговицы
        for (int i = 0; i < 3; i++)
        {
            DrawCircle(new Vector2(cx, h - 52 + i * 18 + bob), 3f, Look.Coat.Darkened(0.4f));
        }

        // фартук
        if (Look.Accessory == 2)
        {
            DrawColoredPolygon(new[]
            {
                new Vector2(cx - 40, h - 80 + bob), new Vector2(cx + 40, h - 80 + bob),
                new Vector2(cx + 46, h), new Vector2(cx - 46, h),
            }, new Color(0.93f, 0.9f, 0.8f));
            DrawLine(new Vector2(cx - 40, h - 80 + bob), new Vector2(cx - 22, h - 102 + bob), new Color(0.8f, 0.75f, 0.65f), 3f);
            DrawLine(new Vector2(cx + 40, h - 80 + bob), new Vector2(cx + 22, h - 102 + bob), new Color(0.8f, 0.75f, 0.65f), 3f);
        }

        // шея
        DrawRect(new Rect2(cx - 15, headY + 30, 30, 48), skinDark);

        // голова
        DrawSetTransform(head, 0f, new Vector2(0.9f, 1.06f));
        DrawCircle(Vector2.Zero, 48f, skin);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        // уши
        DrawCircle(new Vector2(cx - 44, headY + 2), 7f, skinDark);
        DrawCircle(new Vector2(cx + 44, headY + 2), 7f, skinDark);

        // борода
        if (Look.Beard)
        {
            var beard = new List<Vector2> { new(cx - 42, headY + 4) };
            beard.AddRange(Arc(new Vector2(cx, headY + 10), 42f, 56f, 0.85f * Mathf.Pi, 0.15f * Mathf.Pi, 14));
            beard.Add(new Vector2(cx + 42, headY + 4));
            // вырез под рот
            DrawColoredPolygon(beard.ToArray(), hair);
            DrawArc(new Vector2(cx, headY + 24), 11f, 0.1f * Mathf.Pi, 0.9f * Mathf.Pi, 10, skin.Darkened(0.35f), 2f);
        }

        // причёска
        if (Look.HairStyle != 0)
        {
            var cap = new List<Vector2>();
            cap.AddRange(Arc(head, 49f, 54f, -Mathf.Pi + 0.12f, -0.12f, 16));
            var inner = Arc(head, 38f, 30f, -0.4f, -Mathf.Pi + 0.4f, 10);
            cap.AddRange(inner);
            DrawColoredPolygon(cap.ToArray(), hair);
        }

        // шляпы
        if (Look.Hat == 1)
        {
            Color felt = new Color(0.14f, 0.12f, 0.15f);
            DrawColoredPolygon(new[]
            {
                new Vector2(cx - 78, headY - 22), new Vector2(cx - 20, headY - 54), new Vector2(cx + 20, headY - 54),
                new Vector2(cx + 78, headY - 22), new Vector2(cx + 46, headY - 20), new Vector2(cx, headY - 30),
                new Vector2(cx - 46, headY - 20),
            }, felt);
            DrawPolyline(new[]
            {
                new Vector2(cx - 78, headY - 22), new Vector2(cx - 46, headY - 20), new Vector2(cx, headY - 30),
                new Vector2(cx + 46, headY - 20), new Vector2(cx + 78, headY - 22),
            }, Gui.Gold, 3f);
        }
        else if (Look.Hat == 2)
        {
            Color cap = Look.Coat.Darkened(0.25f);
            DrawColoredPolygon(Arc(new Vector2(cx, headY - 18), 50f, 34f, Mathf.Pi, 2f * Mathf.Pi, 14), cap);
            DrawRect(new Rect2(cx - 54, headY - 20, 108, 9), cap.Darkened(0.25f));
        }
        else if (Look.Hat == 3)
        {
            Color cloth = new Color(0.82f, 0.35f, 0.3f);
            DrawColoredPolygon(Arc(new Vector2(cx, headY - 10), 52f, 46f, Mathf.Pi, 2f * Mathf.Pi, 14), cloth);
            DrawRect(new Rect2(cx - 52, headY - 14, 104, 8), cloth.Darkened(0.25f));
            DrawCircle(new Vector2(cx + 50, headY - 8), 9f, cloth.Darkened(0.15f));
        }

        // глаза
        bool blink = _time >= _blinkAt && _time < _blinkAt + 0.14f;
        float ey = headY + 2f;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector2 e = new(cx + side * 17f, ey);
            if (blink)
            {
                DrawLine(e + new Vector2(-6, 0), e + new Vector2(6, 0), ink, 2.5f);
            }
            else
            {
                DrawCircle(e, 6.2f, new Color(0.96f, 0.95f, 0.92f));
                DrawCircle(e + new Vector2(0.8f, 0.4f), 3.4f, ink);
                DrawCircle(e + new Vector2(1.8f, -0.8f), 1f, Colors.White);
            }
            DrawLine(e + new Vector2(-8 * side, -11), e + new Vector2(8 * side, -13 + (side < 0 ? 1 : 0)), hair.Darkened(0.25f), 3f);
        }

        // нос
        DrawPolyline(new[] { new Vector2(cx, headY + 4), new Vector2(cx - 5, headY + 17), new Vector2(cx + 3, headY + 18) }, skinDark, 2.5f);

        // рот
        if (Talking)
        {
            float open = 3f + Mathf.Abs(Mathf.Sin(_time * 14f)) * 6f;
            DrawSetTransform(new Vector2(cx, headY + 30), 0f, new Vector2(1f, open / 8f));
            DrawCircle(Vector2.Zero, 8f, new Color(0.35f, 0.1f, 0.1f));
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
        else
        {
            DrawArc(new Vector2(cx, headY + 22), 11f, 0.2f * Mathf.Pi, 0.8f * Mathf.Pi, 10, ink, 2.5f);
        }

        // аксессуары
        switch (Look.Accessory)
        {
            case 1: // повязка на глазу
                DrawCircle(new Vector2(cx - 17, ey), 9f, new Color(0.06f, 0.05f, 0.05f));
                DrawLine(new Vector2(cx - 44, headY - 14), new Vector2(cx + 40, headY + 14), new Color(0.06f, 0.05f, 0.05f), 2.5f);
                break;
            case 3: // очки
                DrawArc(new Vector2(cx - 17, ey), 10f, 0f, 2f * Mathf.Pi, 20, new Color(0.9f, 0.85f, 0.6f), 2.5f);
                DrawArc(new Vector2(cx + 17, ey), 10f, 0f, 2f * Mathf.Pi, 20, new Color(0.9f, 0.85f, 0.6f), 2.5f);
                DrawLine(new Vector2(cx - 7, ey), new Vector2(cx + 7, ey), new Color(0.9f, 0.85f, 0.6f), 2.5f);
                break;
            case 4: // шрам
                DrawLine(new Vector2(cx + 20, headY - 12), new Vector2(cx + 34, headY + 22), new Color(0.78f, 0.45f, 0.42f), 3f);
                for (int i = 0; i < 3; i++)
                {
                    float t = 0.25f + i * 0.25f;
                    Vector2 p = new Vector2(cx + 20, headY - 12).Lerp(new Vector2(cx + 34, headY + 22), t);
                    DrawLine(p + new Vector2(-4, 0), p + new Vector2(4, 0), new Color(0.78f, 0.45f, 0.42f), 2f);
                }
                break;
        }
    }
}
