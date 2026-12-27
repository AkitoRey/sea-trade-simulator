using Godot;
using SeaTradeSimulator;
using System;

namespace SeaTrade;

/// <summary>
/// Город как место: улица с пятью зданиями (рынок, верфь, бар, лавка, контора), небо, погода и пришвартованный корабль.
/// Клик по зданию открывает разговор с жителем. Всё нарисовано кодом.
/// </summary>
public partial class TownScene : Control
{
    private sealed record TownTheme(Color SkyTop, Color SkyBottom, Color Ground, Color[] Walls, Color[] Roofs, Color Window, string Weather, bool Moon);

    private static Color H(string hex) => Color.FromHtml(hex);

    private static readonly TownTheme[] Themes =
    {
        // 0 Лунная Гавань: сиреневые сумерки и синие крыши
        new(H("2b3a67"), H("c8a8d8"), H("6b7488"),
            new[] { H("e8e1d0"), H("d9cfb8"), H("eadfc9"), H("ddd3bf"), H("e6dccb") },
            new[] { H("3b5d8f"), H("2f4a74"), H("4a6fa0"), H("35557f"), H("2c4467") }, H("ffe08a"), "none", true),
        // 1 Штормград: серый камень, дождь
        new(H("2f3b4a"), H("7b8794"), H("5a626d"),
            new[] { H("8d949c"), H("7f8790"), H("9aa1a8"), H("858c95"), H("939aa2") },
            new[] { H("3a3f47"), H("2f343b"), H("454b54"), H("383e46"), H("30353c") }, H("ffd27a"), "rain", false),
        // 2 Янтарный Мыс: тёплое золото, терракота
        new(H("e59a4c"), H("f7d58c"), H("c9a36a"),
            new[] { H("f1d9a6"), H("e9c98a"), H("f4dfb5"), H("ecd096"), H("f0d5a0") },
            new[] { H("b5532c"), H("a34824"), H("c25f34"), H("9a4122"), H("b05030") }, H("fff0b0"), "none", false),
        // 3 Железный Утёс: тёмный камень, ржавые крыши
        new(H("6b7078"), H("c9b9a6"), H("4d4a47"),
            new[] { H("6f6a66"), H("5f5b57"), H("7a746f"), H("67625e"), H("736e69") },
            new[] { H("8a4a2a"), H("7a3f22"), H("9a5532"), H("703a1f"), H("834527") }, H("ffb35c"), "none", false),
        // 4 Тихая Бухта: светлая бирюза
        new(H("6ec6d8"), H("d8f1e6"), H("c2d4a3"),
            new[] { H("cfe8d5"), H("bfe0d0"), H("d9efdc"), H("c5e3cd"), H("d4ecd9") },
            new[] { H("2e8b83"), H("277a73"), H("379a92"), H("23706a"), H("31857e") }, H("fff2b8"), "none", false),
        // 5 Призрачный Рейд: туман и зелёный свет окон
        new(H("2a2340"), H("6a5a8a"), H("3f3a52"),
            new[] { H("7c7396"), H("6e6588"), H("857c9f"), H("756c8f"), H("807898") },
            new[] { H("28233b"), H("211d33"), H("302a45"), H("1d1a2e"), H("26213a") }, H("9cffb0"), "fog", true),
    };

    private GameEngine _game;
    private Action _changed;
    private Action<string, bool> _notify;
    private Action _close;

    private int _port;
    private Npc[] _npcs;
    private TownTheme _theme;
    private readonly Rect2[] _rects = new Rect2[5];
    private readonly Label[] _plaqueName = new Label[5];
    private readonly Label[] _plaqueNpc = new Label[5];
    private float _baseY, _streetBottom;
    private Vector2 _lastSize = Vector2.Zero;
    private float _time;
    private int _hover = -1;

    private Label _title, _sub, _hint, _shipLabel;
    private DialogueWindow _dialogue;
    private PortWindow _shop;
    private Npc _talking;
    private ContractWindow _contracts;

    /// <summary>Открыт разговор, лавка или трюм: верхней панели в это время не место.</summary>
    public bool Talking => _dialogue != null || _shop != null || _contracts != null;
    private Rect2 _shipRect;

    public void Setup(GameEngine game, Action changed, Action<string, bool> notify, Action close)
    {
        _game = game;
        _changed = changed;
        _notify = notify;
        _close = close;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _port = _game.PortIndex;
        _npcs = TownData.For(_port);
        _theme = Themes[_port];

        _title = Gui.Text("", 56, Gui.Cream);
        Gui.Outline(_title, 14);
        _title.HorizontalAlignment = HorizontalAlignment.Center;
        _title.AnchorRight = 1f;
        _title.OffsetTop = 96;
        _title.OffsetBottom = 162;
        _title.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_title);

