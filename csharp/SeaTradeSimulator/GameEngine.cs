namespace SeaTradeSimulator;

// Движок игры: правила, состояние и действия игрока. Ничего не печатает и не читает с клавиатуры,
// поэтому им одинаково пользуются консольная версия (Game.cs) и графическая (Godot).
// Всё, где игрок должен принять решение (шторм, пираты, обыск таможни), вынесено в события:
// движок останавливается (Pending) и ждёт ответа.

public enum ShipKind { Sloop, Frigate, Galleon }

public enum NoteKind { Info, Good, Bad, Warn }

public enum PirateAction { Fire, Flee, Pay, Barter, Parley }

public enum CustomsAction { PayFine, Bribe, Resist }
public enum Difficulty { Cabin, Captain, Wolf }

public record GoodInfo(string Name, int BasePrice, bool Contraband);

public record PortInfo(Port Port, int Depth, double[] Mod);

public record Route(int To, int Days);

public record JournalEntry(int Day, string Text, NoteKind Kind);

/// <summary>Результат действия: получилось ли и что записано в журнал (Message пуст, если запись не нужна).</summary>
public record ActionResult(bool Ok, string Message = "");

/// <summary>Событие в пути, на которое игрок должен ответить.</summary>
public abstract record VoyageEvent;

public sealed record StormEvent(int Power) : VoyageEvent;

public sealed record PirateEvent(int Strength, double EscapeChance, int Ransom, bool Widow = false) : VoyageEvent;

/// <summary>Что именно нашли на обыске: товар, тонны и где лежало (тайник или обычный трюм).</summary>
public sealed record SeizedItem(int Good, int Tons, bool FromStash);

/// <summary>Таможня нашла контрабанду. Игрок выбирает: заплатить штраф, дать взятку или сопротивляться.</summary>
public sealed record CustomsEvent(
    IReadOnlyList<SeizedItem> Items, int Value, int Fine, int BribeCost,
    double BribeChance, double ResistChance, bool CanFire) : VoyageEvent;

/// <summary>Вариант ответа на шторм: тактика капитана и что она даст.</summary>
public record StormOption(int Index, string TacticName, StormOutcome Outcome, string Hint);

/// <summary>
/// Событие мира: на время меняет спрос на товар (или на все товары) в порту либо усиливает патрули.
/// О нём заранее ходят слухи: с момента появления и до StartDay.
/// </summary>
public sealed record WorldEvent(
    string Headline, string Rumor, int Port, int Good, double Factor, int StartDay, int EndDay, int SearchBonus = 0)
{
    /// <summary>Good = AllGoods: влияет на все товары порта. NoGoods: только патрули.</summary>
    public const int AllGoods = -1;
    public const int NoGoods = -2;
}

/// <summary>Оценка риска перед заходом в порт: что запрещено, какой шанс обыска и обнаружения тайника.</summary>
public sealed record CustomsRisk(int BannedInHold, int BannedInStash, int SearchPercent, int StashFindPercent, string[] BannedNames);

public partial class GameEngine
{
    public Difficulty Level { get; private set; } = Difficulty.Captain;
    public static string LevelName(Difficulty level) => level switch
    {
        Difficulty.Cabin => "Юнга",
        Difficulty.Wolf => "Морской волк",
        _ => "Капитан",
    };
    public static double DebtFactor(Difficulty level) => level switch { Difficulty.Cabin => 0.75, Difficulty.Wolf => 1.3, _ => 1.0 };
    private static int LevelGold(Difficulty level) => level switch { Difficulty.Cabin => 500, Difficulty.Wolf => 350, _ => StartGold };

    /// <summary>Уровень розыска 0–3 по подозрению стражи.</summary>
    public int Wanted => Suspicion >= 80 ? 3 : Suspicion >= 55 ? 2 : Suspicion >= 30 ? 1 : 0;
    public string WantedName => Wanted switch { 3 => "охота Веры Кассель", 2 => "в розыске", 1 => "на примете", _ => "спокойно" };
    public const int MaxDay = 45;
    public const int ProvPrice = 10;
    public const int AmmoBatch = 5;
    public const int AmmoUnitPrice = 3;
    public const int GoodsCount = 8;
    public static double SeaChance = 0.20, StormBase = 0.22, PirateBase = 0.10;
    public const int StartGold = 400;
    public const int StartProvisions = 10;
    public const int SilkIndex = 3;
    public const int GuardsBribePrice = 80;
    /// <summary>Насколько каждая проданная или купленная тонна двигает цену, и как быстро рынок «успокаивается».</summary>
    public static double PressurePerTon = 0.012;
    public static double PressureDecay = 0.85;
    public static double LegalSpread = 1.0;        // насколько сильно отличаются цены на законный товар между портами
    public static double BlackMarketBonus = 1.35;   // надбавка за продажу запрещённого из-под полы
    public const int LighterFee = 40;               // шлюпки с рейда: галеону в мелкий порт
    private static readonly int[] WagePerDay = { 1, 2, 3 };

    public static readonly IReadOnlyList<GoodInfo> Goods = new GoodInfo[]
    {
        new("Ром", 12, false), new("Зерно", 6, false), new("Пушнина", 22, false), new("Шёлк", 45, true),
        new("Порох", 30, true), new("Древние реликвии", 70, true), new("Лекарственные настойки", 25, true),
        new("Драгоценные камни", 55, true),
    };

    public static readonly IReadOnlyList<(int A, int B, int Days)> Links = new (int, int, int)[]
    {
        (0, 1, 2), (0, 2, 2), (0, 5, 3), (0, 4, 3), (2, 3, 2), (3, 1, 2), (5, 2, 2), (1, 4, 3),
    };

    // Запреты: порт -> номера запрещённых товаров.
    private static readonly int[][] BannedByPort =
    {
        Array.Empty<int>(),        // Лунная Гавань
        new[] { 3, 4, 5, 7 },      // Штормград: шёлк, порох, реликвии, камни
        Array.Empty<int>(),        // Янтарный Мыс
        new[] { 5 },               // Железный Утёс: реликвии
        new[] { 4 },               // Тихая Бухта: порох
        new[] { 3, 6 },            // Призрачный Рейд: шёлк, лекарства
    };

