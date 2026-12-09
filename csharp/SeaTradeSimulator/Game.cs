namespace SeaTradeSimulator;

/// <summary>
/// Консольный интерфейс игры: меню, рынок, плавание, штормы, пираты, досмотр.
/// Правила и состояние живут в GameEngine, здесь только ввод и вывод.
/// Построена на классах ЛР 5 (BaseShip, IArmed, Captain, исключения).
/// </summary>
public class Game
{
    private const int Width = 76;
    private const int Goal = GameEngine.Goal;
    private const int MaxDay = GameEngine.MaxDay;
    private const int GoodsCount = GameEngine.GoodsCount;
    private const int ProvPrice = GameEngine.ProvPrice;
    private const int RepairPrice = GameEngine.RepairPrice;
    private const int AmmoPrice = GameEngine.AmmoPrice;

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
        Console.WriteLine($"    {Ui.Gray}лабораторная работа 5 · полиморфизм{Ui.Reset}\n");
    }

    private static void ShowRules()
    {
        Ui.Clear();
        Ui.Box(new[]
        {
            $"Накопите {Ui.Paint(Goal.ToString(), Ui.Amber)} золота за {MaxDay} суток.",
            "",
            "• Покупайте товар там, где он дёшев, и продавайте там, где дорог.",
            "• Выходите в плавание по маршрутам между портами.",
            "• В пути бывают шторма (выбираете тактику капитана) и пираты.",
            "• Орудия есть только у фрегата и галеона (интерфейс IArmed).",
            "• Шёлк — контрабанда: в Бийске и Камне-на-Оби его нельзя продать,",
            "  а на досмотре его конфискуют.",
            "• Галеон слишком глубоко сидит и не войдёт в мелкие порты.",
            "• Провизия тратится каждые сутки в пути, корпус чинят в порту.",
            "• Стартовый капитал: 400 золота.",
        }, Width, Ui.Sea, "Правила");
        Ui.Pause();
    }

    private bool NewGame()
    {
        Ui.Clear();
        Ui.Box(new[]
        {
            Ui.Paint("[1] Торговый шлюп", Ui.Bold),
            "    трюм 40 т · осадка 2 · корпус 70 · орудий нет",
            "    быстрый и мелкосидящий, от пиратов только уходит",
            "",
            Ui.Paint("[2] Военный фрегат", Ui.Bold),
            "    трюм 80 т · осадка 4 · корпус 110 · мощь залпа 54",
            "    отобьётся от большинства пиратов, боезапас 6 залпов",
            "",
            Ui.Paint("[3] Тяжёлый галеон", Ui.Bold),
            "    трюм 200 т · осадка 7 · корпус 160 · мощь залпа 128",
            "    огромный трюм, но в мелкие порты не войдёт",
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

        _game = new GameEngine();
        _game.StartNewGame((ShipKind)(kind - 1), shipName, captainName);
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
            Row("Корпус", Ui.Bar(_game.Hull, _game.HullMax, 26, _game.Hull * 4 < _game.HullMax ? Ui.Red : Ui.Green), $"{_game.Hull}/{_game.HullMax}"),
            Row("Провизия", Ui.Bar(_game.Provisions, 30, 26, _game.Provisions < 6 ? Ui.Red : Ui.Amber), $"{_game.Provisions} ед."),
        };
        if (armed != null)
        {
            status.Add(Row("Боезапас", Ui.Bar(armed.VolleysLeft, _game.AmmoMax, 26, Ui.Amber), $"{armed.VolleysLeft}/{_game.AmmoMax} залпов"));
        }
        status.Add(Row("Цель", Ui.Bar(_game.Gold, Goal, 26, Ui.Green), $"{_game.Gold}/{Goal} золота"));
        Ui.Box(status, Width, Ui.Amber, $"{here.Port.Name} · день {_game.Day}/{MaxDay} · золото {_game.Gold}");

        var market = new List<string>
        {
            Ui.Paint(Ui.Pad("№ Товар", 22) + Ui.Pad("Цена", 8, true) + Ui.Pad("Продажа", 10, true) + Ui.Pad("На борту", 12, true), Ui.Gray),
        };
        for (int g = 0; g < GoodsCount; g++)
        {
            string name = $"{g + 1} {GameEngine.Goods[g].Name}";
            if (GameEngine.Goods[g].Contraband)
            {
                name += here.Port.BansContraband ? Ui.Paint(" (запрет)", Ui.Red) : Ui.Paint(" (контрабанда)", Ui.Gray);
            }
            market.Add(Ui.Pad(name, 22) + Ui.Pad(_game.Price(g).ToString(), 8, true)
                       + Ui.Pad(Ui.Paint(_game.SellPrice(g).ToString(), Ui.Green), 10, true)
                       + Ui.Pad($"{_game.Cargo[g]} т", 12, true));
        }
        Ui.Box(market, Width, Ui.Sea, "Рынок");

        var journal = _game.Journal.TakeLast(6).Select(n => $"день {n.Day}: {Colored(n)}").ToList();
        if (journal.Count == 0)
        {
            journal.Add(Ui.Paint("записей пока нет", Ui.Gray));
        }
        Ui.Box(journal, Width, Ui.Gray, "Судовой журнал");

        Console.WriteLine($"  {Ui.Paint("[1]", Ui.Amber)} Купить   {Ui.Paint("[2]", Ui.Amber)} Продать   " +
                          $"{Ui.Paint("[3]", Ui.Amber)} Услуги   {Ui.Paint("[4]", Ui.Amber)} Плыть   {Ui.Paint("[0]", Ui.Amber)} В меню");
    }

    // ---------- порт ----------
    private void PortLoop()
    {
        while (!_game.IsOver)
        {
            DrawPort();
            int choice = Ui.ReadInt("Действие:", 0, 4);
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
                default:
                    Sail();
                    break;
            }
        }
        Finish();
    }

    private void Buy()
    {
        int good = Ui.ReadInt("Что купить? (1-4, 0 — отмена):", 0, GoodsCount) - 1;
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
        int good = Ui.ReadInt("Что продать? (1-4, 0 — отмена):", 0, GoodsCount) - 1;
        if (good < 0)
        {
            return;
        }
        if (_game.Cargo[good] == 0)
        {
            _game.Sell(good, 1);   // движок сам запишет в журнал, что товара нет
            return;
        }
        int tons = Math.Min(_game.Cargo[good], Ui.ReadInt("Сколько тонн? (0 — отмена, 999 — всё):", 0, 999));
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
            $"{Ui.Paint("[2]", Ui.Amber)} Ремонт корпуса +10   {RepairPrice * 10} золота",
        };
        if (armed != null)
        {
            lines.Add($"{Ui.Paint("[3]", Ui.Amber)} Боезапас +2 залпа   {AmmoPrice * 2} золота");
        }
        lines.Add($"{Ui.Paint("[0]", Ui.Amber)} Назад");
        Ui.Box(lines, Width, Ui.Sea, "Услуги порта");
        int choice = Ui.ReadInt("Услуга:", 0, armed != null ? 3 : 2);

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
                flags += Ui.Paint("  контрабанда запрещена", Ui.Red);
            }
            if (info.Depth < 7)
            {
                flags += Ui.Paint($"  мелко (глубина {info.Depth})", Ui.Gray);
            }
            lines.Add($"{Ui.Paint($"[{i + 1}]", Ui.Amber)} {Ui.Pad(info.Port.Name, 15)}{routes[i].Days} сут.{flags}");
        }
        lines.Add($"{Ui.Paint("[0]", Ui.Amber)} Остаться");
        Ui.Box(lines, Width, Ui.Sea, $"Куда плывём?  (провизии: {_game.Provisions})");
        int choice = Ui.ReadInt("Порт назначения:", 0, routes.Count);
        if (choice == 0)
        {
            return;
        }
        Route route = routes[choice - 1];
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
                      $"потеря груза {option.Outcome.CargoLostPercent}%, суток {option.Outcome.DaysLost}");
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
                $"Пиратский бриг, сила {Ui.Paint(pirates.Strength.ToString(), Ui.Bold)}. " + (armed != null ? "Орудия заряжены." : "Орудий на борту нет."),
                "",
            };
            if (armed != null)
            {
                actions.Add(PirateAction.Fire);
                lines.Add($"{Ui.Paint($"[{actions.Count}]", Ui.Amber)} Открыть огонь   мощь {armed.Firepower}, залпов {armed.VolleysLeft}");
            }
            actions.Add(PirateAction.Flee);
            lines.Add($"{Ui.Paint($"[{actions.Count}]", Ui.Amber)} Уйти от боя   шанс {(int)(pirates.EscapeChance * 100)}%");
            actions.Add(PirateAction.Pay);
            lines.Add($"{Ui.Paint($"[{actions.Count}]", Ui.Amber)} Откупиться   {pirates.Ransom} золота");
            Ui.Box(lines, Width, Ui.Red, "Пираты по курсу");

            PirateAction action = actions[Ui.ReadInt("Решение:", 1, actions.Count) - 1];
            if (!_game.ResolvePirates(action).Ok)
            {
                Console.WriteLine("  " + Ui.Paint(_game.Journal[^1].Text, Ui.Red));   // например, нет боезапаса
                Ui.Pause("Выберите другое решение (Enter)");
            }
        }
    }

    private void Finish()
    {
        DrawPort();
        Ui.Box(new[] { Ui.Paint(_game.EndText, Ui.Bold) }, Width, _game.Won ? Ui.Green : Ui.Red,
            _game.Won ? "Компания процветает" : "Плавание окончено");
        Ui.Pause("Нажмите Enter, чтобы вернуться в меню");
    }
}
