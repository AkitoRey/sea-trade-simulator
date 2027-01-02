namespace SeaTradeSimulator;

/// <summary>Экономика: портовые пошлины, насыщение рынка, прикрытие груза и условия у клерка.</summary>
public partial class GameEngine
{
    /// <summary>Пошлина за тонну законного товара по портам: в богатых портах берут больше.</summary>
    private static readonly int[] DutyRate = { 1, 3, 2, 2, 1, 1 };

    /// <summary>За сколько дней рынок полностью забывает о проданной партии.</summary>
    public const int GlutDays = 6;
    public const double MaxGlut = 0.45;
    public static double GlutPerTon = 0.02;
    public static double LoadedPirateBonus = 0.10;
    public const int CaughtPenalty = 8;
    public const int OfferRefreshDays = 6;
    public const int BigOrderRep = 10;
    public const int TwoOrdersRep = 25;
    public const int WaryFame = 30;

    private readonly double[,] _bid = new double[6, GoodsCount];      // насыщение сразу после продажи
    private readonly int[,] _bidDay = new int[6, GoodsCount];        // день этой продажи

    /// <summary>Насколько сбита цена продажи (0…0.45). Держится пару дней и проходит за GlutDays суток.</summary>
    public double Glut(int port, int good)
    {
        double age = Math.Min(1.0, (Day - _bidDay[port, good]) / (double)GlutDays);
        return _bid[port, good] * (1.0 - age * age);
    }

    private void Saturate(int port, int good, int tons)
    {
        double perTon = GlutPerTon * (Kind == ShipKind.Galleon ? GalleonImpact : 1.0);
        _bid[port, good] = Math.Min(MaxGlut, Glut(port, good) + perTon * tons);
        _bidDay[port, good] = Day;
    }

    // ЛР 7: ReadOnlySpan — окно на первые три (законных) товара без копирования.
    private int LegalTons => CargoMath.TotalTons(_cargo.AsSpan(0, LegalGoods));

    /// <summary>Доля трюма, занятая честным товаром: чем она больше, тем меньше ищут.</summary>
    public double CoverShare => Ship == null ? 0 : Statistics.FillPercent(LegalTons, Ship.CargoCapacity) / 100.0;   // ЛР 6: обобщённый метод

    /// <summary>Пошлина за тонну с учётом репутации торговца (скидка до 50%).</summary>
    public double DutyPerTon(int port) => DutyRate[port] * (1.0 - Math.Max(0, MerchantRep) / 200.0);

    /// <summary>Сколько пошлины возьмут в порту за то, что сейчас в трюме.</summary>
    public int DutyDue(int port) => (int)Math.Round(LegalTons * DutyPerTon(port), MidpointRounding.AwayFromZero);

    private void PayDuty()
    {
        string port = _ports[PortIndex].Port.Name;
        Gold fee = _registry.Charge(port, Ship);          // начисляем по правилу из Func
        Gold cash = fee < Purse ? fee : Purse;
        int due = (int)_registry.Pay(port, new CashPayment(cash)).Coins;
        _registry.Pay(port, new LetterOfMarque("портовый клерк"));   // чего нет в кошельке, клерк списывает
        _registry.ForgetPaid();
        if (due > 0)
        {
            Purse -= new Gold(due);
            Note($"портовая пошлина в {_ports[PortIndex].Port.Name}: −{due}", NoteKind.Warn);
        }
    }

    // Подозрительное судно трясут, даже если везти нечего.
    private void CleanInspection()
    {
        if (Pending != null || Suspicion < 30 || BannedByPort[PortIndex].Any(g => _cargo[g] + _stash[g] > 0)
            || _rng.Next(100) >= Suspicion / 3)
        {
            return;
        }
        int fee = Math.Min(Gold, 20 + Suspicion / 2);
        Purse -= new Gold(fee);
        ChangeSuspicion(-5);
        Note($"стража обыскала подозрительное судно, ничего не нашла, но взяла сбор {fee}", NoteKind.Warn);
    }

    /// <summary>Купцы сторонятся известного контрабандиста.</summary>
    public bool MerchantsWary => SmugglerFame >= WaryFame;

    public bool BigOrdersOpen => MerchantRep >= BigOrderRep && !MerchantsWary;

    private int ClerkOfferCount => BigOrdersOpen ? 2 : 1;

    public int HonestLimit => MerchantRep >= TwoOrdersRep && !MerchantsWary ? 2 : 1;

    /// <summary>Что клерк говорит о своих условиях: показывается рядом с заказами.</summary>
    public string ClerkNote =>
        MerchantsWary ? "Клерк косится: о вас ходят тёмные слухи. Один заказ и плата поменьше."
        : BigOrdersOpen ? $"Клерк вам доверяет: два предложения и крупные заказы. Одновременно можно взять {HonestLimit}."
        : $"Один заказ за раз, новые появляются раз в {OfferRefreshDays} суток. Крупные дают с репутацией торговца от {BigOrderRep}.";
}