    private static readonly int[] BaseSearch = { 0, 35, 10, 20, 10, 40 };           // базовый шанс обыска, %
    private static readonly int[] GuardStrength = { 0, 70, 40, 55, 40, 70 };        // сила стражи для схватки
    private static readonly double[] BribeBase = { 0.7, 0.15, 0.6, 0.45, 0.6, 0.75 };   // податливость чиновников
    private static readonly int[] StashBase = { 5, 8, 6 };
    private static readonly int[] RepairPerHp = { 2, 3, 4 };

    private readonly List<PortInfo> _ports = new()
    {
        //                                  Ром  Зерно Пушн. Шёлк Порох Реликв. Лекарств. Камни
        new(new Port("Лунная Гавань"), 9, new[] { 1.3, 1.3, 0.85, 0.8, 0.8, 0.9, 0.8, 0.9 }),
        new(new Port("Штормград", true), 9, new[] { 0.9, 0.8, 1.4, 1.7, 1.7, 1.5, 1.1, 1.5 }),
        new(new Port("Янтарный Мыс"), 9, new[] { 1.4, 0.7, 0.8, 1.3, 0.8, 0.75, 0.8, 1.0 }),
        new(new Port("Железный Утёс", true), 9, new[] { 0.8, 0.8, 1.2, 0.8, 1.3, 1.6, 0.9, 1.4 }),
        new(new Port("Тихая Бухта", true), 5, new[] { 0.8, 1.5, 0.7, 0.7, 1.5, 0.85, 1.6, 0.8 }),
        new(new Port("Призрачный Рейд", true), 5, new[] { 1.0, 0.9, 1.0, 2.0, 1.0, 2.0, 1.8, 1.6 }),
    };

    private readonly Random _rng;
    private readonly int[] _cargo = new int[GoodsCount];
    private readonly int[] _stash = new int[GoodsCount];
    private readonly double[] _noise = new double[GoodsCount];
    private readonly double[,] _gameVar = new double[6, GoodsCount];
    private readonly double[,] _ask = new double[6, GoodsCount];   // давление на цену покупки
    private readonly Journal<JournalEntry> _journal = new(50);
    private readonly List<WorldEvent> _events = new();
    private int _nextEventDay;
    private bool _fameGivenHere;
    private int _visitMerchantGain;
    private string _lastEventHeadline = "";

    public GameEngine(Random? rng = null)
    {
        _rng = rng ?? new Random();
        NewNoise();
    }

    // ---------- состояние (наружу только чтение) ----------
    /// <summary>Компания владеет кораблём (композиция, ЛР 2).</summary>
    public TradingCompany Company { get; private set; } = null!;
    public BaseShip Ship => Company.Ship;
    public Captain Captain { get; private set; } = null!;
    public ShipKind Kind { get; private set; }
    public int Hull { get; private set; }
    public int HullMax { get; private set; }
    public int AmmoMax { get; private set; }
    /// <summary>Кошелёк компании: значение типа Gold с перегруженными операторами (ЛР 6).</summary>
    public Gold Purse { get; private set; }

    /// <summary>Число монет для интерфейса.</summary>
    public int Gold => (int)Purse.Coins;
    public int Day { get; private set; } = 1;
    public int Provisions { get; private set; }
    public int PortIndex { get; private set; }
    public bool IsStarted { get; private set; }
    public bool IsOver { get; private set; }
    public bool Won { get; private set; }
    public string EndText { get; private set; } = "";

    /// <summary>Репутация среди обычных торговцев и портовых контор, от −100 до 100.</summary>
    public int MerchantRep { get; private set; }

    /// <summary>Известность среди барыг и подпольных торговцев, от −100 до 100.</summary>
    public int SmugglerFame { get; private set; }

    /// <summary>Насколько стража подозревает игрока, от 0 до 100.</summary>
    public int Suspicion { get; private set; }

    /// <summary>Уровень улучшения тайника (каждый уровень добавляет 5 мест).</summary>
    public int StashLevel { get; private set; }

    /// <summary>Событие, ожидающее ответа (шторм, пираты, обыск); null, если плавание свободно.</summary>
    public VoyageEvent? Pending { get; private set; }

    public IReadOnlyList<PortInfo> Ports => _ports;
    public PortInfo CurrentPort => _ports[PortIndex];
    public IReadOnlyList<int> Cargo => _cargo;
    public IReadOnlyList<int> Stash => _stash;
    public IReadOnlyList<JournalEntry> Journal => _journal.Entries.ToList();

    /// <summary>Сдвиг цены от одной тонны сделки. Галеон возит товар оптом, на нём рынок «просаживается» слабее.</summary>
    public double TonPressure => PressurePerTon * (Kind == ShipKind.Galleon ? GalleonImpact : 1.0);
    public static double GalleonImpact = 0.5;

    public int StashCapacity => StashBase[(int)Kind] + 5 * StashLevel;
    public int StashUsed => CargoMath.TotalTons(_stash);
    public int RepairCostPerHp => RepairPerHp[(int)Kind];
    public int DailyWage => WagePerDay[(int)Kind];

    /// <summary>Судно сидит слишком глубоко для порта: придётся встать на рейде и платить за шлюпки.</summary>
    public bool NeedsLighters(int port) => Ship.Draft > _ports[port].Depth;

    /// <summary>События мира, о которых уже ходят слухи или которые действуют сейчас.</summary>
    public IReadOnlyList<WorldEvent> Events => _events;

    /// <summary>Судно как IArmed; null, если оно безоружно (as не бросает исключений).</summary>
    public IArmed? Armed => Ship as IArmed;

    // ---------- запреты ----------
    public static bool IsBanned(int port, int good) => Array.IndexOf(BannedByPort[port], good) >= 0;

    public bool IsBannedHere(int good) => IsBanned(PortIndex, good);

    public static IReadOnlyList<int> BannedGoods(int port) => BannedByPort[port];

