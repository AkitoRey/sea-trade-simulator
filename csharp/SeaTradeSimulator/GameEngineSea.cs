namespace SeaTradeSimulator;

// Морские события: встречи в пути, где у игрока есть несколько вариантов и у каждого свои последствия.

public sealed record SeaOption(string Label, string Hint = "", bool Enabled = true);

/// <summary>Встреча в море. Id определяет сценарий, Options — варианты ответа (ResolveSea по индексу).</summary>
public sealed record SeaEvent(string Id, string Title, string Text, IReadOnlyList<SeaOption> Options) : VoyageEvent;

public partial class GameEngine
{
    private string _lastSea = "";
    private bool _trap;                 // для ложного сигнала бедствия: решено при встрече, скрыто от игрока
    private int _seaGood, _seaPrice;    // товар и цена за тонну для сделки с торговцем
    private bool _escorted;             // присоединились к каравану: пиратов в следующем рейсе не будет

    private static readonly (string Id, double Weight)[] SeaTable =
    {
        ("derelict", 1.0), ("merchant", 1.2), ("fisher", 1.2), ("debris", 1.0),
        ("island", 0.8), ("distress", 1.0), ("caravan", 0.8), ("secret", 0.7),
    };

    private SeaEvent MakeSeaEvent()
    {
        string id;
        do
        {
            double total = SeaTable.Sum(t => t.Weight), r = _rng.NextDouble() * total;
            id = SeaTable[^1].Id;
            foreach (var t in SeaTable)
            {
                if ((r -= t.Weight) < 0)
                {
                    id = t.Id;
                    break;
                }
            }
        }
        while (id == _lastSea);
        _lastSea = id;

        switch (id)
        {
            case "derelict":
                return new SeaEvent(id, "Брошенный корабль",
                    "На волнах дрейфует корабль без флага. Паруса порваны, на палубе ни души. Может, там остался груз. А может, и не только груз.",
                    new[] { new SeaOption("Обыскать", "1 сутки, есть риск"), new SeaOption("Пройти мимо") });
            case "merchant":
            {
                _seaGood = _rng.Next(3);
                _seaPrice = Math.Max(1, (int)Math.Round(Goods[_seaGood].BasePrice * 0.55));
                int cost = _seaPrice * 5;
                bool space = Ship.CurrentCargo + 5 <= Ship.CargoCapacity;
                return new SeaEvent(id, "Торговец в беде",
                    "Небольшая шхуна просит помощи: сломана мачта, провизия на исходе. Капитан готов расплатиться чем угодно.",
                    new[]
                    {
                        new SeaOption("Помочь провизией", "−2 провизии, награда и репутация", Provisions >= 3),
                        new SeaOption($"Выкупить его груз за {cost}", $"5 т «{Goods[_seaGood].Name}» по полцены", Purse >= new Gold(cost) && space),
                        new SeaOption("Пройти мимо", "репутация чуть упадёт"),
                    });
            }
            case "fisher":
                return new SeaEvent(id, "Рыбацкая лодка",
                    "Старый рыбак машет рукой. У него свежая рыба и, по слухам, вести из всех портов.",
                    new[]
                    {
                        new SeaOption("Купить слух", "15 золота", Purse >= new Gold(15)),
                        new SeaOption("Купить свежей рыбы", "12 золота: +3 провизии", Purse >= new Gold(12)),
                        new SeaOption("Поболтать и уйти"),
                    });
            case "debris":
                return new SeaEvent(id, "Плавающие обломки",
                    "Среди волн качаются бочки и доски: видимо, чей-то корабль недавно разбило штормом.",
                    new[] { new SeaOption("Выловить обломки", "возможна добыча, возможен ущерб"), new SeaOption("Обойти стороной") });
            case "island":
                return new SeaEvent(id, "Неизвестный остров",
                    "Прямо по курсу берег, которого нет на карте. Над скалами вьются чайки, на песке виден след лодки.",
                    new[] { new SeaOption("Высадиться", "1 сутки: родник, схрон или засада"), new SeaOption("Нанести на карту и плыть дальше") });
            case "distress":
            {
                _trap = _rng.NextDouble() < 0.6;
                bool armed = Armed is { HasAmmunition: true };
                return new SeaEvent(id, "Сигнал бедствия",
                    "С парусника замечена просьба о помощи: красный флаг и дым. Но на этом пути пираты тоже любят дым.",
                    new[]
                    {
                        new SeaOption("Подойти на помощь", "рискованно"),
                        new SeaOption("Предупредительный залп", "тратит залп, проверит, засада ли это", armed),
                        new SeaOption("Проигнорировать"),
                    });
            }
            case "caravan":
                return new SeaEvent(id, "Торговый караван",
                    "К вам подходит караван из пяти судов с охраной. Капитан приглашает присоединиться: так безопаснее.",
                    new[]
                    {
                        new SeaOption("Идти с караваном", "+1 сутки, следующий рейс без пиратов"),
                        new SeaOption("Купить провизии", "28 золота: +4 провизии", Purse >= new Gold(28)),
                        new SeaOption("Идти своим курсом"),
                    });
            default:
                return new SeaEvent("secret", "Бутылка с запиской",
                    "В воде покачивается запечатанная бутылка. Печать незнакомая, но почерк торопливый.",
                    new[] { new SeaOption("Вскрыть и прочитать"), new SeaOption("Выбросить обратно") });
        }
    }

