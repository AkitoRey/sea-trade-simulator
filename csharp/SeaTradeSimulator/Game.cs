namespace SeaTradeSimulator;

/// <summary>
/// Консольный интерфейс игры: меню, рынок, плавание, штормы, пираты, досмотр.
/// Правила и состояние живут в GameEngine, здесь только ввод и вывод.
/// Построена на классах ЛР 5 (BaseShip, IArmed, Captain, исключения).
/// </summary>
public class Game
{
    private const int Width = 76;
    private int Goal => _game.Goal;
    private const int MaxDay = GameEngine.MaxDay;
    private const int GoodsCount = GameEngine.GoodsCount;
    private const int ProvPrice = GameEngine.ProvPrice;

    private static readonly string[] ShortNames = { "Ром", "Зерно", "Пушнина", "Шёлк", "Порох", "Реликвии", "Настойки", "Камни" };

    private GameEngine _game = new();

    public void Run()
    {
        while (true)
        {
            Ui.Clear();
            DrawBanner();
            Ui.Box(new[]
            {
                Ui.Paint("[1]", Ui.Amber) + "  Новая игра",
                Ui.Paint("[2]", Ui.Amber) + "  Правила",
                Ui.Paint("[0]", Ui.Amber) + "  Выход",
            }, Width, Ui.Sea, "Главное меню");
            int choice = Ui.ReadInt("Ваш выбор:", 0, 2);
            if (choice == 0)
            {
                Console.WriteLine("\n  Попутного ветра!");
                return;
            }
            if (choice == 2)
            {
                ShowRules();
            }
            else if (NewGame())
            {
                PortLoop();
            }
        }
    }

    private static string NoteColor(NoteKind kind) => kind switch
    {
        NoteKind.Good => Ui.Green,
        NoteKind.Bad => Ui.Red,
        NoteKind.Warn => Ui.Amber,
        _ => "",
    };

    private static string Colored(JournalEntry note) =>
        note.Kind == NoteKind.Info ? note.Text : Ui.Paint(note.Text, NoteColor(note.Kind));

    // ---------- экраны ----------
    private static void DrawBanner()
    {
        string[] art =
        {
            "              ╱|        ",
            "             ╱ |    ╱|  ",
            "            ╱__|___╱ |  ",
            "        ____╲_______╱___",
            "   ~~~~~~~~~╲_______╱~~~~~~~~~",
        };
        foreach (string line in art)
        {
            Console.WriteLine("    " + Ui.Sea + line + Ui.Reset);
        }
        Console.WriteLine($"\n    {Ui.Bold}{Ui.Amber}М О Р С К О Й   Т О Р Г О В Е Ц{Ui.Reset}");
        Console.WriteLine($"    {Ui.Gray}лабораторная работа 7 · контейнеры и лямбды{Ui.Reset}\n");
    }

    private static void ShowRules()
    {
        Ui.Clear();
        Ui.Box(new[]
        {
            $"Верните долг Грэю за {MaxDay} суток.",
            "",
            "• Покупайте товар там, где он дёшев, и продавайте там, где дорог.",
            "• Выходите в плавание по маршрутам между портами.",
            "• В пути бывают шторма (выбираете тактику капитана) и пираты.",
            "• Орудия есть только у фрегата и галеона (интерфейс IArmed).",
            "• Шёлк, порох, реликвии, настойки и камни могут быть контрабандой: в каждом",
            "  порту свой список запретов. Запретное можно продать только из-под полы.",
            "• Запретный товар прячут в тайник: его труднее найти, но он невелик.",
            "• Таможня может обыскать судно: груз конфискуют, но можно дать взятку.",
            "• Подозрение стражи растёт после находок и спадает со временем.",
            "• По портам ходят слухи: по ним видно, где вырастет или упадёт спрос.",
            "• Галеон в мелком порту встаёт на рейде: шлюпки стоят 40 золота.",
            "• Провизия тратится каждые сутки в пути, корпус чинят в порту.",
            "• Стартовый капитал: 400 золота (юнга 500, морской волк 350).",
            "• Сюжет в трёх главах (1–15, 16–30, 31+ сутки). Долг платится частями в Порт-конторе",
            "  Лунной Гавани к 12, 22, 32 и 45-м суткам. Вторая просрочка: конец игры.",
            "• Розыск растёт после находок: чем он выше, тем чаще патрули в море.",
            "• Разбитый больше чем наполовину корабль идёт на сутки дольше и может утонуть в шторм.",
            "• Команде платят за каждые сутки в море: чем больше судно, тем дороже.",
            "• Мало собрать деньги: нужно вернуться в Лунную Гавань и расплатиться (пункт «Дела»).",
            "  Если деньги собраны, Грэй ждёт ещё 3 суток после срока.",
            "• В главе III выберите путь: честный капитан, «Чёрная Вдова» или сделка со стражей.",
            "• На верфи (пункт «Дела») можно купить улучшения корабля, каждое один раз.",
            "• В море бывают встречи: брошенный корабль, торговец, остров, ложный сигнал бедствия...",
        }, Width, Ui.Sea, "Правила");
        Ui.Pause();
    }