    // ---------- новая игра ----------
    public void StartNewGame(ShipKind kind, string shipName, string captainName, Difficulty level = Difficulty.Captain)
    {
        Port home = _ports[0].Port;   // агрегация: порт существует и без корабля
        Kind = kind;
        Level = level;
        _skipCustoms = false;
        // Судно строится на верфи по образцу: глубокая копия модели под именем игрока.
        Company = new TradingCompany($"Компания капитана {captainName}", BuildShip(kind, shipName));
        (HullMax, AmmoMax) = kind switch
        {
            ShipKind.Sloop => (100, 0),
            ShipKind.Frigate => (140, 6),
            _ => (180, 10),
        };
        Captain = new Captain(captainName, new PushOnTactic());
        Hull = HullMax;
        Array.Clear(_cargo);
        Array.Clear(_stash);
        Array.Clear(_ask);
        Array.Clear(_bid);
        Array.Clear(_bidDay);
        ResetRival();
        _tutorial = false;
        _journal.Clear();
        _events.Clear();
        Purse = new Gold(LevelGold(level));
        Day = 1;
        Provisions = StartProvisions;
        PortIndex = 0;
        MerchantRep = 0;
        SmugglerFame = 0;
        Suspicion = 0;
        StashLevel = 0;
        IsStarted = true;
        IsOver = false;
        Won = false;
        EndText = "";
        Pending = null;
        _fameGivenHere = false;
        _visitMerchantGain = 0;
        _lastEventHeadline = "";
        ResetContracts();
        ResetStory();
        _escorted = false;
        _lastSea = "";

        // у каждой партии свои цены: разброс до 10% на каждый товар в каждом порту
        for (int p = 0; p < _ports.Count; p++)
        {
            for (int g = 0; g < GoodsCount; g++)
            {
                _gameVar[p, g] = 0.9 + 0.2 * _rng.NextDouble();
            }
        }
        NewNoise();
        SpawnWorldEvent();
        _nextEventDay = Day + _rng.Next(5, 9);
        ResetLedger();
        // ЛР 6: перегрузка выбирается по типу переменной; ЛР 5: new GetKind() — раннее связывание.
        Note(Ship is NavyFrigate frigate ? Operations.Salute(frigate) : Operations.Salute(Ship));
        Note($"{KindOf(Ship)} «{shipName}» отходит от причала порта {home.Name}");
        RefreshOffers(0, true);
    }

    // ---------- цены ----------
    private double EventFactor(int port, int good)
    {
        return _events
            .Where(e => e.Port == port && Day >= e.StartDay && Day <= e.EndDay
                        && (e.Good == WorldEvent.AllGoods || e.Good == good))
            .Aggregate(1.0, (factor, e) => factor * e.Factor);
    }

    /// <summary>Рыночная цена товара в текущем порту без поправки на репутацию и давление сделок.</summary>
    private double MarketPrice(int good) =>
        Goods[good].BasePrice * PortMod(PortIndex, good) * _gameVar[PortIndex, good] * _noise[good]
        * EventFactor(PortIndex, good) * GuardPremium(PortIndex, good);

    /// <summary>
    /// Ожидаемая цена товара в любом порту: знание «рынка» без случайных колебаний этого захода.
    /// Нужна подсказкам и боту для проверки баланса.
    /// </summary>
    public double ExpectedPrice(int port, int good) =>
        Goods[good].BasePrice * PortMod(port, good) * _gameVar[port, good] * EventFactor(port, good) * GuardPremium(port, good);

    private double PortMod(int port, int good) =>
        Goods[good].Contraband ? _ports[port].Mod[good] : 1.0 + (_ports[port].Mod[good] - 1.0) * LegalSpread;

    private double BuyFactor() => 1.0 - MerchantRep * 0.0005;

    private int BuyUnit(int good, double extraAsk) =>
        Math.Max(1, (int)Math.Round(MarketPrice(good) * BuyFactor() * NpcPriceFactor(good) * (1.0 + Math.Min(0.4, _ask[PortIndex, good] + extraAsk)),
            MidpointRounding.AwayFromZero));

    private int SellUnit(int good, double extraBid)
    {
        double price = MarketPrice(good) * 0.95 * (1.0 - Math.Min(MaxGlut, Glut(PortIndex, good) + extraBid));
        if (IsBannedHere(good))
        {
            price *= BlackMarketBonus + SmugglerFame * 0.001;   // подпольные покупатели ценят знакомых
        }
        return Math.Max(1, (int)Math.Round(price, MidpointRounding.AwayFromZero));
    }

    /// <summary>Цена покупки одной тонны в текущем порту.</summary>
    public int Price(int good) => BuyUnit(good, 0);

    /// <summary>Подсказка: что из здешних товаров выгоднее всего везти в порт (до трёх названий).</summary>
    public string TradeTip(int port)
    {
        if (port == PortIndex)
            return "";
        var best = Enumerable.Range(0, GoodsCount)
            .Where(g => !IsBannedHere(g) && !IsBanned(port, g))
            .Select(g => (Good: g, Gain: ExpectedPrice(port, g) * 0.95 * (1.0 - Glut(port, g)) - Price(g)))
            .Where(x => x.Gain >= 2)
            .OrderByDescending(x => x.Gain / Price(x.Good))
            .Take(3)
            .Select(x => $"{Goods[x.Good].Name} (+{(int)x.Gain} за т)")
            .ToList();
        return best.Count == 0 ? "" : "выгодно везти: " + string.Join(", ", best);
    }

    /// <summary>Цена продажи одной тонны в текущем порту.</summary>
    public int SellPrice(int good) => SellUnit(good, 0);

    /// <summary>Во сколько обойдётся покупка: каждая следующая тонна чуть дороже (давление спроса).</summary>
    public int QuoteBuy(int good, int tons) =>
        Enumerable.Range(0, Math.Max(0, tons)).Sum(i => BuyUnit(good, TonPressure * i));

    /// <summary>Сколько выручим: каждая следующая тонна продаётся чуть дешевле.</summary>
    public int QuoteSell(int good, int tons) =>
        Enumerable.Range(0, Math.Max(0, tons)).Sum(i => SellUnit(good, TonPressure * i));

    // ---------- торговля ----------
    public ActionResult Buy(int good, int tons)
    {
        if (!CanAct() || good < 0 || good >= GoodsCount || tons <= 0)
        {
            return new ActionResult(false);
        }
        if (IsBannedHere(good) && !BlackMarketOpen(good))
        {
            return Fail($"В порту {_ports[PortIndex].Port.Name} «{Goods[good].Name}» открыто не продают: товар запрещён");
        }
        int cost = QuoteBuy(good, tons);
        if (Purse < new Gold(cost))
        {
            return Fail($"Не хватает золота: нужно {cost}");
        }
        try
        {
            Ship.LoadCargo(tons);   // может бросить CargoCapacityExceededException
        }
        catch (CargoCapacityExceededException error)
        {
            return Fail($"✗ CargoCapacityExceeded: {error.Message}");
        }
        Purse -= new Gold(cost);
        _cargo[good] += tons;
        _ask[PortIndex, good] = Math.Min(0.4, _ask[PortIndex, good] + TonPressure * tons);
        return Done($"куплено {tons} т «{Goods[good].Name}» за {cost}");
    }

