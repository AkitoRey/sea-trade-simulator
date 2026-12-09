namespace SeaTradeSimulator;

// Движок игры: правила, состояние и действия игрока. Ничего не печатает и не читает с клавиатуры,
// поэтому им одинаково пользуются консольная версия (Game.cs) и графическая (Godot).
// Вся «ячейка решений» (шторм, пираты) вынесена в события: движок останавливается и ждёт ответа игрока.

public enum ShipKind { Sloop, Frigate, Galleon }

public enum NoteKind { Info, Good, Bad, Warn }

public enum PirateAction { Fire, Flee, Pay }

public record GoodInfo(string Name, int BasePrice, bool Contraband);

public record PortInfo(Port Port, int Depth, double[] Mod);

public record Route(int To, int Days);

public record JournalEntry(int Day, string Text, NoteKind Kind);

/// <summary>Результат действия: получилось ли и что записано в журнал (Message пуст, если запись не нужна).</summary>
public record ActionResult(bool Ok, string Message = "");

/// <summary>Событие в пути, на которое игрок должен ответить.</summary>
public abstract record VoyageEvent;

public sealed record StormEvent(int Power) : VoyageEvent;

public sealed record PirateEvent(int Strength, double EscapeChance, int Ransom) : VoyageEvent;

/// <summary>Вариант ответа на шторм: тактика капитана и что она даст.</summary>
public record StormOption(int Index, string TacticName, StormOutcome Outcome);

public class GameEngine
{
    public const int Goal = 3000;
    public const int MaxDay = 45;
    public const int ProvPrice = 3;
    public const int RepairPrice = 4;
    public const int AmmoPrice = 20;
    public const int GoodsCount = 4;
    public const int StartGold = 400;
    public const int StartProvisions = 12;
    public const int SilkIndex = 3;

    public static readonly IReadOnlyList<GoodInfo> Goods = new GoodInfo[]
    {
        new("Ром", 12, false), new("Зерно", 6, false), new("Пушнина", 22, false), new("Шёлк", 45, true),
    };

    public static readonly IReadOnlyList<(int A, int B, int Days)> Links = new (int, int, int)[]
    {
        (0, 1, 2), (0, 2, 3), (0, 5, 2), (0, 4, 3), (2, 3, 2), (3, 1, 3), (5, 2, 3), (1, 4, 2),
    };

    private readonly List<PortInfo> _ports = new()
    {
        new(new Port("Барнаул"), 9, new[] { 1.0, 0.7, 1.2, 1.3 }),
        new(new Port("Бийск", true), 9, new[] { 1.2, 1.0, 0.8, 2.0 }),
        new(new Port("Томск"), 9, new[] { 0.8, 1.1, 1.0, 1.5 }),
        new(new Port("Новосибирск"), 9, new[] { 1.1, 0.9, 1.3, 1.2 }),
        new(new Port("Рубцовск"), 5, new[] { 0.9, 1.3, 0.7, 1.6 }),
        new(new Port("Камень-на-Оби", true), 5, new[] { 1.3, 1.2, 0.9, 2.2 }),
    };

    private readonly Random _rng;
    private readonly int[] _cargo = new int[GoodsCount];
    private readonly double[] _noise = new double[GoodsCount];
    private readonly List<JournalEntry> _journal = new();

    public GameEngine(Random? rng = null)
    {
        _rng = rng ?? new Random();
        NewNoise();
    }

    // ---------- состояние (наружу только чтение) ----------
    public BaseShip Ship { get; private set; } = null!;
    public Captain Captain { get; private set; } = null!;
    public int Hull { get; private set; }
    public int HullMax { get; private set; }
    public int AmmoMax { get; private set; }
    public int Gold { get; private set; }
    public int Day { get; private set; } = 1;
    public int Provisions { get; private set; }
    public int PortIndex { get; private set; }
    public bool IsStarted { get; private set; }
    public bool IsOver { get; private set; }
    public bool Won { get; private set; }
    public string EndText { get; private set; } = "";

    /// <summary>Событие, ожидающее ответа (шторм или пираты); null, если плавание свободно.</summary>
    public VoyageEvent? Pending { get; private set; }

    public IReadOnlyList<PortInfo> Ports => _ports;
    public PortInfo CurrentPort => _ports[PortIndex];
    public IReadOnlyList<int> Cargo => _cargo;
    public IReadOnlyList<JournalEntry> Journal => _journal;

    /// <summary>Судно как IArmed; null, если оно безоружно (as не бросает исключений).</summary>
    public IArmed? Armed => Ship as IArmed;

