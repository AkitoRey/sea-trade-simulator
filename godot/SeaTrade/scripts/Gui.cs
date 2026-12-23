using Godot;
using SeaTradeSimulator;
using System;
using System.Linq;

namespace SeaTrade;

/// <summary>Общий стиль интерфейса: цвета, панели, кнопки, шкалы. Всё рисуется кодом, без файлов ресурсов.</summary>
public static class Gui
{
    public static readonly Color Gold = Color.FromHtml("f2c14e");
    public static readonly Color Cream = Color.FromHtml("f4ecd6");
    public static readonly Color Muted = Color.FromHtml("9fb4c7");
    public static readonly Color Red = Color.FromHtml("e0554f");
    public static readonly Color Green = Color.FromHtml("6fcf7f");
    public static readonly Color Sea = Color.FromHtml("4aa8d8");
    public static readonly Color PanelBg = new(0.07f, 0.16f, 0.26f, 0.96f);

    public static StyleBoxFlat Box(Color bg, Color border, int radius = 10, int borderWidth = 2, float pad = 12f, bool shadow = false)
    {
        var sb = new StyleBoxFlat { BgColor = bg, BorderColor = border };
        sb.SetCornerRadiusAll(radius);
        sb.SetBorderWidthAll(borderWidth);
        sb.SetContentMarginAll(pad);
        if (shadow)
        {
            sb.ShadowColor = new Color(0f, 0f, 0f, 0.4f);
            sb.ShadowSize = 10;
        }
        return sb;
    }

    public static PanelContainer Panel(Color? bg = null, Color? border = null, float pad = 14f)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", Box(bg ?? PanelBg, border ?? Gold, 12, 2, pad, true));
        return p;
    }

    public static Label Text(string text, int size = 18, Color? color = null, bool wrap = false)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Cream);
        if (wrap)
        {
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }
        return l;
    }

    public static void Outline(Label l, int size = 8)
    {
        l.AddThemeColorOverride("font_outline_color", new Color(0.03f, 0.1f, 0.17f, 0.95f));
        l.AddThemeConstantOverride("outline_size", size);
    }

    public static Button Btn(string text, Action onClick, int size = 18, Color? accent = null)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.CustomMinimumSize = new Vector2(0, 40);
        Color a = accent ?? Gold;
        b.AddThemeFontSizeOverride("font_size", size);
        b.AddThemeStyleboxOverride("normal", Box(Color.FromHtml("1d4468"), a.Darkened(0.25f), 8, 2, 10));
        b.AddThemeStyleboxOverride("hover", Box(Color.FromHtml("2a5f90"), a, 8, 2, 10));
        b.AddThemeStyleboxOverride("pressed", Box(Color.FromHtml("143452"), a, 8, 2, 10));
        b.AddThemeStyleboxOverride("disabled", Box(Color.FromHtml("172838"), Color.FromHtml("34465a"), 8, 2, 10));
        b.AddThemeColorOverride("font_color", Cream);
        b.AddThemeColorOverride("font_hover_color", Colors.White);
        b.AddThemeColorOverride("font_pressed_color", Gold);
        b.AddThemeColorOverride("font_disabled_color", Color.FromHtml("62768a"));
        b.Pressed += onClick;
        return b;
    }

    public static ProgressBar Bar(Color fill, float width = 140f)
    {
        var bar = new ProgressBar
        {
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(width, 14),
            MinValue = 0,
            MaxValue = 1,
            Value = 0,
        };
        bar.AddThemeStyleboxOverride("background", Box(new Color(0f, 0f, 0f, 0.45f), Color.FromHtml("34506b"), 6, 1, 0));
        SetFill(bar, fill);
        return bar;
    }

    public static void SetFill(ProgressBar bar, Color fill) =>
        bar.AddThemeStyleboxOverride("fill", Box(fill, fill, 6, 0, 0));

    public static void SetBar(ProgressBar bar, double value, double max)
    {
        bar.MaxValue = Math.Max(1, max);
        bar.Value = value;
    }

    public static string Hex(Color c) => c.ToHtml(false);

    /// <summary>Подпись для порта: что в нём запрещено.</summary>
    public static string BanList(int port) =>
        string.Join(", ", GameEngine.BannedGoods(port).Select(g => GoodsUi.Short[g]));
}

/// <summary>Короткие названия товаров для тесных подписей.</summary>
public static class GoodsUi
{
    public static readonly string[] Short = { "ром", "зерно", "пушнина", "шёлк", "порох", "реликвии", "настойки", "камни" };
    public static readonly Color ContrabandColor = Color.FromHtml("a46bd8");
}