    /// <summary>Продаёт товар: сначала из обычного трюма, потом из тайника.</summary>
    public ActionResult Sell(int good, int tons)
    {
        if (!CanAct() || good < 0 || good >= GoodsCount || tons <= 0)
        {
            return new ActionResult(false);
        }
        int have = _cargo[good] + _stash[good];
        if (have == 0)
        {
            return Fail($"На борту нет товара «{Goods[good].Name}»");
        }
        tons = Math.Min(have, tons);
        int income = QuoteSell(good, tons);

        int fromHold = Math.Min(_cargo[good], tons);
        if (fromHold > 0)
        {
            Ship.UnloadCargo(fromHold);
            _cargo[good] -= fromHold;
        }
        _stash[good] -= tons - fromHold;
        Purse += new Gold(income);
        Saturate(PortIndex, good, tons);

        bool banned = IsBannedHere(good);
        string text = banned
            ? $"продано из-под полы {tons} т «{Goods[good].Name}» за {income}"
            : $"продано {tons} т «{Goods[good].Name}» за {income}";
        Note(text, NoteKind.Good);

        if (banned && !_fameGivenHere)
        {
            _fameGivenHere = true;
            int gain = _rng.Next(3, 8);
            ChangeFame(gain);
            Note($"в подполье заговорили о вас: слава контрабандиста +{gain}", NoteKind.Good);
        }
        else if (!banned && income >= 150 && _visitMerchantGain < 2)
        {
            _visitMerchantGain++;
            ChangeMerchant(1);
        }
        return new ActionResult(true, text);
    }

    // ---------- тайник ----------
    public ActionResult MoveToStash(int good, int tons)
    {
        if (!CanAct() || good < 0 || good >= GoodsCount || tons <= 0)
        {
            return new ActionResult(false);
        }
        if (!Goods[good].Contraband)
        {
            return Fail($"В тайник кладут только контрабанду: «{Goods[good].Name}» не подходит");
        }
        tons = Math.Min(tons, _cargo[good]);
        if (tons == 0)
        {
            return Fail($"В трюме нет товара «{Goods[good].Name}»");
        }
        int room = StashCapacity - StashUsed;
        if (room <= 0)
        {
            return Fail($"Тайник полон ({StashCapacity} т)");
        }
        tons = Math.Min(tons, room);
        Ship.UnloadCargo(tons);
        _cargo[good] -= tons;
        _stash[good] += tons;
        return Done($"в тайник спрятано {tons} т «{Goods[good].Name}»");
    }

    public ActionResult MoveToHold(int good, int tons)
    {
        if (!CanAct() || good < 0 || good >= GoodsCount || tons <= 0)
        {
            return new ActionResult(false);
        }
        tons = Math.Min(tons, _stash[good]);
        if (tons == 0)
        {
            return Fail($"В тайнике нет товара «{Goods[good].Name}»");
        }
        tons = Math.Min(tons, Ship.FreeCapacity);
        if (tons <= 0)
        {
            return Fail("Трюм полон");
        }
        try
        {
            Ship.LoadCargo(tons);
        }
        catch (CargoCapacityExceededException error)
        {
            return Fail($"✗ CargoCapacityExceeded: {error.Message}");
        }
        _stash[good] -= tons;
        _cargo[good] += tons;
        return Done($"из тайника в трюм: {tons} т «{Goods[good].Name}»");
    }

    // ---------- услуги порта ----------
    public ActionResult BuyProvisions()
    {
        if (!CanAct())
        {
            return new ActionResult(false);
        }
        if (Purse < new Gold(ProvPrice) * 5)
        {
            return Fail("Не хватает золота");
        }
        Purse -= new Gold(ProvPrice) * 5;
        Provisions += 5;
        _tutProvisions = true;
        return Done("закуплено 5 ед. провизии");
    }

    public ActionResult Repair()
    {
        if (!CanAct())
        {
            return new ActionResult(false);
        }
        int amount = Math.Min(10, HullMax - Hull);
        if (amount <= 0)
        {
            Note("корпус цел");
            return new ActionResult(false, "корпус цел");
        }
        int cost = amount * RepairCostPerHp;
        if (Purse < new Gold(cost))
        {
            return Fail("Не хватает золота");
        }
        Purse -= new Gold(cost);
        Hull += amount;
        return Done($"ремонт: корпус +{amount}");
    }

    public ActionResult Resupply()
    {
        IArmed? armed = Armed;
        if (!CanAct() || armed == null)
        {
            return new ActionResult(false);
        }
        int free = AmmoMax - armed.VolleysLeft;
        if (free <= 0)
        {
            Note("погреба полны");
            return new ActionResult(false, "погреба полны");
        }
        int want = Math.Min(AmmoBatch, free);
        if (Purse < new Gold(AmmoUnitPrice) * want)
        {
            return Fail("Не хватает золота");
        }
        int added = armed.Resupply(want);   // через интерфейс
        Purse -= new Gold(AmmoUnitPrice) * added;
        return Done($"боезапас +{added} залпов");
    }

    /// <summary>Цена «подмазать» стражу, чтобы она меньше интересовалась судном. В неподкупных портах недоступно.</summary>
    public ActionResult CalmGuards()
    {
        if (!CanAct())
        {
            return new ActionResult(false);
        }
        if (Suspicion <= 0)
        {
            return Fail("Стража вами не интересуется");
        }
        if (BribeBase[PortIndex] < 0.4)
        {
            return Fail($"В порту {_ports[PortIndex].Port.Name} стража неподкупна");
        }
        if (Purse < new Gold(GuardsBribePrice))
        {
            return Fail("Не хватает золота");
        }
        Purse -= new Gold(GuardsBribePrice);
        int drop = Math.Min(10, Suspicion);
        ChangeSuspicion(-drop);
        return Done($"страже подкинули {GuardsBribePrice} золота: подозрение −{drop}");
    }