    public ActionResult ResolveSea(int option)
    {
        if (Pending is not SeaEvent ev || option < 0 || option >= ev.Options.Count || !ev.Options[option].Enabled)
        {
            return new ActionResult(false);
        }
        Pending = null;
        string text = "";
        NoteKind kind = NoteKind.Info;
        bool ambush = false;

        switch (ev.Id)
        {
            case "patrol":
                text = ResolvePatrol(option, out kind);
                break;
            case "derelict":
                if (option == 1) { text = "корабль остался за кормой"; break; }
                AdvanceDays(1);
                double r = _rng.NextDouble();
                if (r < 0.5)
                {
                    int gold = _rng.Next(50, 141);
                    Purse += new Gold(gold);
                    int g = _rng.Next(3), tons = Math.Min(_rng.Next(2, 5), Ship.CargoCapacity - Ship.CurrentCargo);
                    string extra = "";
                    if (tons > 0)
                    {
                        AddCargo(g, tons);
                        extra = $" и {tons} т «{Goods[g].Name}»";
                    }
                    text = $"на корабле нашли {gold} золота{extra}";
                    kind = NoteKind.Good;
                }
                else if (r < 0.75)
                {
                    Hull = Math.Max(0, Hull - 12);
                    text = $"это ловушка: сгнившая палуба рухнула, корпус {Hull}/{HullMax}";
                    kind = NoteKind.Bad;
                }
                else if (r < 0.9)
                {
                    Provisions = Math.Max(0, Provisions - 2);
                    text = "в трюме была гниль и крысы: часть вашей провизии испорчена (−2)";
                    kind = NoteKind.Warn;
                }
                else
                {
                    text = "корабль пуст, только крысы и пыль";
                }
                break;

            case "merchant":
                if (option == 0)
                {
                    Provisions -= 2;
                    int pay = _rng.Next(40, 91);
                    Purse += new Gold(pay);
                    ChangeMerchant(4);
                    text = $"помогли торговцу: награда {pay}, репутация растёт";
                    kind = NoteKind.Good;
                }
                else if (option == 1)
                {
                    Purse -= new Gold(_seaPrice * 5);
                    AddCargo(_seaGood, 5);
                    text = $"выкупили груз торговца: 5 т «{Goods[_seaGood].Name}» за {_seaPrice * 5}";
                    kind = NoteKind.Good;
                }
                else
                {
                    ChangeMerchant(-2);
                    text = "прошли мимо терпящего бедствие: в портах это запомнят";
                    kind = NoteKind.Warn;
                }
                break;

            case "fisher":
                if (option == 0)
                {
                    Purse -= new Gold(15);
                    text = "рыбак пошептал на ухо: " + FisherTip();
                    kind = NoteKind.Good;
                }
                else if (option == 1)
                {
                    Purse -= new Gold(12);
                    Provisions += 3;
                    text = "купили свежей рыбы: провизия +3";
                }
                else
                {
                    text = "поболтали с рыбаком о погоде и разошлись";
                }
                break;

            case "debris":
                if (option == 1) { text = "обломки остались позади"; break; }
                double d = _rng.NextDouble();
                if (d < 0.55)
                {
                    int g = _rng.Next(3), tons = Math.Min(_rng.Next(1, 4), Ship.CargoCapacity - Ship.CurrentCargo);
                    if (tons > 0)
                    {
                        AddCargo(g, tons);
                        text = $"выловили {tons} т «{Goods[g].Name}»: бочки почти не промокли";
                    }
                    else
                    {
                        int gold = _rng.Next(20, 51);
                        Purse += new Gold(gold);
                        text = $"места в трюме нет, зато в ящике нашлось {gold} золота";
                    }
                    kind = NoteKind.Good;
                }
                else if (d < 0.8)
                {
                    Hull = Math.Max(0, Hull - 5);
                    text = $"в борт ударила доска с гвоздями: корпус {Hull}/{HullMax}";
                    kind = NoteKind.Warn;
                }
                else
                {
                    text = "выловили только мокрые доски";
                }
                break;

            case "island":
                if (option == 1) { text = "остров нанесён на карту"; break; }
                AdvanceDays(1);
                double i = _rng.NextDouble();
                if (i < 0.35)
                {
                    Provisions += 4;
                    text = "на острове нашли родник и плоды: провизия +4";
                    kind = NoteKind.Good;
                }
                else if (i < 0.55 && Ship.CurrentCargo < Ship.CargoCapacity)
                {
                    AddCargo(5, 1);
                    text = "в пещере нашли древнюю реликвию (1 т) — запрещённый груз";
                    kind = NoteKind.Good;
                }
                else if (i < 0.8)
                {
                    int gold = _rng.Next(60, 151);
                    Purse += new Gold(gold);
                    text = $"нашли старый пиратский схрон: {gold} золота";
                    kind = NoteKind.Good;
                }
                else
                {
                    Hull = Math.Max(0, Hull - 10);
                    text = $"на берегу засада: отбились, но корпус {Hull}/{HullMax}";
                    kind = NoteKind.Bad;
                }
                break;

            case "distress":
                if (option == 0)
                {
                    if (_trap)
                    {
                        int strength = _rng.Next(25, 71);
                        Pending = new PirateEvent(strength, Math.Clamp(0.9 - 0.1 * Ship.Draft, 0.05, 0.95), 60 + strength);
                        Note("сигнал был приманкой: из-за скал выходят пираты", NoteKind.Bad);
                        ambush = true;
                        text = "засада!";
                    }
                    else
                    {
                        int pay = _rng.Next(50, 101);
                        Purse += new Gold(pay);
                        ChangeMerchant(4);
                        text = $"спасли команду: награда {pay}, репутация растёт";
                        kind = NoteKind.Good;
                    }
                }
                else if (option == 1)
                {
                    Armed!.Fire("корабль в бедствии");
                    if (_trap)
                    {
                        ChangeFame(2);
                        text = "после залпа «пострадавшие» бросились врассыпную: это была засада, пираты упустили добычу";
                        kind = NoteKind.Good;
                    }
                    else
                    {
                        ChangeMerchant(-3);
                        text = "залп по настоящему бедствию: команда перепугана и разнесёт слух";
                        kind = NoteKind.Bad;
                    }
                }
                else
                {
                    if (!_trap)
                    {
                        ChangeMerchant(-3);
                    }
                    text = _trap ? "прошли мимо; позже услышите, что на этом месте брали корабли" : "прошли мимо настоящего бедствия: это запомнят";
                    kind = NoteKind.Warn;
                }
                break;

            case "caravan":
                if (option == 0)
                {
                    AdvanceDays(1);
                    ChangeSuspicion(-6);
                    ChangeMerchant(2);
                    _escorted = true;
                    Note(EscortReport(), NoteKind.Good);
                    text = "присоединились к каравану (+1 сутки): в следующем рейсе пираты вас не тронут";
                    kind = NoteKind.Good;
                }
                else if (option == 1)
                {
                    Purse -= new Gold(28);
                    Provisions += 4;
                    text = "закупили у каравана провизии: +4";
                }
                else
                {
                    text = "караван ушёл своим курсом";
                }
                break;

            default:   // secret
                if (option == 1) { text = "бутылка ушла на дно"; break; }
                kind = NoteKind.Good;
                if (Chapter == 1)
                {
                    ChangeTrust(0, 3);
                    text = "записка: «Грэй не тот, кем кажется. Спроси Бориса, откуда у него верфь». Борис будет рад, что вы читаете между строк";
                }
                else if (Chapter == 2)
                {
                    _events.Add(new WorldEvent("Облава в Штормграде", "Вера Кассель готовит облаву в Штормграде: обыски там станут частыми.",
                        1, WorldEvent.NoGoods, 1.0, Day, Day + 6, 20));
                    text = "записка: «Вера готовит облаву на Штормград, неделю там лучше не бывать». Теперь вы предупреждены";
                }
                else
                {
                    ChangeTrust(4, 4);
                    text = "записка от Элизы: «Вдова ждёт. Но не всех». Она явно присматривается к вам";
                }
                break;
        }

        Note(text, kind);
        if (!ambush)
        {
            FinishVoyage();
        }
        return new ActionResult(true, text);
    }

