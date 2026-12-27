using Godot;
using SeaTradeSimulator;
using System;

namespace SeaTrade;

/// <summary>Окно порта: рынок, трюм судна, услуги. Всё меняется через GameEngine.</summary>
public partial class PortWindow : Control
{
    private GameEngine _game;
    private Action _changed;
    private Action<string, bool> _notify;
    private Action _close;

    /// <summary>Какое здание открыто: от этого зависит, какие страницы видит игрок.</summary>
    public enum Section { Market, Shipyard, Store, Hold }

    private Section _section = Section.Market;
    private string _titleText;
    private Label _title;
    private Label _subtitle;
    private VBoxContainer _market, _cargo, _services;

    public void Setup(GameEngine game, Action changed, Action<string, bool> notify, Action close,
        Section section = Section.Market, string title = null)
    {
        _game = game;
        _changed = changed;
        _notify = notify;
        _close = close;
        _section = section;
        _titleText = title;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        var dim = new ColorRect { Color = new Color(0f, 0.04f, 0.09f, 0.55f), MouseFilter = MouseFilterEnum.Stop };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        center.OffsetTop = 104;   // под верхней плашкой
        AddChild(center);

        PanelContainer panel = Gui.Panel(null, Gui.Gold, 18f);
        center.AddChild(panel);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        panel.AddChild(v);

        var header = new HBoxContainer();
        v.AddChild(header);
        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _title = Gui.Text("", 34, Gui.Gold);
        _subtitle = Gui.Text("", 16, Gui.Muted);
        titles.AddChild(_title);
        titles.AddChild(_subtitle);
        header.AddChild(titles);
        Button closeButton = Gui.Btn("Закрыть", () => _close(), 22);
        closeButton.SetMeta("tut", "close");
        header.AddChild(closeButton);

        var tabs = new TabContainer { CustomMinimumSize = new Vector2(900, _section == Section.Hold ? 486 : 430) };
        tabs.AddThemeStyleboxOverride("panel", Gui.Box(new Color(0f, 0f, 0f, 0.18f), Color.FromHtml("34506b"), 8, 1, 14f));
        tabs.AddThemeStyleboxOverride("tab_selected", Gui.Box(Color.FromHtml("2a5f90"), Gui.Gold, 8, 2, 10f));
        tabs.AddThemeStyleboxOverride("tab_unselected", Gui.Box(Color.FromHtml("1d4468"), Color.FromHtml("34506b"), 8, 1, 10f));
        tabs.AddThemeStyleboxOverride("tab_hovered", Gui.Box(Color.FromHtml("24507a"), Gui.Gold, 8, 1, 10f));
        tabs.AddThemeColorOverride("font_selected_color", Gui.Gold);
        tabs.AddThemeColorOverride("font_unselected_color", Gui.Cream);
        tabs.AddThemeColorOverride("font_hovered_color", Colors.White);
        tabs.AddThemeFontSizeOverride("font_size", 20);
        v.AddChild(tabs);

        var pages = new System.Collections.Generic.List<VBoxContainer>();
        if (_section == Section.Market)
        {
            _market = new VBoxContainer { Name = "Рынок" };
            _cargo = new VBoxContainer { Name = "Трюм и тайник" };
            pages.Add(_market);
            pages.Add(_cargo);
        }
        else if (_section == Section.Hold)
        {
            _cargo = new VBoxContainer { Name = "Трюм и тайник" };
            pages.Add(_cargo);
        }
        else
        {
            _services = new VBoxContainer { Name = _section == Section.Shipyard ? "Верфь" : "Лавка" };
            pages.Add(_services);
        }
        foreach (VBoxContainer page in pages)
        {
            page.AddThemeConstantOverride("separation", page == _cargo ? 6 : 12);
            page.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            var scroll = new ScrollContainer { Name = page.Name, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            scroll.AddChild(page);
            tabs.AddChild(scroll);
        }
        tabs.TabsVisible = pages.Count > 1;

        Refresh();
    }

    public void Refresh()
    {
        if (_title == null) return;
        PortInfo here = _game.CurrentPort;
        _title.Text = _titleText ?? $"Порт {here.Port.Name}";
        _subtitle.Text = _section == Section.Hold
            ? $"капитан {_game.Captain.Name} · стоим в порту {here.Port.Name} · день {_game.Day} из {GameEngine.MaxDay} · золото {_game.Gold}"
            : $"{here.Port.Name} · глубина {here.Depth}" +
                         (GameEngine.BannedGoods(_game.PortIndex).Count > 0 ? $" · запрещено: {Gui.BanList(_game.PortIndex)}" : "") +
                         $" · день {_game.Day} из {GameEngine.MaxDay} · золото {_game.Gold}";
        if (_market != null) BuildMarket();
        if (_cargo != null) BuildCargo();
        if (_services != null) BuildServices();
    }

    private static void Clear(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            node.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void Do(ActionResult result)
    {
        if (!string.IsNullOrEmpty(result.Message))
        {
            _notify(result.Message, result.Ok);
        }
        Refresh();
        _changed();
    }

    // ---------- рынок ----------
    private void BuildMarket()
    {
        Clear(_market);
        BaseShip ship = _game.Ship;
        int port = _game.PortIndex;

        var grid = new GridContainer { Columns = 5 };
        grid.AddThemeConstantOverride("h_separation", 22);
        grid.AddThemeConstantOverride("v_separation", 6);
        foreach (string h in new[] { "Товар", "Цена", "Продажа", "На борту", "" })
        {
            grid.AddChild(Gui.Text(h, 15, Gui.Muted));
        }

        for (int g = 0; g < GameEngine.GoodsCount; g++)
        {
            int good = g;
            GoodInfo info = GameEngine.Goods[g];
            bool banned = GameEngine.IsBanned(port, g);
            int aboard = _game.Cargo[g] + _game.Stash[g];

            var nameBox = new HBoxContainer { CustomMinimumSize = new Vector2(230, 0) };
            nameBox.AddThemeConstantOverride("separation", 8);
            nameBox.AddChild(Gui.Text(info.Name, 20, info.Contraband ? Gui.Gold : Gui.Cream));
            if (banned)
            {
                nameBox.AddChild(Gui.Text("ЗАПРЕТ", 13, Gui.Red));
            }
            else if (info.Contraband)
            {
                nameBox.AddChild(Gui.Text("контр.", 13, Gui.Muted));
            }
            grid.AddChild(nameBox);

            Label price = Gui.Text(banned ? "—" : $"{_game.Price(g)}", 20, banned ? Gui.Muted : Gui.Gold);
            price.CustomMinimumSize = new Vector2(46, 0);
            grid.AddChild(price);
            Label sell = Gui.Text($"{_game.SellPrice(g)}", 20, banned ? GoodsUi.ContrabandColor : Gui.Green);
            sell.CustomMinimumSize = new Vector2(46, 0);
            double glut = _game.Glut(port, good);
            sell.TooltipText = banned ? "Продажа из-под полы: покупатели рискуют, цена выше" : "";
            if (glut >= 0.05)
            {
                sell.Text += "↓";
                sell.TooltipText = $"Рынок насыщен вашим товаром: цена ниже на {Math.Round(glut * 100)}%. Пройдёт за {GameEngine.GlutDays} суток.";
                sell.MouseFilter = MouseFilterEnum.Stop;
            }
            grid.AddChild(sell);
            Label have = Gui.Text(aboard == 0 ? "0 т" : _game.Stash[g] > 0 ? $"{_game.Cargo[g]}+{_game.Stash[g]} т" : $"{aboard} т", 20);
            have.CustomMinimumSize = new Vector2(70, 0);
            have.TooltipText = "в трюме + в тайнике";
            grid.AddChild(have);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 5);
            Button one = BuyButton("Купить 1", good, 1, banned);
            one.SetMeta("tut", $"buy{g}");
            row.AddChild(one);
            row.AddChild(BuyButton("Купить 10", good, 10, banned));
            Button max = Gui.Btn("Макс", () => BuyMax(good), 15);
            max.Disabled = banned;
            row.AddChild(max);
            Button sell1 = Gui.Btn("Продать 1", () => Do(_game.Sell(good, 1)), 15, Gui.Green);
            sell1.Disabled = aboard == 0;
            sell1.TooltipText = $"Выручка: {_game.QuoteSell(good, 1)} золота";
            row.AddChild(sell1);
            Button sellAll = Gui.Btn("Всё", () => Do(_game.Sell(good, 999)), 15, Gui.Green);
            sellAll.Disabled = aboard == 0;
            sellAll.TooltipText = aboard > 0 ? $"Выручка: {_game.QuoteSell(good, aboard)} золота (трюм, потом тайник)" : "";
            row.AddChild(sellAll);
            grid.AddChild(row);
        }
        _market.AddChild(grid);
        _market.AddChild(Gui.Text(
            $"Золото: {_game.Gold}   ·   свободно в трюме: {ship.FreeCapacity} т   ·   тайник {_game.StashUsed}/{_game.StashCapacity} т   ·   подозрение {_game.Suspicion}",
            17, Gui.Muted));
        _market.AddChild(Gui.Text("Стрелка ↓: рынок насыщен, цена восстановится за несколько суток. Запрещённое продают только из-под полы.", 14, Gui.Muted));
    }

    private Button BuyButton(string text, int good, int tons, bool banned)
    {
        Button b = Gui.Btn(text, () => Do(_game.Buy(good, tons)), 15);
        b.Disabled = banned;
        b.TooltipText = banned ? "Здесь этот товар открыто не продают" : $"Итого: {_game.QuoteBuy(good, tons)} золота";
        return b;
    }

    private void BuyMax(int good)
    {
        int free = _game.Ship.FreeCapacity;
        int n = 0;
        while (n < free && _game.QuoteBuy(good, n + 1) <= _game.Gold) n++;
        if (n <= 0)
        {
            Do(new ActionResult(false, "Нечего покупать: нет золота или места в трюме"));
            return;
        }
        Do(_game.Buy(good, n));
    }

    // ---------- трюм и тайник ----------
    private void BuildCargo()
    {
        Clear(_cargo);
        BaseShip ship = _game.Ship;

        PanelContainer card = Gui.Panel(Color.FromHtml("14304a"), Color.FromHtml("34506b"), 10f);
        var cv = new VBoxContainer();
        cv.AddThemeConstantOverride("separation", 2);
        card.AddChild(cv);
        cv.AddChild(Gui.Text($"{ship.Name} · капитан {_game.Captain.Name} · осадка {ship.Draft} · корпус {_game.Hull}/{_game.HullMax} · провизия {_game.Provisions}", 19, Gui.Gold));
        cv.AddChild(Gui.Text(
            $"Трюм {ship.CurrentCargo}/{ship.CargoCapacity} т   ·   тайник {_game.StashUsed}/{_game.StashCapacity} т " +
            $"(шанс найти при досмотре {_game.StashFindPercent()}%)", 16, Gui.Cream));
        _cargo.AddChild(card);

        var grid = new GridContainer { Columns = 5 };
        grid.AddThemeConstantOverride("h_separation", 18);
        grid.AddThemeConstantOverride("v_separation", 3);
        foreach (string h in new[] { "Товар", "Трюм", "В трюме", "В тайнике", "" })
        {
            grid.AddChild(Gui.Text(h, 14, Gui.Muted));
        }
        for (int g = 0; g < GameEngine.GoodsCount; g++)
        {
            int good = g;
            GoodInfo info = GameEngine.Goods[g];
            Label name = Gui.Text(info.Name + (info.Contraband ? "  (контр.)" : ""), 18, info.Contraband ? Gui.Gold : Gui.Cream);
            name.CustomMinimumSize = new Vector2(210, 0);
            grid.AddChild(name);

            ProgressBar bar = Gui.Bar(info.Contraband ? GoodsUi.ContrabandColor : Gui.Sea, 240f);
            Gui.SetBar(bar, _game.Cargo[g], ship.CargoCapacity);
            grid.AddChild(bar);

            Label inHold = Gui.Text($"{_game.Cargo[g]} т", 18);
            inHold.CustomMinimumSize = new Vector2(60, 0);
            grid.AddChild(inHold);
            Label inStash = Gui.Text(info.Contraband ? $"{_game.Stash[g]} т" : "—", 18, info.Contraband ? GoodsUi.ContrabandColor : Gui.Muted);
            inStash.CustomMinimumSize = new Vector2(70, 0);
            grid.AddChild(inStash);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 5);
            if (info.Contraband)
            {
                Button hide = Gui.Btn("В тайник", () => Do(_game.MoveToStash(good, 999)), 14, GoodsUi.ContrabandColor);
                hide.Disabled = _game.Cargo[g] == 0 || _game.StashUsed >= _game.StashCapacity;
                hide.TooltipText = "Спрятать сколько влезет";
                hide.SetMeta("tut", $"hide{g}");
                row.AddChild(hide);
                Button take = Gui.Btn("В трюм", () => Do(_game.MoveToHold(good, 999)), 14);
                take.Disabled = _game.Stash[g] == 0 || ship.FreeCapacity <= 0;
                row.AddChild(take);
                foreach (Button b in new[] { hide, take }) Compact(b);
            }
            grid.AddChild(row);
        }
        _cargo.AddChild(grid);
        if (_section == Section.Hold && _game.Active.Count > 0)
        {
            _cargo.AddChild(Gui.Text("Обещано по заказам:", 15, Gui.Gold));
            foreach (Contract c in _game.Active)
                _cargo.AddChild(Gui.Text($"{GameEngine.Goods[c.Good].Name} {c.Tons} т в {GameEngine.Into(c.To)}, до дня {c.Deadline}", 15));
        }
        _cargo.AddChild(Gui.Text("В тайник прячут только контрабанду. Чем больше в трюме честного товара, тем хуже стража ищет.", 14, Gui.Muted));
    }

