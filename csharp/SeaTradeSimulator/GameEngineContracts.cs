namespace SeaTradeSimulator;

public enum ContractKind { Delivery, Urgent, Supply, Find, Smuggle, Stealth, Stashed, Final }

/// <summary>
/// Контракт. Giver: -1 клерк порт-конторы, 0..4 ключевой персонаж. Груз игрок везёт сам, в порту назначения
/// сдаёт его (он уходит заказчику) и получает награду. Deadline = 0, пока контракт лишь предложен.
/// </summary>
public sealed record Contract(
    int Id, ContractKind Kind, string Title, string Text, int Giver, bool Illegal,
    int From, int To, int Good, int Tons, int Allow, int Deadline, int Reward, int Penalty, bool Dangerous, int RivalDay = 0)
{
    public string Condition => Kind switch
    {
        ContractKind.Stealth => "не допустить конфискации груза",
        ContractKind.Stashed => "груз должен лежать в тайнике",
        ContractKind.Urgent => "успеть в срок, он очень короткий",
        ContractKind.Final => "довезти и сохранить груз",
        _ => "довезти груз в срок",
    };
}

/// <summary>Ключевой персонаж подполья: у каждого свой порт, товары и показатель доверия 0–100.</summary>
public sealed record KeyNpc(string Name, string Title, int Port, int[] Goods, string Intro);

public partial class GameEngine
{
    public const int MaxActiveContracts = 3;

    private static readonly string[] PortAcc = { "Лунную Гавань", "Штормград", "Янтарный Мыс", "Железный Утёс", "Тихую Бухту", "Призрачный Рейд" };

    /// <summary>Название порта в винительном падеже: «плыть в …».</summary>
    public static string Into(int port) => PortAcc[port];

    public static readonly IReadOnlyList<KeyNpc> KeyNpcs = new KeyNpc[]
    {
        new("Борис «Крюк» Марен", "контрабандист", 0, new[] { 3, 6 }, "Слушай сюда, капитан."),
        new("Изабелла Вейн", "торговка редкостями", 2, new[] { 5, 7 }, "Дело деликатное. Лишних вопросов не будет."),
        new("Грегор Шталь", "оружейный барыга", 3, new[] { 4 }, "Без лишних слов. Порох сам себя не довезёт."),
        new("Старик Соломон", "торговец реликвиями", 5, new[] { 5, 7, 6 }, "Старый друг просит об услуге. Тише, стены слушают."),
        new("Элиза Морн", "связная пиратов", 4, new[] { 3, 5, 7 }, "Дорога опасная, платят за это отдельно."),
    };

    // Награда = стоимость груза с запасом + премия за хлопоты. Подобрано ботом (см. проверку баланса).
    public static int HonestBase = 30, HonestPerTon = 9, IllegalBase = 70, IllegalPerTon = 25;

    private static readonly double[] TierMul = { 1.0, 1.1, 1.2, 1.3, 1.45, 1.6 };

    private readonly int[] _trust = new int[5];
    private readonly bool[] _finalDone = new bool[5];
    private readonly List<Contract> _active = new();
    private readonly List<Contract>[] _offers = new List<Contract>[6];
    private readonly int[] _offerDay = new int[6];
    private int _nextContractId = 1;

    public IReadOnlyList<Contract> Active => _active;
    public int ContractsDone { get; private set; }
    public int ContractsFailed { get; private set; }
    public int FinalsDone => _finalDone.Count(x => x);

    public int Trust(int npc) => _trust[npc];

    /// <summary>Ступень доверия 0..5: 20 — особые заказы, 40 — дорогие, 60 — редкие товары, 80 — секреты, 100 — финальное дело.</summary>
    public int TrustTier(int npc) => Math.Min(5, _trust[npc] / 20);

