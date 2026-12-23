using Godot;
using SeaTradeSimulator;
using System;
using System.Collections.Generic;

namespace SeaTrade;

/// <summary>Стартовое меню: заставка, выбор судна, имена судна и капитана.</summary>
public partial class StartMenu : CanvasLayer
{
    public event Action<ShipKind, string, string> StartRequested;

    private record Card(ShipKind Kind, string Title, string Stats, string Info);

    private static readonly Card[] Cards =
    {
        new(ShipKind.Sloop, "Торговый шлюп", "трюм 30 т · тайник 5 т · осадка 2 · корпус 100",
            "Орудий нет. Быстрый и мелкосидящий: заходит в любые порты, а от пиратов только уходит."),
        new(ShipKind.Frigate, "Военный фрегат", "трюм 20 т · тайник 8 т · осадка 4 · корпус 140",
            "Мощь залпа 54, 6 залпов. Отобьётся от большинства пиратов."),
        new(ShipKind.Galleon, "Тяжёлый галеон", "трюм 40 т · тайник 6 т · осадка 7 · корпус 180",
            "Мощь залпа 128, 10 залпов. Огромный трюм, но в мелкие порты (Тихая Бухта, Призрачный Рейд) не войдёт."),
    };

    private ShipKind _selected = ShipKind.Frigate;
    private readonly Dictionary<ShipKind, PanelContainer> _panels = new();
    private LineEdit _shipName;
    private LineEdit _captainName;
    private Control _rules;

    public override void _Ready()
    {
        Layer = 5;
        Build();
        Select(_selected);
    }

    private void Build()
    {
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(center);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 18);
        center.AddChild(column);

        Label title = Gui.Text("М О Р С К О Й   Т О Р Г О В Е Ц", 54, Gui.Gold);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        Gui.Outline(title, 14);
        column.AddChild(title);

        Label subtitle = Gui.Text("Верните долг Грэю: 4500 золота частями за 45 суток. Выберите судно.", 22, Gui.Cream);
        subtitle.HorizontalAlignment = HorizontalAlignment.Center;
        Gui.Outline(subtitle, 8);
        column.AddChild(subtitle);

        var cards = new HBoxContainer();
        cards.AddThemeConstantOverride("separation", 22);
        cards.Alignment = BoxContainer.AlignmentMode.Center;
        column.AddChild(cards);
        foreach (Card card in Cards)
        {
            cards.AddChild(BuildCard(card));
        }