    // ---------- плавание ----------
    public IReadOnlyList<Route> RoutesFromHere() =>
        Links.Where(link => link.A == PortIndex || link.B == PortIndex)
            .Select(link => new Route(link.A == PortIndex ? link.B : link.A, TravelDays(link.A, link.B)))
            .ToList();

    public static int DaysBetween(int from, int to) =>
        // Если маршрута нет, FirstOrDefault вернёт кортеж из нулей.
        Links.FirstOrDefault(link => (link.A == from && link.B == to) || (link.A == to && link.B == from)).Days;

    /// <summary>
    /// Отправляет судно в порт. Если по пути случилось событие (шторм, пираты), оно записано в Pending,
    /// и игра ждёт ResolveStorm / ResolvePirates. Иначе плавание сразу завершено (возможен обыск таможни).
    /// </summary>
    public ActionResult Sail(int destination)
    {
        if (!CanAct() || destination < 0 || destination >= _ports.Count)
        {
            return new ActionResult(false);
        }
        int days = TravelDays(PortIndex, destination);
        if (days == 0)
        {
            return new ActionResult(false);
        }
        PortInfo target = _ports[destination];

        // ЛР 3: using закроет запись о рейсе при любом выходе из метода.
        using var log = new VoyageLog($"{CurrentPort.Port.Name} → {target.Port.Name}", _logbook.Add);

        try
        {
            if (NeedsLighters(destination) && Purse < new Gold(LighterFee))
            {
                throw new PortTooShallowException(Ship.Name, Ship.Draft, target.Port.Name, target.Depth);
            }
            if (Provisions < days)
            {
                throw new NotEnoughProvisionsException(days, Provisions);
            }
        }
        catch (PortTooShallowException error)
        {
            return Fail($"✗ PortTooShallow: {error.Message}");
        }
        catch (NotEnoughProvisionsException error)
        {
            return Fail($"✗ NotEnoughProvisions: {error.Message}");
        }
        finally
        {
            log.Write($"день {Day}: проверки перед выходом выполнены");   // и после успеха, и после отказа
        }

        Provisions -= days;
        if (NeedsLighters(destination))
        {
            Purse -= new Gold(LighterFee);
            Note($"встали на рейде, шлюпки до берега: −{LighterFee}", NoteKind.Warn);
        }
        PortIndex = destination;
        _fameGivenHere = false;
        _visitMerchantGain = 0;
        AdvanceDays(days);
        if (IsOver)
            return new ActionResult(true, "плавание прервано");   // например, вторая просрочка
        NewNoise();
        RefreshOffers(destination);
        string arrival = $"прибытие в {target.Port.Name} ({days} сут. в пути)";
        Note(arrival);

        if (_tutorial)
        {
            FinishVoyage();   // учебные рейсы проходят без происшествий
            return new ActionResult(true, arrival);
        }

        double stormP = StormBase + (days >= 3 ? 0.06 : 0);
        double pirateP = PirateChance(destination, days);
        if (_escorted)
        {
            pirateP = 0;
            _escorted = false;
        }
        double patrolP = PatrolChance();
        double seaP = SeaChance;
        double roll = _rng.NextDouble();
        if (roll < stormP)
        {
            Pending = new StormEvent(_rng.Next(4, 10));
        }
        else if (roll < stormP + pirateP)
        {
            bool widow = Chapter >= 2 && _rng.NextDouble() < 0.4;
            int strength = _rng.Next(25, 111) + (widow ? 15 : 0);
            double esc = Math.Clamp(0.9 - 0.1 * Ship.Draft + (Has(Upgrade.Sails) ? 0.10 : 0), 0.05, 0.95);
            Pending = new PirateEvent(strength, esc, 60 + strength, widow);
        }
        else if (roll < stormP + pirateP + patrolP)
        {
            Pending = MakePatrol();
        }
        else if (roll < stormP + pirateP + patrolP + seaP)
        {
            Pending = MakeSeaEvent();
        }
        else
        {
            FinishVoyage();
        }
        return new ActionResult(true, arrival);
    }

    // ---------- шторм ----------
    private static IStormTactic MakeTactic(int index) => index switch
    {
        0 => new PushOnTactic(),
        1 => new ChangeRouteTactic(),
        _ => new WaitOutTactic(),
    };

    /// <summary>
    /// Три тактики с расчётом последствий. Капитан по очереди примеряет их (динамическое конфигурирование),
    /// сам расчёт судно не меняет.
    /// </summary>
    public IReadOnlyList<StormOption> StormOptions()
    {
        if (Pending is not StormEvent storm)
        {
            return Array.Empty<StormOption>();
        }
        var options = new List<StormOption>();
        for (int i = 0; i < 3; i++)
        {
            Captain.Tactic = MakeTactic(i);
            StormOutcome expected = Captain.Evaluate(Ship, storm.Power);
            (int min, int max) = StormRange(expected.CargoLostPercent);
            bool reefs = i == 0;
            int worst = StormDamage(max, storm.Power) + (reefs ? ReefDamage : 0);
            string hint = $"груз −{min}…{max}%, корпус −{StormDamage(min, storm.Power)}…{worst}, суток +{expected.DaysLost}"
                          + (reefs ? ", можно налететь на рифы" : "")
                          + (worst >= Hull ? " — МОЖНО УТОНУТЬ" : "");
            BaseShip trial = Ship.ShallowCopy();   // прикидка на копии: настоящий трюм не меняется
            trial.UnloadCargo(trial.CurrentCargo * max / 100);
            hint += $", в трюме останется не меньше {trial.CurrentCargo} т";
            options.Add(new StormOption(i, Captain.Tactic.Name, expected, hint));
        }
        return options;
    }

    public ActionResult ResolveStorm(int tacticIndex)
    {
        if (Pending is not StormEvent storm || tacticIndex < 0 || tacticIndex > 2)
        {
            return new ActionResult(false);
        }
        Captain.Tactic = MakeTactic(tacticIndex);
        StormOutcome outcome = Captain.Evaluate(Ship, storm.Power);
        (int min, int max) = StormRange(outcome.CargoLostPercent);
        int percent = _rng.Next(min, max + 1);
        int lost = LoseCargoPercent(percent);
        int damage = StormDamage(percent, storm.Power);
        if (tacticIndex == 0 && _rng.NextDouble() < 0.35)
        {
            damage += ReefDamage;   // напролом: риск удара о рифы
        }
        Hull = Math.Max(0, Hull - damage);

        if (outcome.DaysLost > 0)
        {
            AdvanceDays(outcome.DaysLost);
        }
        Pending = null;
        string text = $"шторм {storm.Power}, «{Captain.Tactic.Name}»: −{lost} т груза, корпус {Hull}/{HullMax}, +{outcome.DaysLost} сут.";
        Note(text, lost > 0 ? NoteKind.Warn : NoteKind.Good);
        FinishVoyage();
        return new ActionResult(true, text);
    }