        _sub = Gui.Text("", 22, Gui.Cream);
        Gui.Outline(_sub, 8);
        _sub.HorizontalAlignment = HorizontalAlignment.Center;
        _sub.AnchorRight = 1f;
        _sub.OffsetTop = 162;
        _sub.OffsetBottom = 192;
        _sub.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_sub);

        _hint = Gui.Text("", 19, Gui.Gold);
        Gui.Outline(_hint, 8);
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        _hint.AnchorRight = 1f;
        _hint.OffsetTop = 194;
        _hint.OffsetBottom = 222;
        _hint.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_hint);

        Button leave = Gui.Btn("Отплыть", () => _close(), 22);
        leave.AnchorLeft = 1f;
        leave.AnchorRight = 1f;
        leave.OffsetLeft = -190;
        leave.OffsetRight = -16;
        leave.OffsetTop = 100;
        leave.OffsetBottom = 150;
        leave.SetMeta("tut", "leave");
        AddChild(leave);

        for (int i = 0; i < 5; i++)
        {
            _plaqueName[i] = Gui.Text(TownData.BuildingName(_npcs[i].Kind, _port), 19, Gui.Cream);
            Gui.Outline(_plaqueName[i], 9);
            _plaqueName[i].HorizontalAlignment = HorizontalAlignment.Center;
            _plaqueName[i].MouseFilter = MouseFilterEnum.Ignore;
            AddChild(_plaqueName[i]);

            _plaqueNpc[i] = Gui.Text($"{_npcs[i].Role}\n{_npcs[i].Name}", 14, Gui.Muted);
            Gui.Outline(_plaqueNpc[i], 6);
            _plaqueNpc[i].HorizontalAlignment = HorizontalAlignment.Center;
            _plaqueNpc[i].MouseFilter = MouseFilterEnum.Ignore;
            AddChild(_plaqueNpc[i]);
        }

        _shipLabel = Gui.Text(_game.Ship.Name, 20, Gui.Gold);
        Gui.Outline(_shipLabel, 8);
        _shipLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _shipLabel.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_shipLabel);

        Refresh();
        Layout();
    }

    public void Refresh()
    {
        if (_title == null) return;
        PortInfo here = _game.CurrentPort;
        _title.Text = here.Port.Name;
        _sub.Text = $"глубина {here.Depth}  ·  день {_game.Day} из {GameEngine.MaxDay}  ·  пошлина {_game.DutyPerTon(_game.PortIndex):0.#} за т" +
                    (GameEngine.BannedGoods(_game.PortIndex).Count > 0 ? $"  ·  стража начеку, запрещено: {Gui.BanList(_game.PortIndex)}" : "");
        _sub.AddThemeColorOverride("font_color", here.Port.BansContraband ? Color.FromHtml("ff9b94") : Gui.Cream);
        UpdateHint();
        _shop?.Refresh();
        _contracts?.Refresh();
    }

    // ---------- раскладка ----------
    private void Layout()
    {
        Vector2 s = Size;
        _lastSize = s;
        _baseY = s.Y * 0.60f;
        _streetBottom = s.Y * 0.80f;

        float margin = Mathf.Max(24f, s.X * 0.03f);
        float gap = Mathf.Max(18f, s.X * 0.018f);
        float bw = (s.X - margin * 2f - gap * 4f) / 5f;
        float[] heights = { 0.95f, 1.02f, 1.12f, 0.92f, 1.0f };
        float baseH = Mathf.Min(bw * 1.3f, s.Y * 0.36f);

        for (int i = 0; i < 5; i++)
        {
            float bh = baseH * heights[i];
            _rects[i] = new Rect2(margin + i * (bw + gap), _baseY - bh, bw, bh);

            _plaqueName[i].Position = new Vector2(_rects[i].Position.X - gap * 0.4f, _baseY + 8f);
            _plaqueName[i].Size = new Vector2(bw + gap * 0.8f, 32f);
            _plaqueNpc[i].Position = new Vector2(_rects[i].Position.X - gap * 0.4f, _baseY + 38f);
            _plaqueNpc[i].Size = new Vector2(bw + gap * 0.8f, 40f);
        }

        _shipLabel.Position = new Vector2(s.X * 0.72f - 180f, s.Y * 0.945f);
        _shipLabel.Size = new Vector2(360f, 28f);
        // кораблик: нижняя часть экрана вокруг корпуса и мачт (ниже подписей зданий)
        _shipRect = new Rect2(s.X * 0.72f - 180f, _baseY + 80f, 360f, s.Y - _baseY - 80f);
    }

    // ---------- ввод ----------
    private int HitTest(Vector2 p)
    {
        for (int i = 0; i < 5; i++)
        {
            // зона клика: здание целиком вместе с подписями под ним
            Rect2 r = _rects[i];
            if (new Rect2(r.Position - new Vector2(16f, 0f), r.Size + new Vector2(32f, 70f)).HasPoint(p)) return i;
        }
        return -1;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion mm)
        {
            int over = HitTest(mm.Position);
            SetHover(over);
            if (over < 0)
            {
                bool onShip = _shipRect.HasPoint(mm.Position);
                MouseDefaultCursorShape = onShip ? CursorShape.PointingHand : CursorShape.Arrow;
                _shipLabel.Text = onShip ? $"{_game.Ship.Name}: заглянуть в трюм" : _game.Ship.Name;
            }
        }
        else if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            int i = HitTest(mb.Position);
            if (i >= 0) OpenNpc(i);
            else if (_shipRect.HasPoint(mb.Position)) ShowHold();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (_shop != null && @event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            GetViewport().SetInputAsHandled();
            CloseShop();
        }
    }

    private void SetHover(int i)
    {
        if (i == _hover) return;
        if (_hover >= 0) _plaqueName[_hover].AddThemeColorOverride("font_color", Gui.Cream);
        _hover = i;
        if (_hover >= 0) _plaqueName[_hover].AddThemeColorOverride("font_color", Gui.Gold);
        MouseDefaultCursorShape = i >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
        UpdateHint();
    }

    private void UpdateHint()
    {
        if (_hint == null) return;
        _hint.Text = _hover >= 0
            ? $"{TownData.BuildingName(_npcs[_hover].Kind, _port)}: {_npcs[_hover].Role} {_npcs[_hover].Name}. Нажми, чтобы зайти"
            : "Нажми на здание, чтобы зайти, или на корабль, чтобы заглянуть в трюм";
    }

    // ---------- подсветка для обучения ----------
    /// <summary>Где на экране здание ("b_Market") или корабль ("ship"); пусто, если открыто окно.</summary>
    public Rect2? TutorialRect(string key)
    {
        if (Talking) return null;
        if (key == "ship") return _shipRect;
        for (int i = 0; i < 5; i++)
            if (key == $"b_{_npcs[i].Kind}") return _rects[i];
        return null;
    }

    // ---------- трюм ----------
    private void ShowHold()
    {
        if (Talking) return;
        _shop = new PortWindow();
        _shop.Setup(_game, _changed, _notify, CloseShop, PortWindow.Section.Hold, $"«{_game.Ship.Name}»");
        AddChild(_shop);
    }

    // ---------- разговоры и торговля ----------
    private void OpenNpc(int i)
    {
        if (_dialogue != null || _shop != null) return;
        _talking = _npcs[i];
        _dialogue = new DialogueWindow();
        _dialogue.Setup(_talking, TownData.BuildingName(_talking.Kind, _port),
            Dialogues.Build(_talking, _port, _game), Dialogues.RumorsFor(_talking, _game), OnDialogueAction, CloseDialogue);
        AddChild(_dialogue);
    }

    private void CloseDialogue()
    {
        if (_dialogue == null) return;
        _dialogue.QueueFree();
        _dialogue = null;
        _talking = null;
    }

    private void OnDialogueAction(string action)
    {
        if (action == "shop" && _talking != null) OpenShop(_talking.Kind);
        else if (action == "board") OpenContracts(ContractWindow.Mode.Office);
        else if (action == "deals") OpenContracts(ContractWindow.Mode.Bar);
        else if (action == "interim")
        {
            ActionResult r = _game.PayInterim();
            _notify(r.Message, r.Ok);
            _changed();
        }
        else if (action == "settle")
        {
            ActionResult r = _game.Settle();
            _notify(r.Message, r.Ok);
            _changed();
            if (_game.IsOver) { CloseDialogue(); _close(); }
        }
        else if (action.StartsWith("pledge_"))
        {
            StoryPath path = action == "pledge_honest" ? StoryPath.Honest : action == "pledge_widow" ? StoryPath.Widow : StoryPath.Deal;
            ActionResult r = _game.MakePledge(path);
            _notify(r.Ok ? "Выбор сделан" : r.Message, r.Ok);
            _changed();
        }
        else if (action == "calm")
        {
            ActionResult r = _game.CalmGuards();
            _notify(r.Message, r.Ok);
            _changed();
        }
    }

    private void OpenShop(BuildingKind kind)
    {
        if (_shop != null) return;
        PortWindow.Section section = kind switch
        {
            BuildingKind.Market => PortWindow.Section.Market,
            BuildingKind.Shipyard => PortWindow.Section.Shipyard,
            _ => PortWindow.Section.Store,
        };
        _shop = new PortWindow();
        _shop.Setup(_game, _changed, _notify, CloseShop, section, TownData.BuildingName(kind, _port));
        if (_dialogue != null) _dialogue.Suspended = true;
        AddChild(_shop);
    }

    private void OpenContracts(ContractWindow.Mode mode)
    {
        if (_contracts != null || _shop != null) return;
        string title = mode == ContractWindow.Mode.Office ? "Порт-контора: заказы" : $"{TownData.BuildingName(BuildingKind.Bar, _port)}: тихие дела";
        _contracts = new ContractWindow();
        _contracts.Setup(_game, mode, title, _changed, _notify, CloseContracts);
        if (_dialogue != null) _dialogue.Suspended = true;
        AddChild(_contracts);
    }

    private void CloseContracts()
    {
        if (_contracts == null) return;
        _contracts.QueueFree();
        _contracts = null;
        if (_dialogue != null) _dialogue.Suspended = false;
        _changed();
    }

    private void CloseShop()
    {
        if (_shop == null) return;
        _shop.QueueFree();
        _shop = null;
        if (_dialogue != null) _dialogue.Suspended = false;
        _changed();
    }

    // ---------- анимация ----------
    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (Size.X < 50f || Size.Y < 50f)
        {
            // на случай, если контейнер не растянул сцену: берём размер окна игры
            Position = Vector2.Zero;
            Size = GetViewportRect().Size;
        }
        if (Size != _lastSize) Layout();
        QueueRedraw();
    }

    private static Color A(Color c, float a) => new(c.R, c.G, c.B, a);

    // ---------- рисование ----------
    public override void _Draw()
    {
        if (_theme == null) return;
        float w = Size.X, h = Size.Y;

        DrawSky(w);
        DrawHills(w);

        // тротуар и мостовая
        DrawRect(new Rect2(0, _baseY, w, _streetBottom - _baseY), _theme.Ground);
        float streetH = _streetBottom - _baseY;
        for (int r = 0; r < 5; r++)
        {
            float y = _baseY + 14f + r * streetH / 5f;
            DrawLine(new Vector2(0, y), new Vector2(w, y), A(_theme.Ground.Darkened(0.35f), 0.35f), 1.5f);
            for (float x = (r % 2) * 45f; x < w; x += 90f)
            {
                DrawLine(new Vector2(x, y), new Vector2(x, y + streetH / 5f), A(_theme.Ground.Darkened(0.35f), 0.3f), 1.5f);
            }
        }
        DrawRect(new Rect2(0, _baseY - 4f, w, 9f), _theme.Ground.Darkened(0.3f));

        for (int i = 0; i < 5; i++)
        {
            DrawBuilding(i, _rects[i], i == _hover);
        }

        DrawLamps(w);
        if (_game.CurrentPort.Port.BansContraband)
        {
            DrawGuard(new Vector2(w * 0.022f, _baseY + streetH * 0.62f), 1.1f);
            DrawGuard(new Vector2(w * 0.978f, _baseY + streetH * 0.62f), 1.1f);
        }

        DrawHarbor(w, h);
        DrawGulls(w, h);
        DrawWeather(w, h);
    }

    private void DrawSky(float w)
    {
        DrawPolygon(
            new[] { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, _baseY), new Vector2(0, _baseY) },
            new[] { _theme.SkyTop, _theme.SkyTop, _theme.SkyBottom, _theme.SkyBottom });

        // солнце или луна
        Vector2 body = new(w * 0.86f, _baseY * 0.28f);
        Color glow = _theme.Moon ? new Color(0.9f, 0.92f, 1f) : new Color(1f, 0.95f, 0.7f);
        for (int k = 4; k >= 1; k--)
        {
            DrawCircle(body, 34f + k * 16f, A(glow, 0.05f));
        }
        DrawCircle(body, 34f, _theme.Moon ? new Color(0.94f, 0.95f, 1f) : new Color(1f, 0.93f, 0.6f));
        if (_theme.Moon)
        {
            DrawCircle(body + new Vector2(-10, -6), 7f, new Color(0.8f, 0.82f, 0.92f));
            DrawCircle(body + new Vector2(8, 10), 5f, new Color(0.8f, 0.82f, 0.92f));
        }

        // облака
        bool stormy = _theme.Weather == "rain";
        Color cloud = stormy ? new Color(0.28f, 0.31f, 0.37f, 0.75f) : new Color(1f, 1f, 1f, 0.38f);
        for (int i = 0; i < 5; i++)
        {
            float x = Mathf.PosMod(_time * (6f + i * 2.5f) + i * (w / 5f), w + 400f) - 200f;
            float y = _baseY * (0.12f + i * 0.1f);
            DrawCircle(new Vector2(x, y), 30f, cloud);
            DrawCircle(new Vector2(x + 34f, y - 12f), 38f, cloud);
            DrawCircle(new Vector2(x + 76f, y), 30f, cloud);
            DrawCircle(new Vector2(x + 38f, y + 8f), 32f, cloud);
        }
    }

    private void DrawHills(float w)
    {
        for (int layer = 0; layer < 2; layer++)
        {
            var pts = new System.Collections.Generic.List<Vector2>();
            for (float x = 0; x <= w + 40f; x += 40f)
            {
                float y = _baseY - 80f - layer * 20f
                          - 38f * Mathf.Sin(x * 0.004f + _port * 1.7f + layer)
                          - 22f * Mathf.Sin(x * 0.011f + layer * 2f);
                pts.Add(new Vector2(x, y));
            }
            pts.Add(new Vector2(w + 40f, _baseY));
            pts.Add(new Vector2(0, _baseY));
            DrawColoredPolygon(pts.ToArray(), _theme.SkyBottom.Lerp(_theme.Ground, 0.55f + layer * 0.15f).Darkened(0.15f * (layer + 1)));
        }
    }

    // ---------- здание ----------
    private void DrawBuilding(int i, Rect2 baseRect, bool hover)
    {
        BuildingKind kind = _npcs[i].Kind;
        Rect2 r = hover ? new Rect2(baseRect.Position + new Vector2(0f, -7f), baseRect.Size) : baseRect;
        float x = r.Position.X, y = r.Position.Y, w = r.Size.X, h = r.Size.Y;
        float cx = x + w / 2f;
        Color wall = _theme.Walls[i];
        Color roof = _theme.Roofs[i];
        float roofH = h * 0.30f;
        float wy = y + roofH;
        float wallH = h - roofH;
        float baseline = baseRect.End.Y;

        DrawRect(new Rect2(x + 8f, baseline - 3f, w, 14f), new Color(0f, 0f, 0f, 0.22f));

        // стены
        DrawRect(new Rect2(x, wy, w, wallH), wall);
        for (float yy = wy + 26f; yy < baseline - 6f; yy += 26f)
        {
            DrawLine(new Vector2(x, yy), new Vector2(x + w, yy), wall.Darkened(0.12f), 1.5f);
        }
        DrawRect(new Rect2(x, wy, w, wallH), wall.Darkened(0.4f), false, 3f);

        // крыша
        Vector2 apex = new(cx, y);
        Vector2 left = new(x - 16f, wy);
        Vector2 right = new(x + w + 16f, wy);
        DrawColoredPolygon(new[] { left, apex, right }, roof);
        foreach (float t in new[] { 0.3f, 0.55f, 0.8f })
        {
            float ly = y + roofH * t;
            float half = (cx - left.X) * t;
            DrawLine(new Vector2(cx - half, ly), new Vector2(cx + half, ly), roof.Darkened(0.25f), 2f);
        }
        DrawPolyline(new[] { left, apex, right, left }, hover ? Gui.Gold : roof.Darkened(0.45f), hover ? 4f : 3f);
        DrawRect(new Rect2(x - 16f, wy - 3f, w + 32f, 7f), roof.Darkened(0.3f));

        // чердачное окно
        float lit = kind == BuildingKind.Bar ? 0.75f + 0.25f * Mathf.Sin(_time * 7f + i * 2f) : 1f;
        Color glass = A(_theme.Window, hover ? 1f : 0.85f * lit);
        DrawCircle(new Vector2(cx, y + roofH * 0.62f), Mathf.Min(14f, w * 0.05f), roof.Darkened(0.5f));
        DrawCircle(new Vector2(cx, y + roofH * 0.62f), Mathf.Min(10f, w * 0.036f), glass);

        // окна по бокам от двери
        float ww = w * 0.17f;
        float wh = wallH * 0.20f;
        float wTop = wy + wallH * 0.38f;
        foreach (float wx in new[] { x + w * 0.11f, x + w * 0.72f })
        {
            DrawRect(new Rect2(wx - 4f, wTop - 4f, ww + 8f, wh + 8f), wall.Darkened(0.45f));
            DrawRect(new Rect2(wx, wTop, ww, wh), glass);
            DrawLine(new Vector2(wx + ww / 2f, wTop), new Vector2(wx + ww / 2f, wTop + wh), wall.Darkened(0.45f), 2f);
            DrawLine(new Vector2(wx, wTop + wh / 2f), new Vector2(wx + ww, wTop + wh / 2f), wall.Darkened(0.45f), 2f);
        }

        // дверь
        float dw = w * 0.21f;
        float dh = wallH * 0.48f;
        Color wood = new Color(0.36f, 0.23f, 0.13f);
        DrawRect(new Rect2(cx - dw / 2f - 4f, baseline - dh - 4f, dw + 8f, dh + 4f), wall.Darkened(0.45f));
        DrawRect(new Rect2(cx - dw / 2f, baseline - dh, dw, dh), wood);
        DrawLine(new Vector2(cx, baseline - dh), new Vector2(cx, baseline), wood.Darkened(0.4f), 2f);
        DrawCircle(new Vector2(cx + dw * 0.32f, baseline - dh * 0.45f), 3f, Gui.Gold);

        // вывеска над дверью
        float sy = wy + 10f;
        DrawLine(new Vector2(cx - 30f, sy - 6f), new Vector2(cx - 30f, sy + 2f), new Color(0.2f, 0.15f, 0.1f), 2f);
        DrawLine(new Vector2(cx + 30f, sy - 6f), new Vector2(cx + 30f, sy + 2f), new Color(0.2f, 0.15f, 0.1f), 2f);
        DrawRect(new Rect2(cx - 40f, sy, 80f, 48f), new Color(0.3f, 0.19f, 0.1f));
        DrawRect(new Rect2(cx - 40f, sy, 80f, 48f), hover ? Gui.Gold : new Color(0.55f, 0.38f, 0.2f), false, 3f);
        DrawIcon(kind, new Vector2(cx, sy + 24f));

        switch (kind)
        {
            case BuildingKind.Market: DrawMarketExtras(x, w, wy, wallH, baseline); break;
            case BuildingKind.Shipyard: DrawShipyardExtras(x, w, baseline); break;
            case BuildingKind.Bar: DrawBarExtras(x, w, y, roofH, wy, wallH, baseline, cx); break;
            case BuildingKind.Store: DrawStoreExtras(x, w, baseline); break;
            default: DrawOfficeExtras(x, w, y, cx, baseline, roof); break;
        }

        if (hover)
        {
            DrawRect(new Rect2(x - 3f, wy - 3f, w + 6f, wallH + 6f), A(Gui.Gold, 0.9f), false, 3f);
        }
    }

    private void DrawMarketExtras(float x, float w, float wy, float wallH, float baseline)
    {
        // полосатый навес
        float ay = wy + wallH * 0.28f;
        int stripes = 10;
        float sw = (w + 20f) / stripes;
        for (int k = 0; k < stripes; k++)
        {
            Color c = k % 2 == 0 ? new Color(0.82f, 0.23f, 0.2f) : new Color(0.96f, 0.93f, 0.84f);
            DrawRect(new Rect2(x - 10f + k * sw, ay, sw, 18f), c);
            DrawCircle(new Vector2(x - 10f + k * sw + sw / 2f, ay + 18f), sw / 2f, c);
        }
        // ящики с товаром
        for (int side = 0; side < 2; side++)
        {
            float bx = side == 0 ? x + w * 0.05f : x + w * 0.74f;
            DrawRect(new Rect2(bx, baseline - 30f, w * 0.2f, 30f), new Color(0.5f, 0.34f, 0.18f));
            DrawRect(new Rect2(bx, baseline - 30f, w * 0.2f, 30f), new Color(0.28f, 0.18f, 0.1f), false, 2f);
            Color fruit = side == 0 ? new Color(0.85f, 0.2f, 0.18f) : new Color(0.95f, 0.65f, 0.15f);
            for (int k = 0; k < 4; k++)
            {
                DrawCircle(new Vector2(bx + w * 0.2f * (k + 0.5f) / 4f, baseline - 34f), 8f, fruit);
            }
        }
    }

    private void DrawShipyardExtras(float x, float w, float baseline)
    {
        // стопка досок и бухта каната
        for (int k = 0; k < 4; k++)
        {
            DrawRect(new Rect2(x + w * 0.74f, baseline - 10f - k * 9f, w * 0.24f, 8f),
                k % 2 == 0 ? new Color(0.72f, 0.52f, 0.3f) : new Color(0.62f, 0.44f, 0.25f));
        }
        Vector2 coil = new(x + w * 0.12f, baseline - 14f);
        DrawCircle(coil, 15f, new Color(0.7f, 0.58f, 0.36f));
        DrawCircle(coil, 9f, new Color(0.45f, 0.35f, 0.2f));
        DrawCircle(coil, 4f, new Color(0.7f, 0.58f, 0.36f));
        // якорь у двери
        DrawArc(new Vector2(x + w * 0.2f, baseline - 28f), 14f, 0.05f * Mathf.Pi, 0.95f * Mathf.Pi, 12, new Color(0.25f, 0.27f, 0.3f), 4f);
        DrawLine(new Vector2(x + w * 0.2f, baseline - 60f), new Vector2(x + w * 0.2f, baseline - 14f), new Color(0.25f, 0.27f, 0.3f), 4f);
        DrawLine(new Vector2(x + w * 0.2f - 9f, baseline - 52f), new Vector2(x + w * 0.2f + 9f, baseline - 52f), new Color(0.25f, 0.27f, 0.3f), 4f);
    }

    private void DrawBarExtras(float x, float w, float y, float roofH, float wy, float wallH, float baseline, float cx)
    {
        // фонари у двери
        float flick = 0.85f + 0.15f * Mathf.Sin(_time * 9f);
        foreach (float lx in new[] { cx - w * 0.19f, cx + w * 0.19f })
        {
            Vector2 p = new(lx, wy + wallH * 0.52f);
            DrawCircle(p, 26f, new Color(1f, 0.7f, 0.25f, 0.10f * flick));
            DrawCircle(p, 14f, new Color(1f, 0.72f, 0.3f, 0.2f * flick));
            DrawRect(new Rect2(p.X - 5f, p.Y - 8f, 10f, 16f), new Color(1f, 0.82f, 0.4f, flick));
            DrawRect(new Rect2(p.X - 5f, p.Y - 8f, 10f, 16f), new Color(0.2f, 0.14f, 0.08f), false, 2f);
        }
        // труба и дым
        Vector2 chimney = new(x + w * 0.78f, y + roofH * 0.25f);
        DrawRect(new Rect2(chimney.X - 9f, chimney.Y - 26f, 18f, 40f), new Color(0.38f, 0.3f, 0.28f));
        for (int k = 0; k < 4; k++)
        {
            float t = Mathf.PosMod(_time * 0.45f + k * 0.25f, 1f);
            Vector2 p = new(chimney.X + Mathf.Sin(t * 6f + k) * 9f, chimney.Y - 30f - t * 80f);
            DrawCircle(p, 6f + t * 14f, new Color(0.85f, 0.85f, 0.88f, (1f - t) * 0.35f));
        }
        // бочка у стены
        DrawRect(new Rect2(x + w * 0.05f, baseline - 34f, 30f, 34f), new Color(0.45f, 0.29f, 0.15f));
        DrawLine(new Vector2(x + w * 0.05f, baseline - 24f), new Vector2(x + w * 0.05f + 30f, baseline - 24f), new Color(0.2f, 0.14f, 0.08f), 2.5f);
        DrawLine(new Vector2(x + w * 0.05f, baseline - 10f), new Vector2(x + w * 0.05f + 30f, baseline - 10f), new Color(0.2f, 0.14f, 0.08f), 2.5f);
    }

    private void DrawStoreExtras(float x, float w, float baseline)
    {
        // бочки и мешки
        for (int k = 0; k < 2; k++)
        {
            float bx = x + w * (0.06f + k * 0.12f);
            DrawRect(new Rect2(bx, baseline - 32f, 28f, 32f), new Color(0.5f, 0.33f, 0.17f));
            DrawLine(new Vector2(bx, baseline - 22f), new Vector2(bx + 28f, baseline - 22f), new Color(0.2f, 0.14f, 0.08f), 2.5f);
            DrawLine(new Vector2(bx, baseline - 9f), new Vector2(bx + 28f, baseline - 9f), new Color(0.2f, 0.14f, 0.08f), 2.5f);
        }
        for (int k = 0; k < 3; k++)
        {
            Vector2 p = new(x + w * (0.76f + k * 0.08f), baseline - 14f);
            DrawSetTransform(p, 0f, new Vector2(1f, 1.25f));
            DrawCircle(Vector2.Zero, 13f, new Color(0.82f, 0.72f, 0.5f));
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            DrawLine(p + new Vector2(-5f, -16f), p + new Vector2(5f, -16f), new Color(0.4f, 0.3f, 0.18f), 3f);
        }
    }

    private void DrawOfficeExtras(float x, float w, float y, float cx, float baseline, Color roof)
    {
        // флагшток с развевающимся флагом
        Vector2 top = new(cx, y - 44f);
        DrawLine(new Vector2(cx, y), top, new Color(0.3f, 0.22f, 0.14f), 3f);
        var flag = new Vector2[6];
        for (int k = 0; k <= 2; k++)
        {
            float f = k / 2f;
            float wave = Mathf.Sin(_time * 4f + k) * 3f;
            flag[k] = new Vector2(cx + 4f + f * 38f, top.Y + 2f + wave);
            flag[5 - k] = new Vector2(cx + 4f + f * 38f, top.Y + 22f + wave);
        }
        DrawColoredPolygon(flag, roof.Lightened(0.25f));
        // ступени
        DrawRect(new Rect2(cx - w * 0.17f, baseline - 8f, w * 0.34f, 8f), new Color(0.55f, 0.55f, 0.58f));
        DrawRect(new Rect2(cx - w * 0.14f, baseline - 15f, w * 0.28f, 7f), new Color(0.62f, 0.62f, 0.65f));
    }

    private void DrawIcon(BuildingKind kind, Vector2 c)
    {
        Color cream = Gui.Cream;
        Color ink = new(0.2f, 0.12f, 0.06f);
        switch (kind)
        {
            case BuildingKind.Market: // монета
                DrawCircle(c, 17f, Gui.Gold);
                DrawArc(c, 12f, 0f, Mathf.Tau, 24, Gui.Gold.Darkened(0.4f), 2.5f);
                DrawLine(c + new Vector2(-5f, 6f), c + new Vector2(5f, -6f), Gui.Gold.Darkened(0.4f), 3f);
                break;
            case BuildingKind.Shipyard: // якорь
                DrawArc(c + new Vector2(0f, -15f), 4f, 0f, Mathf.Tau, 12, cream, 2.5f);
                DrawLine(c + new Vector2(0f, -11f), c + new Vector2(0f, 14f), cream, 3.5f);
                DrawLine(c + new Vector2(-8f, -6f), c + new Vector2(8f, -6f), cream, 3.5f);
                DrawArc(c + new Vector2(0f, 3f), 12f, 0.05f * Mathf.Pi, 0.95f * Mathf.Pi, 14, cream, 3.5f);
                break;
            case BuildingKind.Bar: // кружка
                DrawRect(new Rect2(c + new Vector2(-11f, -9f), new Vector2(19f, 23f)), cream);
                DrawArc(c + new Vector2(8f, 3f), 7f, -Mathf.Pi / 2f, Mathf.Pi / 2f, 10, cream, 3.5f);
                DrawCircle(c + new Vector2(-7f, -10f), 5f, Colors.White);
                DrawCircle(c + new Vector2(-1f, -12f), 6f, Colors.White);
                DrawCircle(c + new Vector2(5f, -10f), 5f, Colors.White);
                break;
            case BuildingKind.Store: // каравай
                DrawSetTransform(c, 0f, new Vector2(1.45f, 1f));
                DrawCircle(Vector2.Zero, 13f, new Color(0.85f, 0.6f, 0.3f));
                DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                for (int k = -1; k <= 1; k++)
                {
                    DrawLine(c + new Vector2(k * 9f - 2f, -6f), c + new Vector2(k * 9f + 2f, 4f), new Color(0.6f, 0.38f, 0.16f), 2.5f);
                }
                break;
            default: // свиток
                DrawRect(new Rect2(c + new Vector2(-13f, -12f), new Vector2(26f, 24f)), cream);
                DrawRect(new Rect2(c + new Vector2(-16f, -16f), new Vector2(32f, 6f)), cream.Darkened(0.2f));
                DrawRect(new Rect2(c + new Vector2(-16f, 10f), new Vector2(32f, 6f)), cream.Darkened(0.2f));
                for (int k = 0; k < 3; k++)
                {
                    DrawLine(c + new Vector2(-8f, -6f + k * 6f), c + new Vector2(8f, -6f + k * 6f), ink, 2f);
                }
                break;
        }
    }

    // ---------- улица ----------
    private void DrawLamps(float w)
    {
        float y = _baseY + (_streetBottom - _baseY) * 0.9f;
        for (int i = 1; i < 5; i++)
        {
            float x = _rects[i].Position.X - (_rects[i].Position.X - _rects[i - 1].End.X) / 2f;
            DrawLine(new Vector2(x, y), new Vector2(x, y - 86f), new Color(0.12f, 0.12f, 0.14f), 4f);
            Vector2 lamp = new(x, y - 92f);
            float flick = 0.92f + 0.08f * Mathf.Sin(_time * 5f + i);
            DrawCircle(lamp, 28f, A(_theme.Window, 0.10f * flick));
            DrawCircle(lamp, 15f, A(_theme.Window, 0.22f * flick));
            DrawRect(new Rect2(lamp.X - 6f, lamp.Y - 9f, 12f, 18f), A(_theme.Window, flick));
            DrawRect(new Rect2(lamp.X - 6f, lamp.Y - 9f, 12f, 18f), new Color(0.12f, 0.12f, 0.14f), false, 2f);
        }
    }

    private void DrawGuard(Vector2 p, float s)
    {
        Color red = new(0.68f, 0.16f, 0.16f);
        DrawSetTransform(p, 0f, new Vector2(s, s));
        DrawLine(new Vector2(18f, 10f), new Vector2(18f, -88f), new Color(0.5f, 0.4f, 0.3f), 3f);                     // древко
        DrawColoredPolygon(new[] { new Vector2(18f, -100f), new Vector2(13f, -86f), new Vector2(23f, -86f) }, new Color(0.8f, 0.82f, 0.86f));
        DrawRect(new Rect2(-12f, -44f, 24f, 46f), red);                                                              // мундир
        DrawRect(new Rect2(-12f, -44f, 24f, 46f), red.Darkened(0.4f), false, 2f);
        DrawRect(new Rect2(-10f, 2f, 8f, 20f), new Color(0.2f, 0.2f, 0.25f));                                        // ноги
        DrawRect(new Rect2(2f, 2f, 8f, 20f), new Color(0.2f, 0.2f, 0.25f));
        DrawCircle(new Vector2(0f, -54f), 10f, new Color(0.9f, 0.72f, 0.55f));                                      // голова
        DrawColoredPolygon(Helmet(), new Color(0.62f, 0.64f, 0.7f));                                                 // шлем
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private static Vector2[] Helmet()
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.Pi + Mathf.Pi * i / 9f;
            pts[i] = new Vector2(Mathf.Cos(a) * 12f, -56f + Mathf.Sin(a) * 12f);
        }
        return pts;
    }

    // ---------- гавань внизу ----------
    private void DrawHarbor(float w, float h)
    {
        float quayTop = _streetBottom;
        DrawRect(new Rect2(0, quayTop, w, 16f), new Color(0.56f, 0.58f, 0.62f));
        DrawRect(new Rect2(0, quayTop, w, 4f), new Color(0.72f, 0.74f, 0.78f));
        for (float x = 70f; x < w; x += 230f)
        {
            DrawRect(new Rect2(x, quayTop - 12f, 12f, 14f), new Color(0.22f, 0.22f, 0.25f));
            DrawCircle(new Vector2(x + 6f, quayTop - 12f), 8f, new Color(0.22f, 0.22f, 0.25f));
        }

        // вода
        float seaTop = quayTop + 16f;
        Color deep = _port == 5 ? H("1c2a45") : _port == 1 ? H("1f3a52") : H("0f4b6e");
        Color shallow = _port == 4 ? H("3fa8b0") : _port == 2 ? H("3a9db0") : H("1d7396");
        DrawPolygon(
            new[] { new Vector2(0, seaTop), new Vector2(w, seaTop), new Vector2(w, h), new Vector2(0, h) },
            new[] { shallow, shallow, deep, deep });

        // корабль у причала, вид сбоку
        Vector2 at = new(w * 0.72f, seaTop + (h - seaTop) * 0.56f);
        DrawDockedShip(at);

        // волны поверх корпуса
        for (int row = 0; row < 4; row++)
        {
            var pts = new System.Collections.Generic.List<Vector2>();
            float baseY = seaTop + 14f + row * ((h - seaTop) / 4.4f);
            for (float x = 0; x <= w + 24f; x += 24f)
            {
                pts.Add(new Vector2(x, baseY + Mathf.Sin(x * 0.02f + _time * 1.5f + row * 1.3f) * 4f));
            }
            DrawPolyline(pts.ToArray(), new Color(1f, 1f, 1f, row == 0 ? 0.22f : 0.1f), row == 0 ? 3f : 2f);
        }
    }

    private void DrawDockedShip(Vector2 at)
    {
        ShipKind kind = _game.Ship switch
        {
            TradeSloop => ShipKind.Sloop,
            NavyFrigate => ShipKind.Frigate,
            _ => ShipKind.Galleon,
        };
        ShipArt.Look look = ShipArt.For(kind);

        float len = 150f * look.Len;        // половина длины
        float hh = 34f * (0.8f + 0.2f * look.Beam);
        float mastH = 175f * look.Len;
        Color mastColor = new(0.28f, 0.19f, 0.12f);

        DrawSetTransform(at + new Vector2(0f, Mathf.Sin(_time * 1.3f) * 3f), Mathf.Sin(_time * 1.1f) * 0.025f, new Vector2(0.72f, 0.72f));

        // паруса и мачты
        for (int k = 0; k < look.Masts.Length; k++)
        {
            float mx = look.Masts[k] / 48f * len * 0.85f;
            float sw = len * 0.115f * look.SailHalf[k] / 17f;
            float top = -hh - mastH;
            DrawLine(new Vector2(mx, -hh), new Vector2(mx, top), mastColor, 5f);
            // нижний и верхний паруса
            for (int tier = 0; tier < 2; tier++)
            {
                float yTop = -hh - mastH * (tier == 0 ? 0.62f : 0.97f);
                float yBot = -hh - mastH * (tier == 0 ? 0.16f : 0.66f);
                float half = tier == 0 ? sw : sw * 0.8f;
                float bulge = Mathf.Sin(_time * 1.2f + k) * 2f + 5f;
                var sail = new[]
                {
                    new Vector2(mx - half, yTop), new Vector2(mx + half, yTop),
                    new Vector2(mx + half + bulge, yBot), new Vector2(mx - half + bulge, yBot),
                };
                DrawColoredPolygon(sail, look.Sail);
                DrawPolyline(new[] { sail[0], sail[1], sail[2], sail[3], sail[0] }, look.SailEdge, 2.5f);
            }
        }
        // флаг на передней мачте
        float fx = look.Masts[0] / 48f * len * 0.85f;
        float fy = -hh - mastH;
        float wave = Mathf.Sin(_time * 5f) * 3f;
        DrawColoredPolygon(new[]
        {
            new Vector2(fx, fy), new Vector2(fx + 34f, fy + 7f + wave), new Vector2(fx, fy + 16f),
        }, look.Flag);

        // корпус
        var hull = new[]
        {
            new Vector2(-len, -hh * 1.05f), new Vector2(-len * 0.95f, -hh * 0.2f), new Vector2(-len * 0.8f, hh * 0.12f),
            new Vector2(len * 0.7f, hh * 0.12f), new Vector2(len * 0.97f, -hh * 0.55f), new Vector2(len * 1.04f, -hh * 1.1f),
            new Vector2(len * 0.4f, -hh * 0.9f), new Vector2(-len * 0.3f, -hh * 0.8f),
        };
        DrawColoredPolygon(hull, look.Hull);
        DrawPolyline(new[] { hull[0], hull[1], hull[2], hull[3], hull[4], hull[5], hull[6], hull[7], hull[0] }, look.Edge, 3f);
        DrawPolyline(new[] { hull[0], hull[7], hull[6], hull[5] }, look.GoldTrim ? Gui.Gold : look.Deck, 4f);
        if (look.GunPorts)
        {
            for (int k = 0; k < 6; k++)
            {
                float gx = -len * 0.62f + k * len * 0.22f;
                DrawRect(new Rect2(gx, -hh * 0.62f, 9f, 8f), look.Edge);
            }
        }

        // снасти
        foreach (float m in new[] { look.Masts[0], look.Masts[look.Masts.Length - 1] })
        {
            float mx = m / 48f * len * 0.85f;
            Vector2 end = m > 0 ? new Vector2(len * 1.02f, -hh * 1.1f) : new Vector2(-len, -hh * 1.05f);
            DrawLine(new Vector2(mx, -hh - mastH * 0.9f), end, new Color(0.2f, 0.14f, 0.1f, 0.6f), 1.5f);
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawGulls(float w, float h)
    {
        for (int i = 0; i < 4; i++)
        {
            float x = Mathf.PosMod(_time * (30f + i * 9f) + i * 420f, w + 200f) - 100f;
            float y = _baseY * (0.35f + i * 0.14f) + Mathf.Sin(_time * 0.8f + i) * 12f;
            float f = Mathf.Sin(_time * 6f + i * 2f) * 4f;
            DrawPolyline(new[] { new Vector2(x - 12f, y - 3f + f), new Vector2(x, y), new Vector2(x + 12f, y - 3f + f) },
                new Color(1f, 1f, 1f, 0.85f), 2.5f);
        }
    }

    private void DrawWeather(float w, float h)
    {
        if (_theme.Weather == "rain")
        {
            for (int j = 0; j < 90; j++)
            {
                float x = Mathf.PosMod(j * 127.3f - _time * 60f, w);
                float y = Mathf.PosMod(j * 53.9f + _time * 720f, h);
                DrawLine(new Vector2(x, y), new Vector2(x - 6f, y + 20f), new Color(0.75f, 0.85f, 1f, 0.28f), 1.5f);
            }
        }
        else if (_theme.Weather == "fog")
        {
            for (int k = 0; k < 4; k++)
            {
                float y = _baseY * 0.55f + k * (h * 0.17f);
                float drift = Mathf.Sin(_time * 0.2f + k * 1.7f) * 80f;
                for (int c = 0; c < 6; c++)
                {
                    float x = c * (w / 5f) + drift - 100f;
                    DrawSetTransform(new Vector2(x, y), 0f, new Vector2(3.4f, 0.55f));
                    DrawCircle(Vector2.Zero, 120f, new Color(0.72f, 0.65f, 0.9f, 0.055f));
                    DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                }
            }
        }
    }
}