    // ---------- новая игра ----------
    public void StartNewGame(ShipKind kind, string shipName, string captainName)
    {
        Port home = _ports[0].Port;
        switch (kind)
        {
            case ShipKind.Sloop:
                Ship = new TradeSloop(shipName, 40, home);
                HullMax = 70;
                AmmoMax = 0;
                break;
            case ShipKind.Frigate:
                Ship = new NavyFrigate(shipName, 80, home, 6);
                HullMax = 110;
                AmmoMax = 6;
                break;
            default:
                Ship = new Galleon(shipName, 200, home, 10);
                HullMax = 160;
                AmmoMax = 10;
                break;
        }
        Captain = new Captain(captainName, new PushOnTactic());
        Hull = HullMax;
        Array.Clear(_cargo);
        _journal.Clear();
        Gold = StartGold;
        Day = 1;
        Provisions = StartProvisions;
        PortIndex = 0;
        IsStarted = true;
        IsOver = false;
        Won = false;
        EndText = "";
        Pending = null;
        NewNoise();
        Note($"судно «{shipName}» отходит от причала в Барнауле");
    }

    // ---------- цены ----------
    public int Price(int good)
    {
        double raw = Goods[good].BasePrice * _ports[PortIndex].Mod[good] * _noise[good];
        return Math.Max(1, (int)Math.Round(raw, MidpointRounding.AwayFromZero));
    }

    public int SellPrice(int good) =>
        Math.Max(1, (int)Math.Round(Price(good) * 0.95, MidpointRounding.AwayFromZero));

    // ---------- торговля ----------
    public ActionResult Buy(int good, int tons)
    {
        if (!CanAct() || good < 0 || good >= GoodsCount || tons <= 0)
        {
            return new ActionResult(false);
        }
        int cost = Price(good) * tons;
        if (Gold < cost)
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
        Gold -= cost;
        _cargo[good] += tons;
        return Done($"куплено {tons} т «{Goods[good].Name}» за {cost}");
    }

    public ActionResult Sell(int good, int tons)
    {
        if (!CanAct() || good < 0 || good >= GoodsCount || tons <= 0)
        {
            return new ActionResult(false);
        }
        if (_cargo[good] == 0)
        {
            return Fail($"На борту нет товара «{Goods[good].Name}»");
        }
        tons = Math.Min(_cargo[good], tons);
        var lot = new CargoLot(Goods[good].Name, tons, Goods[good].Contraband);
        try
        {
            _ports[PortIndex].Port.CheckAcceptable(lot);   // правило 9
        }
        catch (ForbiddenGoodsException error)
        {
            return Fail($"✗ ForbiddenGoodsError: {error.Message}");
        }
        Ship.UnloadCargo(tons);
        _cargo[good] -= tons;
        int income = SellPrice(good) * tons;
        Gold += income;
        return Done($"продано {tons} т «{Goods[good].Name}» за {income}", NoteKind.Good);
    }

    // ---------- услуги порта ----------
    public ActionResult BuyProvisions()
    {
        if (!CanAct())
        {
            return new ActionResult(false);
        }
        if (Gold < ProvPrice * 5)
        {
            return Fail("Не хватает золота");
        }
        Gold -= ProvPrice * 5;
        Provisions += 5;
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
        if (Gold < amount * RepairPrice)
        {
            return Fail("Не хватает золота");
        }
        Gold -= amount * RepairPrice;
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
        if (Gold < AmmoPrice * 2)
        {
            return Fail("Не хватает золота");
        }
        int added = armed.Resupply(2);   // через интерфейс
        if (added == 0)
        {
            Note("погреба полны");
            return new ActionResult(false, "погреба полны");
        }
        Gold -= AmmoPrice * added;
        return Done($"боезапас +{added} залпа");
    }

    // ---------- плавание ----------
    public IReadOnlyList<Route> RoutesFromHere()
    {
        var routes = new List<Route>();
        foreach (var link in Links)
        {
            if (link.A == PortIndex)
            {
                routes.Add(new Route(link.B, link.Days));
            }
            else if (link.B == PortIndex)
            {
                routes.Add(new Route(link.A, link.Days));
            }
        }
        return routes;
    }

    public static int DaysBetween(int from, int to)
    {
        foreach (var link in Links)
        {
            if ((link.A == from && link.B == to) || (link.A == to && link.B == from))
            {
                return link.Days;
            }
        }
        return 0;
    }