    private bool NewGame()
    {
        Ui.Clear();
        Ui.Box(new[]
        {
            Ui.Paint("[1] Торговый шлюп", Ui.Bold),
            "    трюм 30 т · тайник 5 т · осадка 2 · корпус 100 · орудий нет",
            "    быстрый и мелкосидящий, от пиратов только уходит",
            "",
            Ui.Paint("[2] Военный фрегат", Ui.Bold),
            "    трюм 20 т · тайник 8 т · осадка 4 · корпус 140 · мощь залпа 54",
            "    отобьётся от большинства пиратов, боезапас 6 залпов",
            "",
            Ui.Paint("[3] Тяжёлый галеон", Ui.Bold),
            "    трюм 40 т · тайник 6 т · осадка 7 · корпус 180 · мощь залпа 128",
            "    огромный трюм, в мелких портах платит за шлюпки",
            "",
            Ui.Paint("[0] Назад", Ui.Gray),
        }, Width, Ui.Amber, "Выберите судно");
        int kind = Ui.ReadInt("Судно:", 0, 3);
        if (kind == 0)
        {
            return false;
        }
        string shipName = Ui.ReadLine("Название судна (Enter — «Ласточка»):", "Ласточка");
        string captainName = Ui.ReadLine("Имя капитана (Enter — «Беринг»):", "Беринг");

        Ui.Box(new List<string>
        {
            Ui.Paint("[1]", Ui.Amber) + " Юнга: долг меньше на четверть, патрулей мало",
            Ui.Paint("[2]", Ui.Amber) + " Капитан: как задумано",
            Ui.Paint("[3]", Ui.Amber) + " Морской волк: долг больше на треть, денег меньше, патрулей больше",
        }, Width, Ui.Amber, "Сложность");
        int level = Ui.ReadInt("Сложность:", 1, 3);

        _game = new GameEngine();
        _game.StartNewGame((ShipKind)(kind - 1), shipName, captainName, (Difficulty)(level - 1));
        return true;
    }