    // ---------- пираты ----------
    /// <summary>
    /// Ответ на пиратов. Если нечем стрелять (OutOfAmmunitionException), возвращает Ok = false,
    /// событие остаётся, и игрок выбирает другое решение.
    /// </summary>
    private const int ReefDamage = 12;

    // Побитое судно набирает воду: груз страдает сильнее.
    private (int Min, int Max) StormRange(int expected)
    {
        int extra = Hull < HullMax * 0.4 ? 15 : 0;
        return (Math.Clamp(expected / 2 + extra, 0, 100), Math.Clamp(expected * 3 / 2 + extra, 0, 100));
    }

    private static int StormDamage(int percent, int power) => percent / 6 + power / 2;

    public ActionResult ResolvePirates(PirateAction action)
    {
        if (Pending is not PirateEvent pirates)
        {
            return new ActionResult(false);
        }
        IArmed? armed = Armed;
        string text;

        if (action == PirateAction.Fire && armed != null)
        {
            try
            {
                armed.Fire("пиратский бриг");
            }
            catch (OutOfAmmunitionException error)
            {
                return Fail($"✗ OutOfAmmunition: {error.Message}");
            }
            if (EffectiveFirepower >= pirates.Strength)
            {
                Note(Ship.UseSpecialAction(), NoteKind.Good);
                int prize = 40 + pirates.Strength;
                Purse += new Gold(prize);
                if (pirates.Widow)
                {
                    ChangeTrust(4, -10);
                    ChangeFame(5);
                }
                text = $"залп! пираты отбиты, трофеи {prize} золота";
                Note(text, NoteKind.Good);
            }
            else
            {
                text = Hurt("залп не остановил пиратов");
            }
        }
        else if (action == PirateAction.Flee)
        {
            if (_rng.NextDouble() < pirates.EscapeChance)
            {
                if (Ship is TradeSloop)
                {
                    Note(Ship.UseSpecialAction(), NoteKind.Good);
                }
                text = "ускользнули от пиратов без потерь";
                Note(text, NoteKind.Good);
            }
            else
            {
                text = Hurt("уйти не удалось");
            }
        }
        else if (action == PirateAction.Parley && CanParley(pirates))
        {
            ChangeTrust(4, 2);
            text = Describe(new LetterOfMarque("Вдова"));
            Note(text, NoteKind.Good);
        }
        else if (action == PirateAction.Barter && BarterValue() >= pirates.Ransom)
        {
            int need = pirates.Ransom;
            var given = new List<string>();
            int tonsGiven = 0;
            foreach (int g in Enumerable.Range(0, GoodsCount).OrderByDescending(x => Goods[x].BasePrice))
            {
                while (need > 0 && _cargo[g] > 0)
                {
                    _cargo[g]--;
                    Ship.UnloadCargo(1);
                    tonsGiven++;
                    need -= BarterUnit(g);
                    if (!given.Contains(Goods[g].Name)) given.Add(Goods[g].Name);
                }
            }
            text = Describe(new CargoPayment(JoinAll(given), tonsGiven, new Gold(pirates.Ransom / Math.Max(1, tonsGiven))));
            Note(text, NoteKind.Warn);
        }
        else if (action == PirateAction.Pay && Purse >= new Gold(pirates.Ransom))
        {
            Purse -= new Gold(pirates.Ransom);
            text = Describe(new CashPayment(new Gold(pirates.Ransom)));
            Note(text, NoteKind.Warn);
        }
        else if (action == PirateAction.Pay)
        {
            Note("не хватает золота на выкуп", NoteKind.Bad);
            text = Hurt("пираты взяли своё силой");
        }
        else
        {
            return new ActionResult(false);   // стрелять нечем: такого решения нет
        }

        Pending = null;
        FinishVoyage();
        return new ActionResult(true, text);
    }

    private static int BarterUnit(int good) => (int)(Goods[good].BasePrice * 0.8);

    /// <summary>Сколько пираты дадут за ваш груз вместо золота (они берут по 80% базовой цены).</summary>
    public int BarterValue() => Enumerable.Range(0, GoodsCount).Sum(g => _cargo[g] * BarterUnit(g));

    public bool CanParley(PirateEvent e) => e.Widow && (_trust[4] >= 30 || Pledge == StoryPath.Widow);

    private string Hurt(string reason)
    {
        int lost = LoseCargoPercent(30);
        Hull = Math.Max(0, Hull - 15);
        string text = $"{reason}: потеряно {lost} т груза, корпус {Hull}/{HullMax}";
        Note(text, NoteKind.Bad);
        return text;
    }

    // ---------- таможня ----------
    /// <summary>Что и с каким риском вы везёте в порт назначения (или в текущий порт).</summary>
    public CustomsRisk RiskAt(int port)
    {
        int[] banned = BannedByPort[port];
        int hold = banned.Sum(g => _cargo[g]);
        int stash = banned.Sum(g => _stash[g]);
        string[] names = banned.Select(g => Goods[g].Name).ToArray();
        int search = hold + stash == 0 ? 0 : SearchPercent(port, hold);
        return new CustomsRisk(hold, stash, search, StashFindPercent(), names);
    }

    private int SearchPercent(int port, int bannedHoldTons)
    {
        int bonus = _events
            .Where(e => e.Port == port && Day >= e.StartDay && Day <= e.EndDay)
            .Sum(e => e.SearchBonus);
        // честная репутация даёт «зелёный коридор», честный груз в трюме прикрывает контрабанду
        double p = BaseSearch[port] + bonus + 0.3 * Suspicion + 2 * Math.Min(bannedHoldTons, 25)
                   - 0.2 * MerchantRep - 15 * CoverShare;
        return (int)Math.Clamp(Math.Round(p), 0, 95);
    }

