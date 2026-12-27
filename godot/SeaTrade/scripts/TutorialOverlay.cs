using Godot;
using SeaTradeSimulator;

namespace SeaTrade;

/// <summary>Подсказка обучения и мигающая рамка вокруг того, что сейчас нужно нажать.</summary>
public partial class TutorialOverlay : CanvasLayer
{
    private GameEngine _game;
    private MapScreen _map;
    private PanelContainer _panel;
    private Label _text;
    private Button _skip;
    private Panel _frame;
    private float _time;

    public void Setup(GameEngine game, MapScreen map)
    {
        _game = game;
        _map = map;
    }

    public override void _Ready()
    {
        Layer = 30;   // поверх города, окон и панелей
        _frame = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        var style = new StyleBoxFlat { DrawCenter = false, BorderColor = Gui.Gold };
        style.SetBorderWidthAll(4);
        style.SetCornerRadiusAll(12);
        _frame.AddThemeStyleboxOverride("panel", style);
        AddChild(_frame);

        _panel = Gui.Panel(new Color(0.05f, 0.11f, 0.19f, 0.97f), Gui.Gold, 10f);
        AddChild(_panel);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _panel.AddChild(row);
        _text = Gui.Text("", 16, Gui.Cream, true);
        _text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(_text);
        _skip = Gui.Btn("", () => _game.SkipTutorial(), 14, Gui.Muted);
        _skip.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(_skip);
    }

    public override void _Process(double delta)
    {
        TutorialStep step = _game.TutorialStep;
        Visible = step != TutorialStep.Off && !_game.IsOver && !_map.Sailing;
        if (!Visible) return;

        _text.Text = _game.TutorialHint;
        _skip.Text = step == TutorialStep.VisitBar ? "Нет, только честно" : "Пропустить обучение";

        // при открытом окне подсказка наверху (верхней панели там нет), иначе внизу, не закрывая корабль
        Vector2 view = GetViewport().GetVisibleRect().Size;
        bool top = _map.WindowOpen;
        float width = top ? 940f : 580f;
        _text.CustomMinimumSize = new Vector2(width - 230f, 0f);
        _panel.Size = new Vector2(width, 0f);
        _panel.Position = new Vector2(top ? (view.X - width) / 2f : 155f, top ? 6f : view.Y - _panel.Size.Y - 8f);

        Rect2? target = Find(step);
        _frame.Visible = target != null;
        if (target == null) return;
        _time += (float)delta;
        Rect2 r = target.Value.Grow(5f);
        _frame.Position = r.Position;
        _frame.Size = r.Size;
        _frame.Modulate = new Color(1f, 1f, 1f, 0.55f + 0.45f * Mathf.Sin(_time * 5f));
    }

    // что подсветить: перечислено от самого близкого к цели к самому дальнему
    private static string[] Keys(TutorialStep step) => step switch
    {
        TutorialStep.TakeOrder => new[] { "take", "dlg_board", "b_Office" },
        TutorialStep.BuyCargo => new[] { "buy0", "dlg_shop_Market", "b_Market" },
        TutorialStep.BuyProvisions => new[] { "provisions", "dlg_shop_Store", "b_Store" },
        TutorialStep.SailToClient => new[] { $"port{GameEngine.TutorialClient}", "leave" },
        TutorialStep.DeliverOrder => new[] { "deliver", "contracts" },
        TutorialStep.ReturnHome => new[] { "port0", "leave" },
        TutorialStep.VisitBar => new[] { "take", "dlg_deals", "b_Bar" },
        TutorialStep.BuySmuggle => new[] { "buy3", "dlg_shop_Market", "b_Market" },
        TutorialStep.HideSmuggle => new[] { "hide3", "ship" },
        TutorialStep.SailSmuggle => new[] { $"port{GameEngine.TutorialSmugglePort}", "leave" },
        TutorialStep.DeliverSmuggle => new[] { "deliver", "contracts" },
        _ => System.Array.Empty<string>(),
    };

    private Rect2? Find(TutorialStep step)
    {
        foreach (string key in Keys(step))
        {
            Control control = ByKey(_map, key);
            if (control != null) return control.GetGlobalRect();
            Rect2? rect = _map.TutorialRect(key);
            if (rect != null) return rect;
        }
        // открыто не то окно: показываем, как из него выйти
        return _map.WindowOpen ? ByKey(_map, "close")?.GetGlobalRect() : null;
    }

    // последний найденный лежит поверх остальных
    private static Control ByKey(Node node, string key)
    {
        Control found = null;
        foreach (Node child in node.GetChildren())
        {
            Control deeper = ByKey(child, key);
            if (deeper != null) found = deeper;
            else if (child is Control c && c.HasMeta("tut") && c.GetMeta("tut").AsString() == key && c.IsVisibleInTree())
                found = c;
        }
        return found;
    }
}