    private void DrawPort()
    {
        Ui.Clear();
        PortInfo here = _game.CurrentPort;
        BaseShip ship = _game.Ship;
        IArmed? armed = _game.Armed;

        string Row(string label, string bar, string tail) => Ui.Pad(label, 10) + bar + "  " + tail;

        var status = new List<string>
        {
            Ui.Paint(ship.Name, Ui.Bold) + Ui.Paint("   капитан " + _game.Captain.Name, Ui.Gray)
                + (armed != null ? Ui.Paint("   [вооружён]", Ui.Amber) : Ui.Paint("   [без орудий]", Ui.Gray)),
            Row("Трюм", Ui.Bar(ship.CurrentCargo, ship.CargoCapacity, 26, Ui.Sea), $"{ship.CurrentCargo}/{ship.CargoCapacity} т"),
            Row("Тайник", Ui.Bar(_game.StashUsed, _game.StashCapacity, 26, Ui.Amber), $"{_game.StashUsed}/{_game.StashCapacity} т"),
            Row("Корпус", Ui.Bar(_game.Hull, _game.HullMax, 26, _game.Hull * 4 < _game.HullMax ? Ui.Red : Ui.Green), $"{_game.Hull}/{_game.HullMax}"),
            Row("Провизия", Ui.Bar(_game.Provisions, 30, 26, _game.Provisions < 6 ? Ui.Red : Ui.Amber), $"{_game.Provisions} ед."),
        };
        if (armed != null)
        {
            status.Add(Row("Боезапас", Ui.Bar(armed.VolleysLeft, _game.AmmoMax, 26, Ui.Amber), $"{armed.VolleysLeft}/{_game.AmmoMax} залпов"));
        }
        status.Add(Row("Подозрение", Ui.Bar(_game.Suspicion, 100, 26, _game.Suspicion >= 50 ? Ui.Red : Ui.Amber), $"{_game.Suspicion}/100"));
        status.Add(Row("Цель", Ui.Bar(Math.Min(_game.Progress, Goal), Goal, 26, Ui.Green), $"{_game.Progress}/{Goal} золота"));
        Ui.Box(status, Width, Ui.Amber, $"{here.Port.Name} · день {_game.Day}/{MaxDay} · {GameEngine.ChapterName(_game.Chapter)} · золото {_game.Gold}");

        var market = new List<string>
        {
            Ui.Paint(Ui.Pad("№ Товар", 24) + Ui.Pad("Цена", 8, true) + Ui.Pad("Продажа", 10, true) + Ui.Pad("Трюм+тайник", 14, true), Ui.Gray),
        };
        for (int g = 0; g < GoodsCount; g++)
        {
            string name = $"{g + 1} {ShortNames[g]}";
            if (_game.IsBannedHere(g))
            {
                name += Ui.Paint(" (запрет)", Ui.Red);
            }
            else if (GameEngine.Goods[g].Contraband)
            {
                name += Ui.Paint(" (контр.)", Ui.Gray);
            }
            string held = _game.Stash[g] > 0 ? $"{_game.Cargo[g]}+{_game.Stash[g]} т" : $"{_game.Cargo[g]} т";
            string buy = _game.IsBannedHere(g) ? Ui.Paint("—", Ui.Gray) : _game.Price(g).ToString();
            market.Add(Ui.Pad(name, 24) + Ui.Pad(buy, 8, true)
                       + Ui.Pad(Ui.Paint(_game.SellPrice(g).ToString(), Ui.Green), 10, true)
                       + Ui.Pad(held, 14, true));
        }
        Ui.Box(market, Width, Ui.Sea, "Рынок");

        var rumors = new List<string>();
        foreach (WorldEvent e in _game.Events)
        {
            string when = _game.Day < e.StartDay ? $"через {e.StartDay - _game.Day} сут." : "сейчас";
            rumors.AddRange(Ui.Wrap($"[{when}] {e.Rumor}", Width));
        }
        if (rumors.Count == 0)
        {
            rumors.Add(Ui.Paint("в портах тихо", Ui.Gray));
        }
        Ui.Box(rumors, Width, Ui.Gray, "Слухи");

        var journal = _game.Journal.TakeLast(5).Select(n => $"день {n.Day}: {Colored(n)}").ToList();
        if (journal.Count == 0)
        {
            journal.Add(Ui.Paint("записей пока нет", Ui.Gray));
        }
        Ui.Box(journal, Width, Ui.Gray, "Судовой журнал");

        Console.WriteLine($"  {Ui.Paint("[1]", Ui.Amber)} Купить  {Ui.Paint("[2]", Ui.Amber)} Продать  " +
                          $"{Ui.Paint("[3]", Ui.Amber)} Услуги  {Ui.Paint("[4]", Ui.Amber)} Плыть  " +
                          $"{Ui.Paint("[5]", Ui.Amber)} Тайник  {Ui.Paint("[6]", Ui.Amber)} Репутация  {Ui.Paint("[7]", Ui.Amber)} Контракты({_game.Active.Count})  {Ui.Paint("[8]", Ui.Amber)} Дела  {Ui.Paint("[0]", Ui.Amber)} В меню");
    }

    // ---------- порт ----------
    private void PortLoop()
    {
        while (!_game.IsOver)
        {
            ShowStory();
            if (_game.IsOver)
            {
                break;
            }
            DrawPort();
            int choice = Ui.ReadInt("Действие:", 0, 8);
            switch (choice)
            {
                case 0:
                    return;
                case 1:
                    Buy();
                    break;
                case 2:
                    Sell();
                    break;
                case 3:
                    Services();
                    break;
                case 5:
                    StashMenu();
                    break;
                case 6:
                    ShowReputation();
                    break;
                case 7:
                    ContractsMenu();
                    break;
                case 8:
                    AffairsMenu();
                    break;
                default:
                    Sail();
                    break;
            }
        }
        Finish();
    }

    private void Buy()
    {
        int good = Ui.ReadInt($"Что купить? (1-{GoodsCount}, 0 — отмена):", 0, GoodsCount) - 1;
        if (good < 0)
        {
            return;
        }
        int tons = Ui.ReadInt("Сколько тонн? (0 — отмена):", 0, 999);
        if (tons == 0)
        {
            return;
        }
        _game.Buy(good, tons);
    }

    private void Sell()
    {
        int good = Ui.ReadInt($"Что продать? (1-{GoodsCount}, 0 — отмена):", 0, GoodsCount) - 1;
        if (good < 0)
        {
            return;
        }
        if (_game.Cargo[good] + _game.Stash[good] == 0)
        {
            _game.Sell(good, 1);   // движок сам запишет в журнал, что товара нет
            return;
        }
        int tons = Math.Min(_game.Cargo[good] + _game.Stash[good], Ui.ReadInt("Сколько тонн? (0 — отмена, 999 — всё):", 0, 999));
        if (tons == 0)
        {
            return;
        }
        _game.Sell(good, tons);
    }

