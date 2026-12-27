using Godot;
using SeaTradeSimulator;
using System;

namespace SeaTrade;

/// <summary>Верхняя панель: судно, порт, день, золото, провизия, корпус, трюм, боезапас.</summary>
public partial class Hud : PanelContainer
{
    private GameEngine _game;
    private Label _shipLabel, _portLabel, _day, _gold, _prov, _hull, _cargo, _ammo, _susp;
    private ProgressBar _dayBar, _goldBar, _provBar, _hullBar, _cargoBar, _ammoBar, _suspBar;
    private Control _ammoBox;

    /// <summary>Кнопка «Репутация» справа: окно открывает карта.</summary>
    public Action OnReputation;
    public Action OnContracts;
    public Action OnHelp;
    private Button _contractsBtn;

    public void Setup(GameEngine game) => _game = game;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Gui.Box(new Color(0.06f, 0.14f, 0.23f, 0.93f), Gui.Gold, 12, 2, 10f, true));
        SetAnchorsPreset(LayoutPreset.TopWide);
        OffsetLeft = 12;
        OffsetRight = -12;
        OffsetTop = 10;

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        AddChild(row);

        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _shipLabel = Gui.Text("", 22, Gui.Gold);
        _portLabel = Gui.Text("", 16, Gui.Muted);
        left.AddChild(_shipLabel);
        left.AddChild(_portLabel);
        _shipLabel.ClipText = true;
        _portLabel.ClipText = true;
        row.AddChild(left);

        (_day, _dayBar, _) = Stat(row, "ДЕНЬ", Gui.Sea, 80f);
        (_gold, _goldBar, _) = Stat(row, "ЗОЛОТО", Gui.Gold, 90f);
        (_prov, _provBar, _) = Stat(row, "ПРОВИЗИЯ", Gui.Green, 80f);
        (_hull, _hullBar, _) = Stat(row, "КОРПУС", Gui.Green, 100f);
        (_cargo, _cargoBar, _) = Stat(row, "ТРЮМ", Gui.Sea, 100f);
        (_ammo, _ammoBar, _ammoBox) = Stat(row, "БОЕЗАПАС", Color.FromHtml("e8a23c"), 90f);
        (_susp, _suspBar, _) = Stat(row, "ПОДОЗРЕНИЕ", Gui.Green, 100f);

        var btns = new VBoxContainer();
        btns.AddThemeConstantOverride("separation", 4);
        _contractsBtn = Gui.Btn("Контракты", () => OnContracts?.Invoke(), 14, Gui.Gold);
        _contractsBtn.CustomMinimumSize = new Vector2(0, 28);
        _contractsBtn.SetMeta("tut", "contracts");
        btns.AddChild(_contractsBtn);
        Button rep = Gui.Btn("Репутация", () => OnReputation?.Invoke(), 14, Gui.Sea);
        rep.CustomMinimumSize = new Vector2(0, 28);
        rep.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var lower = new HBoxContainer();
        lower.AddThemeConstantOverride("separation", 4);
        btns.AddChild(lower);
        lower.AddChild(rep);
        Button help = Gui.Btn("?", () => OnHelp?.Invoke(), 14, Gui.Cream);
        help.CustomMinimumSize = new Vector2(30, 28);
        help.TooltipText = "Как играть";
        lower.AddChild(help);
        row.AddChild(btns);

        Refresh(false);
    }

    private static (Label value, ProgressBar bar, Control box) Stat(HBoxContainer row, string caption, Color color, float barWidth)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 2);
        box.AddChild(Gui.Text(caption, 13, Gui.Muted));
        Label value = Gui.Text("", 18);
        box.AddChild(value);
        ProgressBar bar = Gui.Bar(color, barWidth);
        box.AddChild(bar);
        row.AddChild(box);
        return (value, bar, box);
    }

    public void Refresh(bool sailing)
    {
        if (_game == null || _shipLabel == null) return;
        BaseShip ship = _game.Ship;
        _shipLabel.Text = $"{ship.Name} · капитан {_game.Captain.Name}";
        string place = sailing ? "в море…" : _game.CurrentPort.Port.Name;
        _portLabel.Text = _game.HasInstallment ? $"{place} · взнос {_game.NextPayment} до дня {_game.NextPaymentDay}" : place;

        _day.Text = $"{_game.Day} / {GameEngine.MaxDay}";
        Gui.SetBar(_dayBar, _game.Day, GameEngine.MaxDay);

        _gold.Text = $"{_game.Gold}";
        Gui.SetBar(_goldBar, Math.Min(_game.Progress, _game.Goal), _game.Goal);

        _prov.Text = $"{_game.Provisions} ед.";
        Gui.SetBar(_provBar, _game.Provisions, 30);
        Gui.SetFill(_provBar, _game.Provisions < 6 ? Gui.Red : Gui.Green);

        _hull.Text = $"{_game.Hull} / {_game.HullMax}";
        Gui.SetBar(_hullBar, _game.Hull, _game.HullMax);
        Gui.SetFill(_hullBar, _game.Hull * 4 < _game.HullMax ? Gui.Red : Gui.Green);

        _cargo.Text = $"{ship.CurrentCargo} / {ship.CargoCapacity} т";
        Gui.SetBar(_cargoBar, ship.CurrentCargo, ship.CargoCapacity);

        _contractsBtn.Text = $"Контракты ({_game.Active.Count})";
        _susp.Text = $"{_game.Suspicion} / 100";
        Gui.SetBar(_suspBar, _game.Suspicion, 100);
        Gui.SetFill(_suspBar, _game.Suspicion >= 60 ? Gui.Red : _game.Suspicion >= 30 ? Gui.Gold : Gui.Green);

        IArmed armed = _game.Armed;
        _ammoBox.Visible = armed != null;
        if (armed != null)
        {
            _ammo.Text = $"{armed.VolleysLeft} / {_game.AmmoMax}";
            Gui.SetBar(_ammoBar, armed.VolleysLeft, _game.AmmoMax);
        }
    }
}