    // ---------- патруль ----------
    private bool _skipCustoms;     // патруль уже разобрался с нами: в порту повторно не обыскивают
    private int _patrolBribe;

    private static bool IsContraband(int good) => Goods[good].Contraband;
    private int ContrabandIn(int[] place) => Enumerable.Range(0, GoodsCount).Where(IsContraband).Sum(g => place[g]);

    private double PatrolChance()
    {
        double chance = Wanted switch
        {
            0 => ContrabandIn(_cargo) + ContrabandIn(_stash) > 0 ? 0.07 : 0,
            1 => 0.10,
            2 => 0.18,
            _ => 0.26,
        };
        return chance * (Level == Difficulty.Cabin ? 0.6 : Level == Difficulty.Wolf ? 1.3 : 1.0);
    }

    private double PatrolEscapeChance() =>
        Math.Clamp(0.9 - 0.08 * Ship.Draft + (Has(Upgrade.Sails) ? 0.10 : 0) - 0.08 * Wanted, 0.1, 0.9);

    private SeaEvent MakePatrol()
    {
        int hold = ContrabandIn(_cargo);
        _patrolBribe = 40 + 40 * Wanted + 8 * hold;
        bool vera = Wanted == 3;
        string text = vera
            ? "Катер под личным вымпелом Веры Кассель. Она знает ваш корабль, и её люди денег не берут."
            : "Сторожевой катер приказывает лечь в дрейф. В море стража считает контрабандой весь шёлк, порох, реликвии, настойки и камни.";
        text += $" Ваш розыск: {WantedName}.";
        return new SeaEvent("patrol", "Патруль!", text, new[]
        {
            new SeaOption("Принять досмотр", hold + ContrabandIn(_stash) == 0
                ? "прятать нечего: подозрение спадёт" : "трюм проверят, тайник могут не найти"),
            new SeaOption($"Дать взятку {_patrolBribe}", vera ? "не берут" : "могут и не взять", !vera && Purse >= new Gold(_patrolBribe)),
            new SeaOption("Уходить на всех парусах", $"шанс {(int)Math.Round(PatrolEscapeChance() * 100)}%, иначе обстрел"),
            new SeaOption("Выбросить груз за борт", $"потеряете {hold} т из трюма, улик не будет", hold > 0),
        });
    }