    private void Services()
    {
        IArmed? armed = _game.Armed;
        var lines = new List<string>
        {
            $"{Ui.Paint("[1]", Ui.Amber)} Провизия +5      {ProvPrice * 5} золота",
            $"{Ui.Paint("[2]", Ui.Amber)} Ремонт корпуса +10   {_game.RepairCostPerHp * 10} золота",
        };
        if (armed != null)
        {
            lines.Add($"{Ui.Paint("[3]", Ui.Amber)} Боезапас +{GameEngine.AmmoBatch} залпов   {GameEngine.AmmoUnitPrice * GameEngine.AmmoBatch} золота");
        }
        lines.Add($"{Ui.Paint("[4]", Ui.Amber)} Подмазать стражу   {GameEngine.GuardsBribePrice} золота, подозрение −10");
        lines.Add($"{Ui.Paint("[0]", Ui.Amber)} Назад");
        Ui.Box(lines, Width, Ui.Sea, "Услуги порта");
        int choice = Ui.ReadInt("Услуга:", 0, 4);

        if (choice == 1)
        {
            _game.BuyProvisions();
        }
        else if (choice == 2)
        {
            _game.Repair();
        }
        else if (choice == 3)
        {
            _game.Resupply();
        }
        else if (choice == 4)
        {
            _game.CalmGuards();
        }
    }

    // ---------- тайник ----------
    private void StashMenu()
    {
        while (true)
        {
            var lines = new List<string>
            {
                Ui.Paint($"Тайник: {_game.StashUsed}/{_game.StashCapacity} т   Трюм: свободно {_game.Ship.FreeCapacity} т", Ui.Gray),
                Ui.Paint(Ui.Pad("№ Товар", 16) + Ui.Pad("В трюме", 10, true) + Ui.Pad("В тайнике", 12, true), Ui.Gray),
            };
            for (int g = 0; g < GoodsCount; g++)
            {
                if (GameEngine.Goods[g].Contraband)
                {
                    lines.Add(Ui.Pad($"{g + 1} {ShortNames[g]}", 16) + Ui.Pad($"{_game.Cargo[g]} т", 10, true) + Ui.Pad($"{_game.Stash[g]} т", 12, true));
                }
            }
            lines.Add("");
            lines.Add($"{Ui.Paint("[1]", Ui.Amber)} Спрятать в тайник   {Ui.Paint("[2]", Ui.Amber)} Достать в трюм   {Ui.Paint("[0]", Ui.Amber)} Назад");
            lines.Add(Ui.Paint("В тайник кладут только контрабанду. Его обыскивают реже, чем трюм.", Ui.Gray));
            Ui.Clear();
            Ui.Box(lines, Width, Ui.Amber, "Трюм и тайник");
            int choice = Ui.ReadInt("Действие:", 0, 2);
            if (choice == 0)
            {
                return;
            }
            int good = Ui.ReadInt($"Какой товар? (1-{GoodsCount}, 0 — отмена):", 0, GoodsCount) - 1;
            if (good < 0)
            {
                continue;
            }
            int tons = Ui.ReadInt("Сколько тонн? (0 — отмена, 999 — всё):", 0, 999);
            if (tons == 0)
            {
                continue;
            }
            ActionResult r = choice == 1 ? _game.MoveToStash(good, tons) : _game.MoveToHold(good, tons);
            if (!r.Ok && r.Message.Length > 0)
            {
                Console.WriteLine("  " + Ui.Paint(r.Message, Ui.Red));
                Ui.Pause();
            }
        }
    }

    // ---------- контракты ----------
    private string ContractLine(Contract c) =>
        $"{c.Title}: {c.Tons} т «{ShortNames[c.Good]}» в {GameEngine.Into(c.To)}, награда {c.Reward}, штраф {c.Penalty}, " +
        (c.Deadline > 0 ? $"до дня {c.Deadline}" : $"срок {c.Allow} сут.") +
        (c.RivalDay > 0 ? $", обогнать соперника до дня {c.RivalDay}" : "");