    public static int NpcAtPort(int port)
    {
        for (int i = 0; i < KeyNpcs.Count; i++)
        {
            if (KeyNpcs[i].Port == port)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Грегор не уступает порох тому, кто слишком дружит с его соперницей Элизой.</summary>
    public bool GregorCold => _trust[4] >= 40 && _trust[4] > _trust[2] + 15;

    private void ResetContracts()
    {
        Array.Clear(_trust);
        Array.Clear(_finalDone);
        _active.Clear();
        for (int i = 0; i < _offers.Length; i++)
        {
            _offers[i] = new List<Contract>();
            _offerDay[i] = -100;
        }
        _nextContractId = 1;
        ContractsDone = 0;
        ContractsFailed = 0;
    }

    private void ChangeTrust(int npc, int delta)
    {
        if (npc >= 0)
        {
            _trust[npc] = Math.Clamp(_trust[npc] + delta, 0, 100);
        }
    }

    private bool HasDangerousContractTo(int port) => _active.Any(c => c.Dangerous && c.To == port);

    private bool BlackMarketOpen(int good)
    {
        int npc = NpcAtPort(PortIndex);
        return npc >= 0 && _trust[npc] >= 60 && KeyNpcs[npc].Goods.Contains(good);
    }

    private double NpcPriceFactor(int good)
    {
        double f = 1.0;
        int npc = NpcAtPort(PortIndex);
        if (npc >= 0 && _trust[npc] >= 60 && KeyNpcs[npc].Goods.Contains(good))
        {
            f *= 0.9;   // свои люди отдают по знакомству
        }
        if (PortIndex == 3 && good == 4 && GregorCold)
        {
            f *= 1.25;
        }
        return f;
    }

    // ---------- предложения ----------
    /// <summary>Предложения текущего порта: honest — у клерка, иначе у ключевого персонажа в баре.</summary>
    public IReadOnlyList<Contract> OffersHere(bool illegal) =>
        _tutorial ? TutorialOffers(illegal) : _offers[PortIndex].Where(c => c.Illegal == illegal).ToList();

    private List<(int To, int Days)> Neighbours(int port)
    {
        var list = new List<(int, int)>();
        foreach (var link in Links)
        {
            int other = link.A == port ? link.B : link.B == port ? link.A : -1;
            if (other >= 0)
            {
                list.Add((other, link.Days));
            }
        }
        return list;
    }

    private void RefreshOffers(int port, bool force = false)
    {
        if (!force && Day - _offerDay[port] < OfferRefreshDays)
        {
            return;
        }
        _offerDay[port] = Day;
        _offers[port].Clear();
        for (int attempt = 0; attempt < 12 && _offers[port].Count < ClerkOfferCount; attempt++)
        {
            Contract? c = MakeHonest(port);
            if (c != null)
            {
                _offers[port].Add(c);
            }
        }
        int npc = NpcAtPort(port);
        if (npc >= 0)
        {
            int count = 2 + (TrustTier(npc) >= 1 ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                Contract? c = MakeIllegal(port, npc);
                if (c != null)
                {
                    _offers[port].Add(c);
                }
            }
            if (_trust[npc] >= 100 && !_finalDone[npc])
            {
                Contract? f = MakeFinal(port, npc);
                if (f != null)
                {
                    _offers[port].Add(f);
                }
            }
        }
    }

    private int Roll(int min, int max) => _rng.Next(min, max + 1);

    private Contract? MakeHonest(int port)
    {
        var nb = Neighbours(port);
        if (nb.Count == 0)
        {
            return null;
        }
        var (to, days) = nb[_rng.Next(nb.Count)];
        int roll = _rng.Next(100);
        ContractKind kind = roll < 40 ? ContractKind.Delivery : roll < 60 ? ContractKind.Urgent : roll < 85 ? ContractKind.Supply : ContractKind.Find;

        if (kind == ContractKind.Supply && !BigOrdersOpen)
        {
            kind = ContractKind.Delivery;
        }

        int good;
        int tons;
        int allow;
        double mul;
        int bounty;
        switch (kind)
        {
            case ContractKind.Find:
                good = _rng.Next(2) == 0 ? 5 : 7;
                if (IsBanned(to, good))
                {
                    return null;
                }
                tons = Roll(2, 4);
                allow = days + Roll(4, 6);
                mul = 1.1;
                bounty = 30 * tons;
                break;
            case ContractKind.Supply:
                good = _rng.Next(3);
                tons = Roll(10, 16);
                allow = days + 5;
                mul = 1.1;
                bounty = (int)(0.8 * (HonestBase + HonestPerTon * tons));
                break;
            case ContractKind.Urgent:
                good = PickLegalGood(port, to);
                tons = Roll(3, 8);
                allow = days + 1;
                mul = 1.1;
                bounty = (int)(1.6 * (HonestBase + HonestPerTon * tons));
                break;
            default:
                good = PickLegalGood(port, to);
                tons = Roll(4, 10);
                allow = days + Roll(4, 6);
                mul = 1.1;
                bounty = HonestBase + HonestPerTon * tons;
                break;
        }
        tons = Math.Min(tons, Ship.CargoCapacity);
        // в насыщенный порт платят меньше; известному контрабандисту купцы платят неохотно
        double value = tons * ExpectedPrice(to, good) * (1.0 - Glut(to, good)) * 0.95 * mul;
        int reward = (int)Math.Round((value + bounty) * (MerchantsWary ? 0.85 : 1.0));
        int penalty = (int)Math.Round(reward * 0.5);
        string gname = Goods[good].Name;
        string dest = _ports[to].Port.Name, into = Into(to);
        (string title, string text) = kind switch
        {
            ContractKind.Urgent => ("Срочный груз", $"Клерк просит доставить {tons} т «{gname}» в {into}. Срок очень сжатый."),
            ContractKind.Supply => ("Снабжение порта", $"В порту {dest} не хватает «{gname}». Привезите {tons} т."),
            ContractKind.Find => ("Найти редкость", $"Клиент из порта {dest} ищет «{gname}»: найдите и привезите {tons} т."),
            _ => ("Доставка", $"Доставить {tons} т «{gname}» в {into}."),
        };
        return new Contract(_nextContractId++, kind, title, text, -1, false, port, to, good, tons, allow, 0, reward, penalty, false);
    }

    private int PickLegalGood(int from, int to)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            int g = _rng.Next(GoodsCount);
            if (!IsBanned(from, g) && !IsBanned(to, g))
            {
                return g;
            }
        }
        return 0;
    }