    private static void Compact(Button b)
    {
        b.CustomMinimumSize = new Vector2(0, 32);
        foreach (string state in new[] { "normal", "hover", "pressed", "disabled" })
        {
            var box = (StyleBoxFlat)b.GetThemeStylebox(state).Duplicate();
            box.ContentMarginTop = box.ContentMarginBottom = 3;
            b.AddThemeStyleboxOverride(state, box);
        }
    }


    // ---------- услуги ----------
    private void BuildServices()
    {
        Clear(_services);
        _services.AddChild(Gui.Text($"Золото: {_game.Gold}", 20, Gui.Gold));

        if (_section == Section.Store)
        {
            int provCost = GameEngine.ProvPrice * 5;
            Button food = ServiceButton(
                $"Закупить провизию +5     {provCost} золота     (сейчас {_game.Provisions})",
                _game.Gold >= provCost,
                () => Do(_game.BuyProvisions()));
            food.SetMeta("tut", "provisions");
            _services.AddChild(food);
            return;
        }

        int amount = Math.Min(10, _game.HullMax - _game.Hull);
        int repairCost = amount * _game.RepairCostPerHp;
        _services.AddChild(ServiceButton(
            amount > 0
                ? $"Ремонт корпуса +{amount}     {repairCost} золота     (сейчас {_game.Hull}/{_game.HullMax})"
                : "Ремонт корпуса: корпус цел",
            amount > 0 && _game.Gold >= repairCost,
            () => Do(_game.Repair())));

        IArmed armed = _game.Armed;
        if (armed != null)
        {
            int volleys = Math.Min(GameEngine.AmmoBatch, _game.AmmoMax - armed.VolleysLeft);
            int ammoCost = GameEngine.AmmoUnitPrice * volleys;
            _services.AddChild(ServiceButton(
                volleys > 0
                    ? $"Боезапас +{volleys} залпов     {ammoCost} золота     (сейчас {armed.VolleysLeft}/{_game.AmmoMax})"
                    : "Боезапас: погреба полны",
                volleys > 0 && _game.Gold >= ammoCost,
                () => Do(_game.Resupply())));
        }

        _services.AddChild(Gui.Text("Улучшения корабля (каждое один раз):", 20, Gui.Gold));
        foreach (UpgradeInfo u in GameEngine.UpgradeList)
        {
            string why = _game.UpgradeBlocker(u.Id);
            Upgrade id = u.Id;
            _services.AddChild(ServiceButton(
                _game.Has(id) ? $"{u.Name}: установлено" : $"{u.Name}     {u.Price} золота     {u.Desc}",
                why == null,
                () => Do(_game.BuyUpgrade(id))));
        }
    }

    private static Button ServiceButton(string text, bool enabled, Action onClick)
    {
        Button b = Gui.Btn(text, onClick, 19);
        b.Disabled = !enabled;
        b.CustomMinimumSize = new Vector2(760, 52);
        b.Alignment = HorizontalAlignment.Left;
        return b;
    }
}