    private void ContractsMenu()
    {
        while (!_game.IsOver)
        {
            var lines = new List<string>();
            lines.Add(Ui.Paint($"Активные ({_game.Active.Count}/{GameEngine.MaxActiveContracts}):", Ui.Gray));
            if (_game.Active.Count == 0)
            {
                lines.Add("  нет");
            }
            for (int i = 0; i < _game.Active.Count; i++)
            {
                Contract c = _game.Active[i];
                string? problem = _game.DeliveryProblem(c);
                lines.AddRange(Ui.Wrap($"{i + 1}. {ContractLine(c)}", Width));
                lines.Add("   " + Ui.Paint(problem == null ? "можно сдать здесь" : "сейчас: " + problem, problem == null ? Ui.Green : Ui.Gray) +
                          Ui.Paint($"  · условие: {c.Condition}", Ui.Gray));
            }
            lines.Add("");
            lines.Add($"{Ui.Paint("[1]", Ui.Amber)} Доска порт-конторы   " +
                      (GameEngine.NpcAtPort(_game.PortIndex) >= 0
                          ? $"{Ui.Paint("[2]", Ui.Amber)} Поговорить с {GameEngine.KeyNpcs[GameEngine.NpcAtPort(_game.PortIndex)].Name}"
                          : Ui.Paint("[2] здесь барыг нет", Ui.Gray)));
            lines.Add($"{Ui.Paint("[3]", Ui.Amber)} Сдать контракт   {Ui.Paint("[4]", Ui.Amber)} Отказаться   {Ui.Paint("[0]", Ui.Amber)} Назад");
            Ui.Clear();
            Ui.Box(lines, Width, Ui.Amber, "Контракты · день " + _game.Day);
            int choice = Ui.ReadInt("Действие:", 0, 4);
            switch (choice)
            {
                case 0:
                    return;
                case 1:
                    OffersMenu(false);
                    break;
                case 2:
                    if (GameEngine.NpcAtPort(_game.PortIndex) >= 0)
                    {
                        OffersMenu(true);
                    }
                    break;
                case 3:
                case 4:
                    if (_game.Active.Count == 0)
                    {
                        break;
                    }
                    int n = Ui.ReadInt("Номер контракта (0 — отмена):", 0, _game.Active.Count);
                    if (n > 0)
                    {
                        int id = _game.Active[n - 1].Id;
                        ActionResult r = choice == 3 ? _game.DeliverContract(id) : _game.AbandonContract(id);
                        if (r.Message.Length > 0)
                        {
                            Console.WriteLine("  " + Ui.Paint(r.Message, r.Ok ? Ui.Green : Ui.Red));
                            Ui.Pause();
                        }
                    }
                    break;
            }
        }
    }

    private void OffersMenu(bool illegal)
    {
        while (true)
        {
            var offers = _game.OffersHere(illegal);
            var lines = new List<string>();
            if (illegal)
            {
                int npc = GameEngine.NpcAtPort(_game.PortIndex);
                lines.Add(Ui.Paint($"{GameEngine.KeyNpcs[npc].Name}, {GameEngine.KeyNpcs[npc].Title}. Доверие {_game.Trust(npc)}/100", Ui.Gray));
                if (_game.Trust(npc) >= 80)
                {
                    lines.AddRange(Ui.Wrap("«" + GameEngine.Secret(npc) + "»", Width));
                }
            }
            if (!illegal)
            {
                lines.AddRange(Ui.Wrap(_game.ClerkNote, Width));
            }
            if (offers.Count == 0)
            {
                lines.Add("Предложений нет, загляните позже.");
            }
            for (int i = 0; i < offers.Count; i++)
            {
                lines.AddRange(Ui.Wrap($"{i + 1}. {ContractLine(offers[i])}", Width));
                foreach (string part in Ui.Wrap(offers[i].Text, Width - 3))
                {
                    lines.Add("   " + Ui.Paint(part, Ui.Gray));
                }
            }
            lines.Add("");
            lines.Add($"{Ui.Paint("[1-9]", Ui.Amber)} Взять контракт   {Ui.Paint("[0]", Ui.Amber)} Назад");
            Ui.Clear();
            Ui.Box(lines, Width, illegal ? Ui.Red : Ui.Sea, illegal ? "Бар: тихие заказы" : "Порт-контора: заказы");
            int n = Ui.ReadInt("Какой взять? (0 — назад):", 0, Math.Max(offers.Count, 0));
            if (n == 0)
            {
                return;
            }
            ActionResult r = _game.AcceptContract(offers[n - 1].Id);
            if (r.Message.Length > 0)
            {
                Console.WriteLine("  " + Ui.Paint(r.Message, r.Ok ? Ui.Green : Ui.Red));
                Ui.Pause();
            }
        }
    }