    private string ResolvePatrol(int option, out NoteKind kind)
    {
        _skipCustoms = true;
        kind = NoteKind.Warn;
        switch (option)
        {
            case 1:
                Purse -= new Gold(_patrolBribe);
                if (_rng.NextDouble() < 0.85 - 0.15 * Wanted)
                {
                    ChangeSuspicion(4);
                    return $"патруль взял {_patrolBribe} и отвернул: груз при вас";
                }
                ChangeSuspicion(10);
                return "деньги взяли, а досмотр всё равно устроили: " + PatrolSearch(1, out kind);
            case 2:
                if (_rng.NextDouble() < PatrolEscapeChance())
                {
                    ChangeSuspicion(10);
                    ChangeFame(3);
                    return "оторвались от патруля, но ваши паруса запомнили";
                }
                Hull = Math.Max(0, Hull - 20);
                ChangeSuspicion(15);
                return $"догнали и дали залп (корпус {Hull}/{HullMax}): " + PatrolSearch(2, out kind);
            case 3:
                var dumped = new List<SeizedItem>();
                foreach (int g in Enumerable.Range(0, GoodsCount).Where(g => IsContraband(g) && _cargo[g] > 0))
                    dumped.Add(new SeizedItem(g, _cargo[g], false));
                TakeAway(dumped);
                string rest = ContrabandIn(_stash) > 0 ? "; тайник " + PatrolSearch(1, out kind) : "; патруль ничего не нашёл";
                return "груз ушёл за борт" + rest;
            default:
                return PatrolSearch(1, out kind);
        }
    }