    private Contract? MakeIllegal(int port, int npc)
    {
        var nb = Neighbours(port);
        if (nb.Count == 0)
        {
            return null;
        }
        KeyNpc who = KeyNpcs[npc];
        int tier = TrustTier(npc);
        for (int attempt = 0; attempt < 12; attempt++)
        {
            int good = who.Goods[_rng.Next(who.Goods.Length)];
            var (to, days) = nb[_rng.Next(nb.Count)];
            bool banned = IsBanned(to, good);
            ContractKind kind;
            if (npc == 3)
            {
                kind = ContractKind.Stashed;   // Соломон любит тихие вещи, а не грубую контрабанду
            }
            else
            {
                if (!banned)
                {
                    continue;
                }
                int r = _rng.Next(100);
                kind = r < 45 ? ContractKind.Smuggle : r < 80 ? ContractKind.Stealth : ContractKind.Stashed;
            }
            int cap = kind == ContractKind.Stashed ? StashCapacity : Math.Min(Ship.CargoCapacity, 12);
            int tons = Math.Min(Roll(3, 6) + tier, cap);
            if (tons <= 0)
            {
                continue;
            }
            double kindMul = kind switch { ContractKind.Smuggle => 1.0, ContractKind.Stealth => 1.3, _ => 1.15 };
            bool dangerous = npc == 4;
            if (dangerous)
            {
                kindMul *= 1.25;
            }
            int allow = days + Roll(2, 4);
            int reward = (int)Math.Round(tons * ExpectedPrice(to, good) * 0.95 * 1.2 + (IllegalBase + IllegalPerTon * tons) * kindMul * TierMul[tier]);
            reward = (int)Math.Round(reward * (1.0 + 0.003 * Math.Max(0, SmugglerFame)));
            int penalty = (int)Math.Round(reward * 0.4);
            string gname = Goods[good].Name, into = Into(to);
            (string title, string text) = kind switch
            {
                ContractKind.Stealth => ("Незаметный рейс", $"{who.Intro} Нужно доставить {tons} т «{gname}» в {into} и не дать таможне ничего найти."),
                ContractKind.Stashed => ("Двойное дно", $"{who.Intro} Доставить {tons} т «{gname}» в {into}. Груз должен ехать только в тайнике."),
                _ => ("Тихий груз", $"{who.Intro} Доставить {tons} т «{gname}» в {into}."),
            };
            return new Contract(_nextContractId++, kind, title, text, npc, true, port, to, good, tons, allow, 0, reward, penalty, dangerous);
        }
        return null;
    }