    // ---------- репутация ----------
    private void ShowReputation()
    {
        Ui.Clear();
        string Level(int v) => v >= 60 ? "высокая" : v >= 20 ? "хорошая" : v > -20 ? "обычная" : "плохая";
        var rep = new List<string>
        {
            $"Репутация торговца      {Ui.Paint(_game.MerchantRep.ToString("+#;-#;0"), Ui.Green)}   ({Level(_game.MerchantRep)})  скидка на покупки {(int)Math.Round(_game.MerchantRep * 0.05)}%",
            Ui.Paint($"С {GameEngine.BigOrderRep}: крупные заказы, с {GameEngine.TwoOrdersRep}: два сразу; меньше пошлина и реже обыски.", Ui.Gray),
            $"Слава контрабандиста    {Ui.Paint(_game.SmugglerFame.ToString("+#;-#;0"), Ui.Amber)}   ({Level(_game.SmugglerFame)})  выше цена из-под полы",
            Ui.Paint($"С {GameEngine.WaryFame} честные купцы сторонятся вас.", Ui.Gray),
            $"Подозрение стражи       {Ui.Paint(_game.Suspicion.ToString(), _game.Suspicion >= 50 ? Ui.Red : Ui.Amber)}/100   каждые 10 очков = +3% к шансу обыска",
            $"Шанс найти тайник      {_game.StashFindPercent()}%",
            Ui.Paint("Подозрение растёт после находок, спадает на 1 за сутки и от «подмазывания».", Ui.Gray),
            "",
            Ui.Paint("Доверие ключевых людей (0–100):", Ui.Gray),
        };
        for (int i = 0; i < GameEngine.KeyNpcs.Count; i++)
        {
            rep.Add($"  {Ui.Pad(GameEngine.KeyNpcs[i].Name, 24)} {_game.Trust(i),3}  ({GameEngine.KeyNpcs[i].Title}, {_game.Ports[GameEngine.KeyNpcs[i].Port].Port.Name})");
        }
        Ui.Box(rep, Width, Ui.Sea, "Репутация");
        Ui.Pause();
    }

    // ---------- плавание ----------
    private void Sail()
    {
        var routes = _game.RoutesFromHere();
        var lines = new List<string>();
        for (int i = 0; i < routes.Count; i++)
        {
            PortInfo info = _game.Ports[routes[i].To];
            string flags = "";
            if (info.Port.BansContraband)
            {
                flags += Ui.Paint("  запрет: " + string.Join(", ", GameEngine.BannedGoods(routes[i].To).Select(x => ShortNames[x])), Ui.Gray);
            }
            if (_game.NeedsLighters(routes[i].To))
            {
                flags += Ui.Paint($"  рейд: шлюпки {GameEngine.LighterFee}", Ui.Gray);
            }
            flags += Ui.Paint($"  пошлина {_game.DutyDue(routes[i].To)}", Ui.Gray);
            CustomsRisk risk = _game.RiskAt(routes[i].To);
            if (risk.SearchPercent > 0)
            {
                flags += Ui.Paint($"  ОБЫСК {risk.SearchPercent}%", Ui.Red);
            }
            lines.Add($"{Ui.Paint($"[{i + 1}]", Ui.Amber)} {Ui.Pad(info.Port.Name, 19)}{routes[i].Days} сут.{flags}");
            string tip = _game.TradeTip(routes[i].To);
            if (tip.Length > 0)
                lines.Add("      " + Ui.Paint(tip, Ui.Gray));
        }
        lines.Add($"{Ui.Paint("[0]", Ui.Amber)} Остаться");
        Ui.Box(lines, Width, Ui.Sea, $"Куда плывём?  (провизии: {_game.Provisions})");
        int choice = Ui.ReadInt("Порт назначения:", 0, routes.Count);
        if (choice == 0)
        {
            return;
        }
        Route route = routes[choice - 1];
        VoyagePlan plan = _game.PlanVoyage(route.To);
        Ui.Box(_game.PlanLines(plan).ToList(), Width, Ui.Sea, $"Курс на {_game.Ports[route.To].Port.Name}");
        if (Ui.ReadInt("1 - отплыть, 0 - остаться:", 0, 1) == 0)
        {
            return;
        }
        string from = _game.CurrentPort.Port.Name;

        if (!_game.Sail(route.To).Ok)
        {
            return;   // мелко или не хватило провизии: причина уже в журнале
        }
        AnimateVoyage(from, _game.CurrentPort.Port.Name, route.Days);

        if (_game.Pending is StormEvent storm)
        {
            Storm(storm);
        }
        else if (_game.Pending is PirateEvent pirates)
        {
            Pirates(pirates);
        }
        else if (_game.Pending is SeaEvent sea)
        {
            SeaMenu(sea);
        }
        if (_game.Pending is PirateEvent ambush)
        {
            Pirates(ambush);   // ложный сигнал бедствия оказался засадой
        }
        if (_game.Pending is CustomsEvent customs)
        {
            Customs(customs);
        }
    }