    /// <summary>Шанс, что при досмотре найдут тайник, %.</summary>
    public int StashFindPercent() =>
        (int)Math.Clamp(Math.Round(20 + 0.5 * Suspicion - 10 * StashLevel - 15 * CoverShare), 5, 90);

    private double BribeChance(int port) =>
        Math.Clamp(BribeBase[port] + 0.002 * SmugglerFame - 0.003 * Suspicion, 0.05, 0.9);

    private double ResistChance(int port, bool canFire)
    {
        if (canFire)
        {
            return Math.Clamp(0.5 + (Armed!.Firepower - GuardStrength[port]) / 120.0, 0.1, 0.9);
        }
        int strict = BaseSearch[port] >= 35 ? 3 : BaseSearch[port] >= 20 ? 2 : 1;
        return Math.Clamp(0.8 - 0.1 * Ship.Draft - 0.05 * strict, 0.1, 0.8);
    }

    private void Customs()
    {
        if (_tutorial)
        {
            TutorialCustoms();
            return;
        }

        PortInfo here = _ports[PortIndex];
        int hold = 0, stash = 0;
        foreach (int g in BannedByPort[PortIndex])
        {
            hold += _cargo[g];
            stash += _stash[g];
        }
        if (hold + stash == 0)
        {
            return;
        }

        int search = SearchPercent(PortIndex, hold);
        if (_rng.Next(100) >= search)
        {
            return;   // досмотра не было: груз прошёл
        }

        // досмотр: трюм проверяют целиком, тайник найти труднее
        var items = new List<SeizedItem>();
        foreach (int g in BannedByPort[PortIndex])
        {
            if (_cargo[g] == 0)
            {
                continue;
            }
            try
            {
                here.Port.CheckAcceptable(new CargoLot(Goods[g].Name, _cargo[g], true));   // правило 9
            }
            catch (ForbiddenGoodsException)
            {
                items.Add(new SeizedItem(g, _cargo[g], false));
            }
        }
        bool stashFound = stash > 0 && _rng.Next(100) < StashFindPercent();
        if (stashFound)
        {
            foreach (int g in BannedByPort[PortIndex])
            {
                if (_stash[g] > 0)
                {
                    items.Add(new SeizedItem(g, _stash[g], true));
                }
            }
        }

        if (items.Count == 0)
        {
            ChangeSuspicion(3);
            Note($"обыск в {here.Port.Name}: тайник остался незамеченным", NoteKind.Good);
            return;
        }

        int value = 0;
        foreach (SeizedItem item in items)
        {
            value += (int)Math.Round(MarketPrice(item.Good) * item.Tons);
        }
        int fine = (int)Math.Round(value * 0.30);
        int bribe = (int)Math.Round(value * 0.50);
        bool canFire = Armed is { HasAmmunition: true };
        Pending = new CustomsEvent(items, value, fine, bribe, BribeChance(PortIndex), ResistChance(PortIndex, canFire), canFire);
        Note($"таможня {here.Port.Name} нашла контрабанду на {value} золота", NoteKind.Bad);
    }

    public ActionResult ResolveCustoms(CustomsAction action)
    {
        if (Pending is not CustomsEvent c)
        {
            return new ActionResult(false);
        }
        string text;

        switch (action)
        {
            case CustomsAction.PayFine:
            {
                int fine = Math.Min(Gold, c.Fine);
                Purse -= new Gold(fine);
                Seize(c);
                ChangeMerchant(-CaughtPenalty);
                ChangeSuspicion(20);
                ChangeFame(5);
                text = $"груз конфискован, штраф {fine}";
                Note(text, NoteKind.Bad);
                break;
            }
            case CustomsAction.Bribe:
            {
                if (Purse < new Gold(c.BribeCost))
                {
                    return Fail($"Не хватает золота на взятку: нужно {c.BribeCost}");
                }
                Purse -= new Gold(c.BribeCost);
                if (_rng.NextDouble() < c.BribeChance)
                {
                    ChangeSuspicion(5);
                    text = $"взятка {c.BribeCost} принята: стража закрыла глаза, груз при вас";
                    Note(text, NoteKind.Warn);
                }
                else
                {
                    int fine = Math.Min(Gold, c.Fine);
                    Purse -= new Gold(fine);
                    Seize(c);
                    ChangeMerchant(-CaughtPenalty);
                    ChangeSuspicion(25);
                    ChangeFame(5);
                    text = $"взятку не приняли: груз конфискован, штраф {fine}, деньги пропали";
                    Note(text, NoteKind.Bad);
                }
                break;
            }
            default:
            {
                bool useVolley = c.CanFire && Armed is { HasAmmunition: true };
                if (useVolley)
                {
                    Armed!.Fire("таможенный катер");
                }
                ChangeMerchant(-10);
                if (_rng.NextDouble() < c.ResistChance)
                {
                    Hull = Math.Max(0, Hull - 10);
                    ChangeSuspicion(35);
                    ChangeFame(5);
                    text = "вырвались из рук стражи: груз цел, но вас теперь ищут";
                    Note(text, NoteKind.Warn);
                }
                else
                {
                    int fine = Math.Min(Gold, c.Fine * 2);
                    Purse -= new Gold(fine);
                    Hull = Math.Max(0, Hull - 20);
                    Seize(c);
                    ChangeSuspicion(30);
                    ChangeFame(5);
                    text = $"сопротивление подавлено: груз конфискован, штраф {fine}, корпус {Hull}/{HullMax}";
                    Note(text, NoteKind.Bad);
                }
                break;
            }
        }

        Pending = null;
        CheckEnd();
        return new ActionResult(true, text);
    }

    private void Seize(CustomsEvent c)
    {
        foreach (SeizedItem item in c.Items)
        {
            if (item.FromStash)
            {
                _stash[item.Good] -= item.Tons;
            }
            else
            {
                _cargo[item.Good] -= item.Tons;
                Ship.UnloadCargo(item.Tons);
            }
        }
        OnSeized(c);
    }

    // ---------- конец плавания ----------
    private void FinishVoyage()
    {
        CheckEnd();
        if (!IsOver)
        {
            PayDuty();
            if (!_skipCustoms)
            {
                Customs();
                CleanInspection();
            }
        }
        _skipCustoms = false;
        CheckEnd();
    }