        var names = new HBoxContainer();
        names.AddThemeConstantOverride("separation", 16);
        names.Alignment = BoxContainer.AlignmentMode.Center;
        column.AddChild(names);
        names.AddChild(Gui.Text("Судно:", 20));
        _shipName = NameEdit("Ласточка");
        names.AddChild(_shipName);
        names.AddChild(Gui.Text("Капитан:", 20));
        _captainName = NameEdit("Беринг");
        names.AddChild(_captainName);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 16);
        buttons.Alignment = BoxContainer.AlignmentMode.Center;
        column.AddChild(buttons);
        Button start = Gui.Btn("Начать плавание", OnStart, 26);
        start.CustomMinimumSize = new Vector2(320, 58);
        buttons.AddChild(start);
        Button rules = Gui.Btn("Правила", ShowRules, 22, Gui.Sea);
        rules.CustomMinimumSize = new Vector2(180, 58);
        buttons.AddChild(rules);
    }

    private PanelContainer BuildCard(Card card)
    {
        PanelContainer panel = Gui.Panel(null, Gui.Muted, 16f);
        panel.CustomMinimumSize = new Vector2(330, 0);
        _panels[card.Kind] = panel;

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 8);
        panel.AddChild(v);

        v.AddChild(Gui.Text(card.Title, 26, Gui.Gold));
        v.AddChild(new ShipPreview { Kind = card.Kind, PreviewScale = card.Kind == ShipKind.Galleon ? 1.35f : 1.7f });
        v.AddChild(Gui.Text(card.Stats, 16, Gui.Sea));
        Label info = Gui.Text(card.Info, 16, Gui.Cream, true);
        info.CustomMinimumSize = new Vector2(300, 70);
        v.AddChild(info);
        ShipKind kind = card.Kind;
        v.AddChild(Gui.Btn("Выбрать", () => Select(kind), 18));
        return panel;
    }

    private static LineEdit NameEdit(string fallback)
    {
        var edit = new LineEdit { Text = fallback, PlaceholderText = fallback, CustomMinimumSize = new Vector2(230, 42) };
        edit.AddThemeFontSizeOverride("font_size", 20);
        edit.AddThemeColorOverride("font_color", Gui.Cream);
        edit.AddThemeStyleboxOverride("normal", Gui.Box(new Color(0f, 0f, 0f, 0.4f), Gui.Muted, 8, 2, 8));
        edit.AddThemeStyleboxOverride("focus", Gui.Box(new Color(0f, 0f, 0f, 0.5f), Gui.Gold, 8, 2, 8));
        return edit;
    }

    private void Select(ShipKind kind)
    {
        _selected = kind;
        foreach (var pair in _panels)
        {
            bool on = pair.Key == kind;
            pair.Value.AddThemeStyleboxOverride("panel",
                Gui.Box(Gui.PanelBg, on ? Gui.Gold : Gui.Muted, 12, on ? 4 : 2, 16f, true));
        }
    }

    private void OnStart()
    {
        string ship = string.IsNullOrWhiteSpace(_shipName.Text) ? "Ласточка" : _shipName.Text.Trim();
        string captain = string.IsNullOrWhiteSpace(_captainName.Text) ? "Беринг" : _captainName.Text.Trim();
        StartRequested?.Invoke(_selected, ship, captain);
    }

    private void ShowRules()
    {
        if (_rules != null) return;
        const string text =
            "• Покупайте товар там, где он дёшев, и продавайте там, где дорог.\n" +
            "• Выходите в плавание по маршрутам между портами: нажмите на порт на карте.\n" +
            "• В пути бывают шторма (выбираете тактику капитана) и пираты.\n" +
            "• Орудия есть только у фрегата и галеона.\n" +
            "• Шёлк, порох, реликвии, настойки и камни — контрабанда: в некоторых портах их не продают открыто.\n" +
            "• Перед заходом в порт стража может обыскать трюм. Прячьте груз в тайник, платите штраф, давайте взятку или вырывайтесь.\n" +
            "• Подозрение растёт после находок; слухи в барах подсказывают, где скоро изменятся цены.\n" +
            "• Галеон в мелком порту встаёт на рейде: шлюпки стоят 40 золота.\n" +
            "• Провизия тратится каждые сутки в пути, корпус чинят в порту.\n" +
            "• Стартовый капитал: 400 золота.\n" +
            "• Сюжет в трёх главах (1–15, 16–30, 31+ сутки). Долг платится частями в Порт-конторе Лунной Гавани: 300 к 10-м, 600 к 20-м, 900 к 30-м и 2700 к 45-м суткам. Вторая просрочка: конец игры. Команде платят за каждые сутки в море.\n" +
            "• Собрать деньги мало: нужно вернуться в Лунную Гавань и расплатиться в Порт-конторе (если деньги собраны, Грэй ждёт ещё 3 суток после срока).\n" +
            "• В главе III выберите путь: честный капитан (Борис), «Чёрная Вдова» (Элиза) или сделка со стражей (Вера). От пути зависит концовка.\n" +
            "• На верфи есть улучшения корабля: корпус, паруса, тайник, орудия. Каждое покупается один раз.\n" +
            "• В море бывают встречи: брошенные корабли, торговцы, острова, ложные сигналы бедствия. У каждой есть выбор.";
        _rules = Modal.Create("Правила", text, Gui.Sea, new[]
        {
            new Modal.Choice("Понятно", () =>
            {
                _rules.QueueFree();
                _rules = null;
            }),
        }, 640f);
        AddChild(_rules);
    }
}