    private void Customs(CustomsEvent customs)
    {
        while (_game.Pending != null)
        {
            var lines = new List<string>
            {
                "Таможня нашла контрабанду:",
            };
            foreach (SeizedItem item in customs.Items)
            {
                lines.Add($"  {item.Tons} т «{GameEngine.Goods[item.Good].Name}»" + (item.FromStash ? " (из тайника)" : ""));
            }
            lines.Add($"Стоимость находки: {customs.Value} золота");
            lines.Add("");
            lines.Add($"{Ui.Paint("[1]", Ui.Amber)} Заплатить штраф {customs.Fine}   (груз конфискуют)");
            lines.Add($"{Ui.Paint("[2]", Ui.Amber)} Дать взятку {customs.BribeCost}   шанс {(int)(customs.BribeChance * 100)}%, при отказе деньги пропадут");
            lines.Add($"{Ui.Paint("[3]", Ui.Amber)} Сопротивляться   шанс уйти {(int)(customs.ResistChance * 100)}%" + (customs.CanFire ? " (залп)" : ""));
            Ui.Box(lines, Width, Ui.Red, "Обыск!");
            int choice = Ui.ReadInt("Решение:", 1, 3);
            if (!_game.ResolveCustoms((CustomsAction)(choice - 1)).Ok)
            {
                Console.WriteLine("  " + Ui.Paint(_game.Journal[^1].Text, Ui.Red));
                Ui.Pause("Выберите другое решение (Enter)");
            }
        }
    }

    private static void AnimateVoyage(string from, string to, int days)
    {
        const int Track = 34;
        for (int i = 0; i <= Track; i++)
        {
            var track = new System.Text.StringBuilder();
            for (int k = 0; k <= Track; k++)
            {
                track.Append(k == i ? Ui.Paint("▲", Ui.Amber) : Ui.Paint("~", Ui.Sea));
            }
            Console.Write($"\r  {from} {track} {to}{Ui.Paint($"  ({days} сут.)", Ui.Gray)}");
            Ui.Sleep(35);
        }
        Console.WriteLine();
    }

    private void Storm(StormEvent storm)
    {
        var lines = new List<string>
        {
            Ui.Paint($"Сила шторма: {storm.Power}", Ui.Bold) + Ui.Paint($"   осадка судна: {_game.Ship.Draft}", Ui.Gray),
            $"Чем больше осадка, тем меньше потери. Что прикажет капитан {_game.Captain.Name}?",
            "",
        };
        foreach (StormOption option in _game.StormOptions())
        {
            lines.Add($"{Ui.Paint($"[{option.Index + 1}]", Ui.Amber)} {Ui.Pad(option.TacticName, 22)}" +
                      "");
            lines.Add("      " + option.Hint);
        }
        Ui.Box(lines, Width, Ui.Red, "Шторм!");
        int choice = Ui.ReadInt("Тактика:", 1, 3);
        _game.ResolveStorm(choice - 1);
    }

    private void Pirates(PirateEvent pirates)
    {
        while (_game.Pending != null)
        {
            IArmed? armed = _game.Armed;
            var actions = new List<PirateAction>();
            var lines = new List<string>
            {
                $"{(pirates.Widow ? "Бриг «Чёрной Вдовы»" : "Пиратский бриг")}, сила {Ui.Paint(pirates.Strength.ToString(), Ui.Bold)}. " + (armed != null ? "Орудия заряжены." : "Орудий на борту нет."),
                "",
            };
            if (armed != null)
            {
                actions.Add(PirateAction.Fire);
                lines.Add($"{Ui.Paint($"[{actions.Count}]", Ui.Amber)} Открыть огонь   мощь {_game.EffectiveFirepower}, залпов {armed.VolleysLeft}");
            }
            actions.Add(PirateAction.Flee);
            lines.Add($"{Ui.Paint($"[{actions.Count}]", Ui.Amber)} Уйти от боя   шанс {(int)(pirates.EscapeChance * 100)}%");
            actions.Add(PirateAction.Pay);
            lines.Add($"{Ui.Paint($"[{actions.Count}]", Ui.Amber)} Откупиться   {pirates.Ransom} золота");
            actions.Add(PirateAction.Barter);
            lines.Add($"{Ui.Paint($"[{actions.Count}]", Ui.Amber)} Отдать груз вместо золота   (ваш груз для них стоит {_game.BarterValue()})");
            if (_game.CanParley(pirates))
            {
                actions.Add(PirateAction.Parley);
                lines.Add($"{Ui.Paint($"[{actions.Count}]", Ui.Amber)} Договориться: это люди «Чёрной Вдовы», вас знают");
            }
            Ui.Box(lines, Width, Ui.Red, "Пираты по курсу");

            PirateAction action = actions[Ui.ReadInt("Решение:", 1, actions.Count) - 1];
            if (!_game.ResolvePirates(action).Ok)
            {
                Console.WriteLine("  " + Ui.Paint(_game.Journal[^1].Text, Ui.Red));   // например, нет боезапаса
                Ui.Pause("Выберите другое решение (Enter)");
            }
        }
    }

