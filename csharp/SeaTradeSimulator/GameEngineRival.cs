namespace SeaTradeSimulator;

/// <summary>Расчёт рейса перед отплытием: расходы, доходы и риски.</summary>
public sealed record VoyagePlan(
    int To, int Days, int Wages, int Duty, int Lighters, int CargoValue, int ContractPay,
    int SearchPercent, int StashFindPercent, int PiratePercent, int StormPercent, string Guard);

/// <summary>Соперник, стража портов, расчёт рейса и финалы вольного контрабандиста.</summary>
public partial class GameEngine
{
    public const string RivalName = "Гаспар Вольт";
    public const int RivalSlack = 1;              // на сколько суток он медленнее прямого пути
    public const double RivalShare = 0.7;         // сколько платят, если он успел раньше
    public const double RivalGlut = 0.3;
    public const int HonestPledgeRep = 10;

    private bool _rivalMet;
    private int _nextRivalDay;

    private void ResetRival()
    {
        _rivalMet = false;
        _nextRivalDay = 6;
    }

    private static bool RivalRuns(Contract c) => c.Kind is ContractKind.Delivery or ContractKind.Supply;

    public bool RivalWasFirst(Contract c) => c.RivalDay > 0 && Day > c.RivalDay;

    /// <summary>Сколько заплатят за заказ, если сдать его в указанный день.</summary>
    public static int PayFor(Contract c, int day) =>
        c.RivalDay > 0 && day > c.RivalDay ? (int)Math.Round(c.Reward * RivalShare) : c.Reward;

    private void MeetRival(Contract c)
    {
        if (_rivalMet)
        {
            return;
        }
        _rivalMet = true;
        _story.Enqueue(new StoryItem("Соперник",
            $"Клерк понижает голос: «{RivalName} взял такой же груз. Привезёте до конца {c.RivalDay}-х суток, заплатят сполна. " +
            $"Опоздаете, рынок будет уже его, и получите только {(int)(RivalShare * 100)}%».\n\n" +
            "Он идёт напрямик. Крюк через другие порты отнимает ваше время."));
    }

    // Соперник время от времени сбрасывает крупную партию и сбивает цену в чужом порту.
    private void RivalMoves()
    {
        if (Day < _nextRivalDay || Day > MaxDay)
        {
            return;
        }
        _nextRivalDay = Day + _rng.Next(5, 9);
        int port = (PortIndex + 1 + _rng.Next(_ports.Count - 1)) % _ports.Count;
        int[] allowed = Enumerable.Range(0, GoodsCount).Where(g => !IsBanned(port, g)).ToArray();
        int good = allowed[_rng.Next(allowed.Length)];
        _bid[port, good] = Math.Max(Glut(port, good), RivalGlut);
        _bidDay[port, good] = Day;
        Note($"{RivalName} сбросил крупную партию «{Goods[good].Name}» в {Into(port)}: цена там упала", NoteKind.Warn);
    }

    // ---------- стража портов ----------
    /// <summary>Чем строже стража, тем дороже в этом порту запрещённый товар.</summary>
    private static double GuardPremium(int port, int good) => IsBanned(port, good) ? 1.0 + BaseSearch[port] / 300.0 : 1.0;

    public string GuardName(int port) => BaseSearch[port] switch
    {
        0 => "досмотров почти нет",
        < 20 => "стража сонная",
        < 35 => "стража бдительная",
        _ => "стража строгая, зато за запрещённое платят больше",
    };

    // ---------- расчёт рейса ----------
    private double PirateChance(int destination, int days) =>
        PirateBase + LoadedPirateBonus * Ship.CurrentCargo / Ship.CargoCapacity + 0.03 * (days - 2) + Suspicion / 600.0
        + (Chapter >= 2 ? 0.04 : 0) + (HasDangerousContractTo(destination) ? 0.12 : 0);

    public VoyagePlan PlanVoyage(int to)
    {
        int days = TravelDays(PortIndex, to);
        CustomsRisk risk = RiskAt(to);

        int[] reserved = new int[GoodsCount];
        int pay = 0;
        foreach (Contract c in _active)
        {
            if (c.To == to && Day + days <= c.Deadline && _cargo[c.Good] + _stash[c.Good] >= reserved[c.Good] + c.Tons)
            {
                reserved[c.Good] += c.Tons;
                pay += PayFor(c, Day + days);
            }
        }

        double value = 0;
        for (int g = 0; g < GoodsCount; g++)
        {
            int tons = Math.Max(0, _cargo[g] + _stash[g] - reserved[g]);
            value += tons * ExpectedPrice(to, g) * 0.95 * (1.0 - Glut(to, g));
        }

        double storm = StormBase + (days >= 3 ? 0.06 : 0);
        return new VoyagePlan(to, days, Math.Min(Gold, DailyWage * days), DutyDue(to), NeedsLighters(to) ? LighterFee : 0,
            (int)Math.Round(value), pay, risk.SearchPercent, risk.StashFindPercent,
            (int)Math.Round(100 * Math.Clamp(PirateChance(to, days), 0, 1)), (int)Math.Round(100 * storm), GuardName(to));
    }

    /// <summary>Расчёт рейса строками: одинаково для обеих версий игры.</summary>
    public IReadOnlyList<string> PlanLines(VoyagePlan p)
    {
        var lines = new List<string>
        {
            $"Путь: {p.Days} сут. Провизия: нужно {p.Days}, есть {Provisions}" + (Provisions < p.Days ? " (не хватает!)" : ""),
            "",
            "Расходы:",
            $"  жалованье {p.Wages}, пошлина {p.Duty}" + (p.Lighters > 0 ? $", шлюпки {p.Lighters}" : ""),
            $"  всего {Statistics.Sum(new[] { new Gold(p.Wages), new Gold(p.Duty), new Gold(p.Lighters) })}",
            "Ожидаемый доход (примерно):",
            $"  груз на рынке {p.CargoValue}" + (p.ContractPay > 0 ? $", заказы {p.ContractPay}" : ""),
            "",
            "Риски:",
            $"  шторм {p.StormPercent}%, пираты {p.PiratePercent}%",
            $"  в порту {p.Guard}",
        };
        if (p.SearchPercent > 0)
        {
            lines.Add($"  обыск {p.SearchPercent}%, тайник найдут с шансом {p.StashFindPercent}%");
        }
        foreach (Contract c in Active.Where(c => c.To == p.To && c.RivalDay > 0))
        {
            lines.Add(Day + p.Days <= c.RivalDay
                ? $"Вы успеваете раньше соперника (нужно до дня {c.RivalDay})."
                : $"{RivalName} успеет раньше: заплатят {PayFor(c, Day + p.Days)} вместо {c.Reward}.");
        }
        return lines;
    }

    // ---------- финал вольного контрабандиста ----------
    private static readonly string[] FreeTitles = { "Беглый шкипер", "Вольный контрабандист", "Король тёмных трюмов" };

    private static string FreeEnding(int tier) => tier switch
    {
        0 => "Долг закрыт, но честные порты смотрят на вас косо, а своей стаи в тёмных водах так и не нашлось. Приходится всё время оглядываться.",
        1 => "Вы расплатились с Грэем деньгами, о происхождении которых лучше не спрашивать. Корабль ваш, и вы никому не присягали.",
        _ => "Долг закрыт с запасом. Ни стража, ни пираты вам не указ: ваше имя в портах произносят шёпотом, а лучшие сделки приносят сами.",
    };
}
