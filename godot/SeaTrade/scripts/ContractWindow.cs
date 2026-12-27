using Godot;
using SeaTradeSimulator;
using System.Linq;
using System;

namespace SeaTrade;

/// <summary>Окно контрактов: доска порт-конторы, тихие заказы ключевого персонажа или журнал взятых контрактов.</summary>
public partial class ContractWindow : Control
{
    public enum Mode { Office, Bar, Log }

    private GameEngine _game;
    private Mode _mode;
    private Action _changed;
    private Action<string, bool> _notify;
    private Action _close;
    private string _title = "";

    private Label _head;
    private VBoxContainer _list;

    public void Setup(GameEngine game, Mode mode, string title, Action changed, Action<string, bool> notify, Action close)
    {
        _game = game;
        _mode = mode;
        _title = title;
        _changed = changed;
        _notify = notify;
        _close = close;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        var dim = new ColorRect { Color = new Color(0f, 0.04f, 0.09f, 0.6f), MouseFilter = MouseFilterEnum.Stop };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        center.OffsetTop = 104;
        AddChild(center);

        Color accent = _mode == Mode.Bar ? Gui.Red : Gui.Gold;
        PanelContainer panel = Gui.Panel(null, accent, 18f);
        center.AddChild(panel);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        panel.AddChild(v);

        var header = new HBoxContainer();
        v.AddChild(header);
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddChild(Gui.Text(_title, 30, accent));
        _head = Gui.Text("", 16, Gui.Muted, true);
        _head.CustomMinimumSize = new Vector2(740, 0);
        titles.AddChild(_head);
        header.AddChild(titles);
        Button closeButton = Gui.Btn("✕ Закрыть (Esc)", () => _close(), 18, Gui.Red);
        closeButton.SetMeta("tut", "close");
        header.AddChild(closeButton);

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(900, 400) };
        scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        v.AddChild(scroll);
        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(_list);

