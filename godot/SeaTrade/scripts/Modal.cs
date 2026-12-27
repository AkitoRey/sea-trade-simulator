using Godot;
using System;
using System.Collections.Generic;

namespace SeaTrade;

/// <summary>Окно поверх игры с затемнением: заголовок, текст и столбец кнопок.</summary>
public static class Modal
{
    public record Choice(string Text, Action OnClick, bool Enabled = true);

    public static Control Create(string title, string body, Color accent, IEnumerable<Choice> choices, float width = 580f)
    {
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Stop };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var dim = new ColorRect { Color = new Color(0f, 0.04f, 0.09f, 0.62f), MouseFilter = Control.MouseFilterEnum.Stop };
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(dim);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(center);

        PanelContainer panel = Gui.Panel(null, accent, 22f);
        center.AddChild(panel);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        panel.AddChild(v);

        v.AddChild(Gui.Text(title, 34, accent));
        Label text = Gui.Text(body, 18, null, true);
        text.CustomMinimumSize = new Vector2(width, 0f);
        if (body.Split('\n').Length > 14)
        {
            var scroll = new ScrollContainer
            {
                CustomMinimumSize = new Vector2(width + 14f, 430f),
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            };
            scroll.AddChild(text);
            v.AddChild(scroll);
        }
        else
        {
            v.AddChild(text);
        }

        foreach (Choice choice in choices)
        {
            Button b = Gui.Btn(choice.Text, choice.OnClick, 19, accent);
            b.Disabled = !choice.Enabled;
            b.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            b.CustomMinimumSize = new Vector2(width, 48f);
            v.AddChild(b);
        }
        return root;
    }
}