    private void ShowStory()
    {
        while (_game.TakeStory() is { } item)
        {
            Ui.Clear();
            var lines = new List<string>();
            foreach (string part in item.Text.Split('\n'))
            {
                lines.AddRange(part.Length == 0 ? new List<string> { "" } : Ui.Wrap(part, Width - 4));
            }
            Ui.Box(lines, Width, Ui.Amber, item.Title);
            Ui.Pause();
        }
    }

    private void SeaMenu(SeaEvent sea)
    {
        while (_game.Pending != null)
        {
            var lines = new List<string>(Ui.Wrap(sea.Text, Width - 4)) { "" };
            for (int i = 0; i < sea.Options.Count; i++)
            {
                SeaOption o = sea.Options[i];
                string row = $"{Ui.Paint($"[{i + 1}]", Ui.Amber)} {o.Label}" + (o.Hint.Length > 0 ? Ui.Paint("   " + o.Hint, Ui.Gray) : "");
                lines.Add(o.Enabled ? row : Ui.Paint($"[{i + 1}] {o.Label} (недоступно)", Ui.Gray));
            }
            Ui.Box(lines, Width, Ui.Sea, sea.Title);
            int choice = Ui.ReadInt("Решение:", 1, sea.Options.Count);
            if (_game.ResolveSea(choice - 1).Ok)
            {
                Console.WriteLine("  " + _game.Journal[^1].Text);
                Ui.Pause();
                return;
            }
            Ui.Pause("Это сейчас недоступно (Enter)");
        }
    }

    private void AffairsMenu()
    {
        while (!_game.IsOver)
        {
            var lines = new List<string>();
            var acts = new List<Action>();
            void Add(string text, Action a)
            {
                lines.Add($"{Ui.Paint($"[{acts.Count + 1}]", Ui.Amber)} {text}");
                acts.Add(a);
            }
            foreach (UpgradeInfo u in GameEngine.UpgradeList)
            {
                string? why = _game.UpgradeBlocker(u.Id);
                Add($"Верфь: {u.Name} ({u.Price}) " + Ui.Paint(_game.Has(u.Id) ? "[установлено]" : why ?? u.Desc, Ui.Gray),
                    () => Report(_game.BuyUpgrade(u.Id)));
            }
            if (_game.PortIndex == 0)
            {
                if (_game.HasInstallment)
                    Add($"Порт-контора: взнос Грэю ({_game.NextPayment} до {_game.NextPaymentDay}-х суток)", () => Report(_game.PayInterim()));
                Add($"Порт-контора: расплатиться с Грэем (собрано {_game.Progress}/{Goal})", () => Report(_game.Settle()));
            }
            int place = _game.PortIndex;
            StoryPath? pp = place == 0 ? StoryPath.Honest : place == 4 ? StoryPath.Widow : place == 1 ? StoryPath.Deal : null;
            if (pp is { } path)
            {
                PathInfo info = _game.PathOptions().First(p => p.Path == path);
                Add($"{info.Name}: {info.Pitch} " + Ui.Paint(info.Available ? "" : info.Why, Ui.Gray), () => Report(_game.MakePledge(path)));
            }
            lines.Add(Ui.Paint("[0] Назад", Ui.Gray));
            Ui.Box(lines, Width, Ui.Amber, "Дела порта");
            int choice = Ui.ReadInt("Что делаем:", 0, acts.Count);
            if (choice == 0)
            {
                return;
            }
            acts[choice - 1]();
            if (_game.IsOver)
            {
                return;
            }
        }
    }

    private void Report(ActionResult r)
    {
        Console.WriteLine("  " + (r.Message.Length > 0 ? r.Message : _game.Journal[^1].Text));
        Ui.Pause();
    }

    private void Finish()
    {
        DrawPort();
        var endLines = new List<string>();
        foreach (string part in _game.EndText.Split('\n'))
        {
            endLines.AddRange(part.Length == 0 ? new List<string> { "" } : Ui.Wrap(part, Width - 4));
        }
        Ui.Box(endLines, Width, _game.Won ? Ui.Green : Ui.Red,
            _game.Won ? "Конец истории" : "Плавание окончено");
        Ui.Pause("Нажмите Enter, чтобы вернуться в меню");
    }
}