    /// <summary>
    /// Отправляет судно в порт. Если по пути случилось событие (шторм, пираты), оно записано в Pending,
    /// и игра ждёт ResolveStorm / ResolvePirates. Иначе плавание сразу завершено.
    /// </summary>
    public ActionResult Sail(int destination)
    {
        if (!CanAct() || destination < 0 || destination >= _ports.Count)
        {
            return new ActionResult(false);
        }
        int days = DaysBetween(PortIndex, destination);
        if (days == 0)
        {
            return new ActionResult(false);
        }
        PortInfo target = _ports[destination];

        try
        {
            if (Ship.Draft > target.Depth)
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

        Day += days;
        Provisions -= days;
        PortIndex = destination;
        NewNoise();
        string arrival = $"прибытие в {target.Port.Name} ({days} сут. в пути)";
        Note(arrival);

        double roll = _rng.NextDouble();
        if (roll < 0.30)
        {
            Pending = new StormEvent(_rng.Next(4, 10));
        }
        else if (roll < 0.55)
        {
            int strength = _rng.Next(25, 111);
            Pending = new PirateEvent(strength, 0.9 - 0.1 * Ship.Draft, 60 + strength);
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
            options.Add(new StormOption(i, Captain.Tactic.Name, Captain.Evaluate(Ship, storm.Power)));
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
        int lost = LoseCargoPercent(outcome.CargoLostPercent);
        Hull = Math.Max(0, Hull - (outcome.CargoLostPercent / 6 + 1));
        Day += outcome.DaysLost;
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
            if (armed.Firepower >= pirates.Strength)
            {
                int prize = 40 + pirates.Strength;
                Gold += prize;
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
                text = "ускользнули от пиратов без потерь";
                Note(text, NoteKind.Good);
            }
            else
            {
                text = Hurt("уйти не удалось");
            }
        }
        else if (action == PirateAction.Pay && Gold >= pirates.Ransom)
        {
            Gold -= pirates.Ransom;
            text = $"откупились от пиратов за {pirates.Ransom}";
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

    private string Hurt(string reason)
    {
        int lost = LoseCargoPercent(30);
        Hull = Math.Max(0, Hull - 15);
        string text = $"{reason}: потеряно {lost} т груза, корпус {Hull}/{HullMax}";
        Note(text, NoteKind.Bad);
        return text;
    }

    // ---------- конец плавания ----------
    private void FinishVoyage()
    {
        CheckEnd();
        if (!IsOver)
        {
            Customs();
        }
        CheckEnd();
    }

    private void Customs()
    {
        PortInfo here = _ports[PortIndex];
        int silk = _cargo[SilkIndex];
        if (!here.Port.BansContraband || silk == 0)
        {
            return;
        }
        if (_rng.NextDouble() < 0.6)
        {
            Ship.UnloadCargo(silk);
            _cargo[SilkIndex] = 0;
            Gold = Math.Max(0, Gold - 100);
            Note($"таможня в {here.Port.Name}: конфисковано {silk} т шёлка, штраф 100", NoteKind.Bad);
        }
        else
        {
            Note($"таможня в {here.Port.Name}: контрабанду не нашли", NoteKind.Warn);
        }
    }

    private void CheckEnd()
    {
        if (IsOver)
        {
            return;
        }
        SyncCargoToShip();
        if (Hull <= 0)
        {
            Finish(false, "Корабль затонул.");
        }
        else if (Gold >= Goal)
        {
            Finish(true, $"Вы накопили {Gold} золота за {Day} суток.");
        }
        else if (Day > MaxDay)
        {
            Finish(false, $"Сезон закончился: на счёте {Gold} из {Goal}.");
        }
    }

    private void Finish(bool won, string text)
    {
        IsOver = true;
        Won = won;
        EndText = text;
    }

    // ---------- вспомогательное ----------
    private bool CanAct() => IsStarted && !IsOver && Pending == null;

    private void NewNoise()
    {
        for (int i = 0; i < _noise.Length; i++)
        {
            _noise[i] = 0.88 + 0.24 * _rng.NextDouble();
        }
    }

    private void Note(string text, NoteKind kind = NoteKind.Info)
    {
        _journal.Add(new JournalEntry(Day, text, kind));
        if (_journal.Count > 50)
        {
            _journal.RemoveAt(0);
        }
    }

    private ActionResult Done(string text, NoteKind kind = NoteKind.Info)
    {
        Note(text, kind);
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
            _cargo[Array.IndexOf(_cargo, _cargo.Max())]--;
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
