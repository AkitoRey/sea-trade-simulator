using Godot;
using System;
using System.Collections.Generic;

namespace SeaTrade;

/// <summary>Разговор с жителем города: портрет слева, текст «печатается», внизу варианты ответа.</summary>
public partial class DialogueWindow : Control
{
    private Npc _npc;
    private string _place = "";
    private Dictionary<string, DNode> _nodes;
    private string[] _rumors;
    private Action<string> _onAction;
    private Action _close;

    private Portrait _portrait;
    private Label _text;
    private VBoxContainer _choices;
    private float _typed;
    private int _length;
    private int _lastRumor = -1;

    /// <summary>Пока открыто окно торговли поверх разговора, Esc относится к нему.</summary>
    public bool Suspended;

    public void Setup(Npc npc, string place, Dictionary<string, DNode> nodes, string[] rumors, Action<string> onAction, Action close)
    {
        _npc = npc;
        _place = place;
        _nodes = nodes;
        _rumors = rumors;
        _onAction = onAction;
        _close = close;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        var dim = new ColorRect { Color = new Color(0.02f, 0.03f, 0.06f, 0.6f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);

        PanelContainer panel = Gui.Panel(null, Gui.Gold, 20f);
        center.AddChild(panel);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 24);
        panel.AddChild(row);

        // левая колонка: портрет и табличка с именем
        var left = new VBoxContainer();
        left.AddThemeConstantOverride("separation", 8);
        _portrait = new Portrait { Look = _npc.Look };
        left.AddChild(_portrait);
        Label name = Gui.Text(_npc.Name, 22, Gui.Gold);
        name.HorizontalAlignment = HorizontalAlignment.Center;
        left.AddChild(name);
        Label role = Gui.Text(_npc.Role, 16, Gui.Muted);
        role.HorizontalAlignment = HorizontalAlignment.Center;
        left.AddChild(role);
        row.AddChild(left);

        // правая колонка: место, речь и ответы
        var right = new VBoxContainer();
        right.AddThemeConstantOverride("separation", 12);
        var head = new HBoxContainer();
        Label place = Gui.Text(_place, 30, Gui.Gold);
        place.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(place);
        head.AddChild(Gui.Btn("✕ Выйти (Esc)", () => _close(), 17, Gui.Red));
        right.AddChild(head);
        _text = Gui.Text("", 22, Gui.Cream, true);
        _text.CustomMinimumSize = new Vector2(640f, 150f);
        right.AddChild(_text);
        _choices = new VBoxContainer();
        _choices.AddThemeConstantOverride("separation", 7);
        right.AddChild(_choices);
        row.AddChild(right);

        ShowNode(_nodes["start"]);
    }

    public override void _Process(double delta)
    {
        if (_text == null) return;
        if (_typed < _length)
        {
            _typed += (float)delta * 62f;
            _text.VisibleCharacters = (int)_typed;
        }
        else if (_text.VisibleCharacters != -1)
        {
            _text.VisibleCharacters = -1;
        }
        _portrait.Talking = _typed < _length;
    }

    public override void _GuiInput(InputEvent @event)
    {
        // щелчок по свободному месту дописывает фразу сразу
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            _typed = _length;
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (!Suspended && @event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            _close();
        }
    }

    private void ShowNode(DNode node)
    {
        _text.Text = node.Text;
        _length = node.Text.Length;
        _typed = 0f;
        _text.VisibleCharacters = 0;

        foreach (Node child in _choices.GetChildren())
        {
            _choices.RemoveChild(child);
            child.QueueFree();
        }
        foreach (DChoice choice in node.Choices)
        {
            DChoice c = choice;
            Button b = Gui.Btn(c.Text, () => Pick(c), 19);
            b.CustomMinimumSize = new Vector2(640f, 42f);
            b.Alignment = HorizontalAlignment.Left;
            if (c.Action == "shop") b.SetMeta("tut", $"dlg_shop_{_npc.Kind}");
            else if (c.Action is "board" or "deals" or "close") b.SetMeta("tut", c.Action == "close" ? "close" : $"dlg_{c.Action}");
            _choices.AddChild(b);
        }
    }

    private void Pick(DChoice c)
    {
        if (c.Action == "close")
        {
            _close();
            return;
        }
        if (c.Action == "rumor")
        {
            ShowRumor();
            return;
        }
        if (c.Action != null)
        {
            _onAction(c.Action);   // например, "shop": город откроет окно торговли поверх разговора
        }
        if (c.Next != null && _nodes.TryGetValue(c.Next, out DNode next))
        {
            ShowNode(next);
        }
    }

    private void ShowRumor()
    {
        int i;
        do
        {
            i = (int)(GD.Randi() % (uint)_rumors.Length);
        }
        while (_rumors.Length > 1 && i == _lastRumor);
        _lastRumor = i;

        var node = new DNode { Text = "«" + _rumors[i] + "»" };
        node.Choices.Add(new DChoice { Text = "А ещё что-нибудь?", Action = "rumor" });
        node.Choices.Add(new DChoice { Text = "Другой вопрос", Next = "start" });
        node.Choices.Add(new DChoice { Text = "До свидания", Action = "close" });
        ShowNode(node);
    }
}
