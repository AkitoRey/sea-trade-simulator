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
                        new SeaOption($"Выкупить его груз за {cost}", $"5 т «{Goods[_seaGood].Name}» по полцены", Gold >= cost && space),
                        new SeaOption("Пройти мимо", "репутация чуть упадёт"),
                    });
            }
            case "fisher":
                return new SeaEvent(id, "Рыбацкая лодка",
                    "Старый рыбак машет рукой. У него свежая рыба и, по слухам, вести из всех портов.",
                    new[]
                    {
                        new SeaOption("Купить слух", "15 золота", Gold >= 15),
                        new SeaOption("Купить свежей рыбы", "12 золота: +3 провизии", Gold >= 12),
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
                        new SeaOption("Купить провизии", "28 золота: +4 провизии", Gold >= 28),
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
            case "derelict":
                if (option == 1) { text = "корабль остался за кормой"; break; }
                AdvanceDays(1);
                double r = _rng.NextDouble();
                if (r < 0.5)
                {
                    int gold = _rng.Next(50, 141);
                    Gold += gold;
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
                    Gold += pay;
                    ChangeMerchant(4);
                    text = $"помогли торговцу: награда {pay}, репутация растёт";
                    kind = NoteKind.Good;
                }
                else if (option == 1)
                {
                    Gold -= _seaPrice * 5;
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
                    Gold -= 15;
                    text = "рыбак пошептал на ухо: " + FisherTip();
                    kind = NoteKind.Good;
                }
                else if (option == 1)
                {
                    Gold -= 12;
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
                        Gold += gold;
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
                    Gold += gold;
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
                        Gold += pay;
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
                    text = "присоединились к каравану (+1 сутки): в следующем рейсе пираты вас не тронут";
                    kind = NoteKind.Good;
                }
                else if (option == 1)
                {
                    Gold -= 28;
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