    private void CheckEnd()
    {
        if (IsOver)
        {
            return;
        }
        SyncCargoToShip();
        CheckStory();
        if (IsOver)
            return;
        if (Hull <= 0)
        {
            Finish(false, "Корабль затонул.");
        }
        else if (Day > Deadline)
        {
            Finish(false, GoalReached
                ? $"Срок вышел: деньги собраны ({Progress}), но вы не успели расплатиться с Грэем в Лунной Гавани."
                : $"Сезон закончился: собрано {Progress} из {Goal}.");
        }
        else if (IsStranded())
        {
            Finish(false, $"Нечем плыть: пустой трюм, провизии нет, а на новую партию не хватает золота ({Gold}).");
        }
    }

    /// <summary>Тупик: нет груза на продажу, не хватает золота на провизию и дойти до ближайшего порта нечем.</summary>
    private bool IsStranded()
    {
        if (Pending != null || Purse >= new Gold(ProvPrice) * 5 || _cargo.Sum() > 0 || _stash.Sum() > 0)
        {
            return false;
        }
        return Provisions < RoutesFromHere().MinBy(route => route.Days)!.Days;
    }

    private void Finish(bool won, string text)
    {
        IsOver = true;
        Won = won;
        EndText = text;
    }

    // ---------- события мира и слухи ----------
    private (string Headline, string Rumor, int Port, int Good, double Factor, int Bonus)[] Templates { get; } =
    {
        ("Штормград готовится к войне", "В Штормграде готовятся к войне: порох скоро заметно подорожает.", 1, 4, 1.4, 0),
        ("Неурожай в Тихой Бухте", "В Тихой Бухте неурожай: зерно там скоро будет на вес золота.", 4, 1, 1.5, 0),
        ("Аукцион в Янтарном Мысе", "В Янтарном Мысе прошёл крупный аукцион: спрос на шёлк упадёт.", 2, 3, 0.7, 0),
        ("Праздник в Лунной Гавани", "В Лунной Гавани готовят праздник: ром разлетится за считанные дни.", 0, 0, 1.4, 0),
        ("Лихорадка в Тихой Бухте", "В Тихой Бухте начинается лихорадка: лекарственные настойки в большой цене.", 4, 6, 1.5, 0),
        ("Коллекционеры в Призрачном Рейде", "В Призрачный Рейд съезжаются коллекционеры: реликвии пойдут нарасхват.", 5, 5, 1.35, 0),
        ("Пираты закрыли путь к Железному Утёсу", "Пираты перекрыли путь к Железному Утёсу: цены там растут на всё.", 3, WorldEvent.AllGoods, 1.2, 0),
        ("Патрули в Штормграде усилены", "Стража Штормграда усилила патрули: обыски там станут куда чаще.", 1, WorldEvent.NoGoods, 1.0, 15),
        ("Облава в Призрачном Рейде", "В Призрачном Рейде готовят облаву на контрабандистов: стража встанет на уши.", 5, WorldEvent.NoGoods, 1.0, 15),
        ("Новая жила в Железном Утёсе", "В Железном Утёсе нашли новую жилу: драгоценные камни там подешевеют.", 3, 7, 0.75, 0),
    };

    private void SpawnWorldEvent()
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            var t = Templates[_rng.Next(Templates.Length)];
            if (t.Headline == _lastEventHeadline || _events.Any(e => e.Port == t.Port))
            {
                continue;
            }
            int start = Day + 2;
            _events.Add(new WorldEvent(t.Headline, t.Rumor, t.Port, t.Good, t.Factor, start, start + 6, t.Bonus));
            _lastEventHeadline = t.Headline;
            return;
        }
    }

    private void AdvanceDays(int days)
    {
        Day += days;
        int wages = Math.Min(Gold, DailyWage * days);
        if (wages > 0)
        {
            Purse -= new Gold(wages);
            Note($"жалованье команде: −{wages}");
        }
        ChangeSuspicion(-days);   // стража постепенно забывает
        double decay = Math.Pow(PressureDecay, days);   // цены покупки успокаиваются; насыщение сбыта считает Glut
        for (int p = 0; p < _ports.Count; p++)
        {
            for (int g = 0; g < GoodsCount; g++)
            {
                _ask[p, g] *= decay;
            }
        }
        _events.RemoveAll(e => e.EndDay < Day);
        CheckDeadlines();
        CheckStory();
        RivalMoves();
        while (Day >= _nextEventDay && Day <= MaxDay)
        {
            SpawnWorldEvent();
            Note(_events.Count > 0 ? "по портам ходят новые слухи" : "в портах тихо");
            _nextEventDay += _rng.Next(5, 9);
        }
    }

    // ---------- репутация ----------
    private void ChangeMerchant(int delta) => MerchantRep = Math.Clamp(MerchantRep + delta, -100, 100);

    private void ChangeFame(int delta) => SmugglerFame = Math.Clamp(SmugglerFame + delta, -100, 100);

    private void ChangeSuspicion(int delta) => Suspicion = Math.Clamp(Suspicion + delta, 0, 100);

    // ---------- вспомогательное ----------
    private bool CanAct() => IsStarted && !IsOver && Pending == null;

    private void NewNoise()
    {
        for (int i = 0; i < _noise.Length; i++)
        {
            _noise[i] = 0.94 + 0.12 * _rng.NextDouble();
        }
    }

    private void Note(string text, NoteKind kind = NoteKind.Info)
    {
        _journal.Add(new JournalEntry(Day, text, kind));   // старые записи вытесняются сами
    }

    private ActionResult Done(string text, NoteKind kind = NoteKind.Info)
    {
        Note(text, kind);
        CheckEnd();
        return new ActionResult(true, text);
    }

    private ActionResult Fail(string text)
    {
        Note(text, NoteKind.Bad);
        return new ActionResult(false, text);
    }

    // Убрать лишние тонны из учёта по товарам, если судно потеряло груз.
    private void SyncCargoToShip()
    {
        while (_cargo.Sum() > Ship.CurrentCargo)
        {
            _cargo[Enumerable.Range(0, GoodsCount).MaxBy(g => _cargo[g])]--;
        }
    }

    private int LoseCargoPercent(int percent)
    {
        int lost = 0;
        for (int i = 0; i < _cargo.Length; i++)
        {
            int part = _cargo[i] * percent / 100;
            _cargo[i] -= part;
            lost += part;
        }
        Ship.UnloadCargo(lost);
        return lost;
    }
}