    private string PatrolSearch(int fineMultiplier, out NoteKind kind)
    {
        var items = new List<SeizedItem>();
        bool stashFound = ContrabandIn(_stash) > 0 && _rng.Next(100) < StashFindPercent();
        foreach (int g in Enumerable.Range(0, GoodsCount).Where(IsContraband))
        {
            if (_cargo[g] > 0)
                items.Add(new SeizedItem(g, _cargo[g], false));
            if (stashFound && _stash[g] > 0)
                items.Add(new SeizedItem(g, _stash[g], true));
        }

        if (items.Count == 0)
        {
            ChangeSuspicion(-12);
            kind = NoteKind.Good;
            return "досмотр ничего не нашёл, подозрение спадает";
        }

        int value = items.Sum(i => (int)Math.Round(MarketPrice(i.Good) * i.Tons));
        int fine = Math.Min(Gold, value * 30 * fineMultiplier / 100);
        Purse -= new Gold(fine);
        TakeAway(items);
        ChangeMerchant(-CaughtPenalty);
        ChangeSuspicion(15);
        ChangeFame(3);
        kind = NoteKind.Bad;
        return $"контрабанду конфисковали, штраф {fine}";
    }

    // Убирает груз с борта и проваливает «незаметные» заказы на него.
    private void TakeAway(List<SeizedItem> items)
    {
        if (items.Count > 0)
            Seize(new CustomsEvent(items, 0, 0, 0, 0, 0, false));
    }

    private void AddCargo(int good, int tons)
    {
        _cargo[good] += tons;
        Ship.LoadCargo(tons);
    }

    private string FisherTip()
    {
        WorldEvent? e = _events.FirstOrDefault();
        if (e != null)
        {
            return e.Rumor;
        }
        int bestPort = 0, bestGood = 0;
        double best = 0;
        for (int p = 0; p < _ports.Count; p++)
        {
            for (int g = 0; g < GoodsCount; g++)
            {
                if (_ports[p].Mod[g] > best)
                {
                    best = _ports[p].Mod[g];
                    bestPort = p;
                    bestGood = g;
                }
            }
        }
        return $"в порту {_ports[bestPort].Port.Name} «{Goods[bestGood].Name}» идёт по самой высокой цене.";
    }
}