        Refresh();
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
        {
            GetViewport().SetInputAsHandled();
            _close();
        }
    }

    private void Do(ActionResult r)
    {
        if (!string.IsNullOrEmpty(r.Message)) _notify(r.Message, r.Ok);
        Refresh();
        _changed();
    }

    public void Refresh()
    {
        if (_list == null) return;
        foreach (Node child in _list.GetChildren())
        {
            _list.RemoveChild(child);
            child.QueueFree();
        }

        int npc = GameEngine.NpcAtPort(_game.PortIndex);
        if (_mode == Mode.Log)
        {
            _head.Text = $"Взято {_game.Active.Count} из {GameEngine.MaxActiveContracts}. Выполнено: {_game.ContractsDone}, провалено: {_game.ContractsFailed}. Груз везёте сами, сдаёте в порту назначения.";
            if (_game.Active.Count == 0)
            {
                _list.AddChild(Gui.Text("Контрактов нет. Загляните в порт-контору или в бар.", 20, Gui.Muted));
            }
            foreach (Contract c in _game.Active) _list.AddChild(Card(c, active: true));
            return;
        }

        if (_mode == Mode.Office)
        {
            _head.Text = $"Честные заказы клерка. Взято {_game.Active.Count(x => !x.Illegal)} из {_game.HonestLimit}. Выполнение повышает репутацию торговца.";
        }
        else
        {
            KeyNpc who = GameEngine.KeyNpcs[npc];
            int trust = _game.Trust(npc);
            string next = trust >= 100 ? "высшая ступень"
                : $"следующая ступень на {(trust / 20 + 1) * 20}: " + (trust / 20) switch
                {
                    0 => "особые заказы",
                    1 => "дорогие контракты",
                    2 => "редкие товары по знакомству",
                    3 => "секретные сведения",
                    _ => "последнее дело",
                };
            _head.Text = $"{who.Name}, {who.Title}. Доверие {trust}/100 ({next}). Провал контракта доверие снижает.";
            if (_game.GregorCold && npc == 2)
            {
                _list.AddChild(Gui.Text("Грегор слышал, что вы дружны с Элизой. Порох он теперь продаёт дороже.", 17, Gui.Red, true));
            }
            if (trust >= 80)
            {
                Label secret = Gui.Text("«" + GameEngine.Secret(npc) + "»", 17, Gui.Cream, true);
                secret.CustomMinimumSize = new Vector2(860, 0);
                _list.AddChild(secret);
            }
        }

        var offers = _game.OffersHere(_mode == Mode.Bar);
        if (_mode != Mode.Bar)
        {
            Label note = Gui.Text(_game.ClerkNote, 16, Gui.Muted, true);
            note.CustomMinimumSize = new Vector2(860, 0);
            _list.AddChild(note);
        }
        if (offers.Count == 0)
        {
            _list.AddChild(Gui.Text("Пока предложений нет. Загляните через несколько суток.", 20, Gui.Muted));
        }
        foreach (Contract c in offers) _list.AddChild(Card(c, active: false));
    }

    private Control Card(Contract c, bool active)
    {
        Color border = c.Illegal ? Gui.Red : Color.FromHtml("34506b");
        PanelContainer card = Gui.Panel(Color.FromHtml("14304a"), border, 12f);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        card.AddChild(row);

        var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        info.AddThemeConstantOverride("separation", 3);
        string giver = c.Giver < 0 ? "клерк" : GameEngine.KeyNpcs[c.Giver].Name;
        info.AddChild(Gui.Text($"{c.Title}  ·  {giver}" + (c.Illegal ? "  ·  нелегально" : ""), 21, c.Illegal ? Gui.Red : Gui.Gold));
        Label text = Gui.Text(c.Text, 16, Gui.Cream, true);
        text.CustomMinimumSize = new Vector2(560, 0);
        info.AddChild(text);

        string when = active
            ? $"до дня {c.Deadline} (осталось {Math.Max(0, c.Deadline - _game.Day)} сут.)"
            : $"срок {c.Allow} сут. с момента, как возьмёте";
        if (c.RivalDay > 0)
        {
            when += _game.RivalWasFirst(c) ? "  ·  соперник успел раньше" : $"  ·  обгоните соперника до дня {c.RivalDay}";
        }
        info.AddChild(Gui.Text($"{c.Tons} т «{GameEngine.Goods[c.Good].Name}» в {GameEngine.Into(c.To)}  ·  {when}", 16, Gui.Muted));
        info.AddChild(Gui.Text($"Условие: {c.Condition}" + (c.Dangerous ? "  ·  путь через пиратские воды" : ""), 15, Gui.Muted));
        row.AddChild(info);

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(190, 0) };
        side.AddThemeConstantOverride("separation", 6);
        Label reward = Gui.Text($"Награда {c.Reward}", 22, Gui.Green);
        reward.HorizontalAlignment = HorizontalAlignment.Center;
        side.AddChild(reward);
        Label fine = Gui.Text($"штраф {c.Penalty}", 15, Gui.Red);
        fine.HorizontalAlignment = HorizontalAlignment.Center;
        side.AddChild(fine);

        if (active)
        {
            string problem = _game.DeliveryProblem(c);
            Button deliver = Gui.Btn("Сдать груз", () => Do(_game.DeliverContract(c.Id)), 17, Gui.Green);
            deliver.SetMeta("tut", "deliver");
            deliver.Disabled = problem != null;
            deliver.TooltipText = problem ?? "Груз уйдёт заказчику, награда ваша";
            side.AddChild(deliver);
            if (problem != null)
            {
                Label why = Gui.Text(problem, 13, Gui.Muted, true);
                why.HorizontalAlignment = HorizontalAlignment.Center;
                why.CustomMinimumSize = new Vector2(190, 0);
                side.AddChild(why);
            }
            side.AddChild(Gui.Btn("Отказаться", () => Do(_game.AbandonContract(c.Id)), 15, Gui.Red));
        }
        else
        {
            Button take = Gui.Btn("Взять", () => Do(_game.AcceptContract(c.Id)), 18, c.Illegal ? Gui.Red : Gui.Gold);
            take.SetMeta("tut", "take");
            bool clerkFull = !c.Illegal && _game.Active.Count(x => !x.Illegal) >= _game.HonestLimit;
            take.Disabled = clerkFull || _game.Active.Count >= GameEngine.MaxActiveContracts;
            if (take.Disabled) take.TooltipText = clerkFull ? "Сначала сдайте прежний заказ клерка" : $"Уже взято {GameEngine.MaxActiveContracts} контракта";
            side.AddChild(take);
        }
        row.AddChild(side);
        return card;
    }
}