    private Contract? MakeFinal(int port, int npc)
    {
        var nb = Neighbours(port);
        if (nb.Count == 0)
        {
            return null;
        }
        KeyNpc who = KeyNpcs[npc];
        var (to, days) = nb[_rng.Next(nb.Count)];
        int good = who.Goods[0];
        int tons = Math.Min(5, Math.Min(StashCapacity, Ship.CargoCapacity));
        string gname = Goods[good].Name, into = Into(to);
        string text = $"{who.Name} доверяет вам больше всех. Последнее дело: {tons} т «{gname}» в {into}. Награда королевская, ошибаться нельзя.";
        return new Contract(_nextContractId++, ContractKind.Final, $"Последнее дело: {who.Name.Split(' ')[0]}", text, npc, true,
            port, to, good, tons, days + 4, 0, 900, 300, npc == 4);
    }

    // ---------- действия ----------
    public ActionResult AcceptContract(int id)
    {
        if (!CanAct())
        {
            return new ActionResult(false);
        }
        Contract? c = OffersHere(false).Concat(OffersHere(true)).FirstOrDefault(x => x.Id == id);
        if (c == null)
        {
            return Fail("Это предложение уже недоступно");
        }
        if (_active.Count >= MaxActiveContracts)
        {
            return Fail($"Уже взято {MaxActiveContracts} контракта: больше нельзя");
        }
        if (!c.Illegal && _active.Count(x => !x.Illegal) >= HonestLimit)
        {
            return Fail(HonestLimit == 1
                ? "Клерк: сначала сдайте прежний заказ. Два сразу доверяют только с репутацией торговца от 25"
                : "Клерк: у вас уже два его заказа, сначала сдайте");
        }
        int cap = c.Kind == ContractKind.Stashed ? StashCapacity : Ship.CargoCapacity;
        if (c.Tons > cap)
        {
            return Fail(c.Kind == ContractKind.Stashed ? "В тайник столько не влезет" : "В трюм столько не влезет");
        }
        int days = TravelDays(PortIndex, c.To);
        if (days == 0)
        {
            return Fail("Ваше судно не дойдёт до порта назначения");
        }
        if (days > c.Allow)
        {
            return Fail("Не успеть в срок");
        }
        _offers[PortIndex].Remove(c);
        Contract taken = c with { Deadline = Day + c.Allow, RivalDay = RivalRuns(c) ? Day + days + RivalSlack : 0 };
        _active.Add(taken);
        if (taken.RivalDay > 0)
        {
            MeetRival(taken);
        }
        return Done($"взят контракт «{c.Title}»: {c.Tons} т «{Goods[c.Good].Name}» в {Into(c.To)} до дня {taken.Deadline}");
    }

    /// <summary>Можно ли сдать контракт прямо сейчас; если нет, возвращает причину.</summary>
    public string? DeliveryProblem(Contract c)
    {
        if (PortIndex != c.To)
        {
            return $"сдавать в порту {_ports[c.To].Port.Name}";
        }
        if (Day > c.Deadline)
        {
            return "срок вышел";
        }
        int have = c.Kind == ContractKind.Stashed ? _stash[c.Good] : _cargo[c.Good] + _stash[c.Good];
        if (have < c.Tons)
        {
            return c.Kind == ContractKind.Stashed
                ? $"в тайнике {_stash[c.Good]} т из {c.Tons}"
                : $"на борту {have} т из {c.Tons}";
        }
        return null;
    }

    public ActionResult DeliverContract(int id)
    {
        if (!CanAct())
        {
            return new ActionResult(false);
        }
        Contract? c = _active.FirstOrDefault(x => x.Id == id);
        if (c == null)
        {
            return new ActionResult(false);
        }
        string? problem = DeliveryProblem(c);
        if (problem != null)
        {
            return Fail($"Сдать нельзя: {problem}");
        }
        int fromHold = c.Kind == ContractKind.Stashed ? 0 : Math.Min(_cargo[c.Good], c.Tons);
        int fromStash = c.Tons - fromHold;
        _cargo[c.Good] -= fromHold;
        _stash[c.Good] -= fromStash;
        Saturate(PortIndex, c.Good, c.Tons);
        if (fromHold > 0)
        {
            Ship.UnloadCargo(fromHold);
        }
        _active.Remove(c);
        TutorialDelivered(c.Id);
        bool late = RivalWasFirst(c);
        int reward = PayFor(c, Day);
        Purse += new Gold(reward);
        ContractsDone++;
        if (c.Illegal)
        {
            ChangeFame(4);
            ChangeTrust(c.Giver, c.Kind == ContractKind.Final ? 0 : 10);
            if (c.Kind == ContractKind.Final)
            {
                _finalDone[c.Giver] = true;
            }
        }
        else
        {
            ChangeMerchant(late ? 1 : 3);
        }
        return late
            ? Done($"контракт «{c.Title}»: {RivalName} успел раньше, заплатили только +{reward}", NoteKind.Warn)
            : Done($"контракт «{c.Title}» выполнен: +{reward} золота", NoteKind.Good);
    }

    public ActionResult AbandonContract(int id)
    {
        if (!CanAct())
        {
            return new ActionResult(false);
        }
        Contract? c = _active.FirstOrDefault(x => x.Id == id);
        if (c == null)
        {
            return new ActionResult(false);
        }
        _active.Remove(c);
        ChangeTrust(c.Giver, -4);
        if (c.Illegal)
        {
            ChangeFame(-2);
        }
        else
        {
            ChangeMerchant(-2);
        }
        return Done($"отказ от контракта «{c.Title}»: доверие и репутация чуть упали", NoteKind.Warn);
    }

    private void FailContract(Contract c, string reason)
    {
        _active.Remove(c);
        ContractsFailed++;
        int fine = Math.Min(Gold, c.Penalty);
        Purse -= new Gold(fine);
        ChangeTrust(c.Giver, c.Kind == ContractKind.Final ? -15 : -8);
        if (c.Illegal)
        {
            ChangeFame(-5);
        }
        else
        {
            ChangeMerchant(-6);
        }
        Note($"контракт «{c.Title}» провален ({reason}): штраф {fine}", NoteKind.Bad);
    }

    private void CheckDeadlines()
    {
        foreach (Contract c in _active.Where(x => Day > x.Deadline).ToList())
        {
            FailContract(c, "срок вышел");
        }
    }

    private void OnSeized(CustomsEvent seized)
    {
        foreach (Contract c in _active.Where(x => x.Kind == ContractKind.Stealth).ToList())
        {
            if (seized.Items.Any(i => i.Good == c.Good))
            {
                FailContract(c, "груз конфискован");
            }
        }
    }

    /// <summary>Что ключевой персонаж рассказывает на доверии 80+.</summary>
    public static string Secret(int npc) => npc switch
    {
        0 => "Грэй когда-то сам возил контрабанду через мой бар. Потом выкупил верфь на чужие деньги и забыл, откуда они.",
        1 => "Вера Кассель берёт взятки. Но не деньгами: ей нужны имена. Запомни это, прежде чем с ней торговаться.",
        2 => "Порох в Железном Утёсе перекупает «Чёрная Вдова». Не пираты, а те, кто с ними торгует. Спроси Элизу, чьими руками.",
        3 => "«Чёрная Вдова» когда-то была торговым судном. Её капитан продал не груз, а команду. Реликвия с её кормы лежит у меня в подвале.",
        _ => "Грэй должен «Вдове» не меньше, чем тебе должен он. Когда долги сойдутся, кому-то придётся выбирать сторону.",
    };
}
