namespace SeaTradeSimulator;

/// <summary>
/// Портовый реестр: сколько компания должна каждому порту (ЛР 7).
/// SortedDictionary (аналог std::map): поиск по названию за O(log n), обход по алфавиту.
/// </summary>
public class PortRegistry
{
    private readonly SortedDictionary<string, Gold> _debts = new(StringComparer.Ordinal);
    private Func<BaseShip, Gold> _feeRule = null!;

    public PortRegistry(Func<BaseShip, Gold> feeRule) => FeeRule = feeRule;

    /// <summary>Поведение в свойстве (аналог std::function): меняется во время работы.</summary>
    public Func<BaseShip, Gold> FeeRule
    {
        get => _feeRule;
        set => _feeRule = value ?? throw new ArgumentNullException(nameof(value), "правило сбора не задано");
    }

    /// <summary>Долг выше лимита считается крупным.</summary>
    public Gold DebtLimit { get; set; } = new(100);

    public IReadOnlyDictionary<string, Gold> Debts => _debts;

    public Gold Charge(string portName, BaseShip ship)
    {
        Gold fee = FeeRule(ship);
        _debts[portName] = DebtOf(portName) + fee;
        return fee;
    }

    /// <summary>Погасить долг. Возвращает, на сколько он уменьшился (сдачу порт не даёт).</summary>
    public Gold Pay(string portName, Payment payment)
    {
        if (!_debts.TryGetValue(portName, out Gold debt))
        {
            return new Gold(0);
        }

        // switch по типу — аналог std::visit. Полноту компилятор здесь не проверяет,
        // поэтому нужна ветка _ (в C++ пропущенный вариант не скомпилировался бы).
        Gold offered = payment switch
        {
            CashPayment cash => cash.Amount,
            CargoPayment cargo => cargo.PricePerTon * cargo.Tons,
            LetterOfMarque => debt,
            _ => throw new ArgumentOutOfRangeException(nameof(payment)),
        };

        Gold paid = offered < debt ? offered : debt;
        _debts[portName] = debt - paid;
        return paid;
    }

    public Gold DebtOf(string portName) => _debts.GetValueOrDefault(portName);

    public Gold TotalDebt() => Statistics.Sum(_debts.Values);

    // Лямбда внутри метода видит свойство этого объекта: аналог захвата [this].
    public int CountBigDebts() => _debts.Count(entry => entry.Value > DebtLimit);

    /// <summary>Убрать порты без долга. Возвращает, сколько записей удалено.</summary>
    public int ForgetPaid()
    {
        List<string> paid = _debts.Where(entry => entry.Value == new Gold(0)).Select(entry => entry.Key).ToList();
        paid.ForEach(name => _debts.Remove(name));
        return paid.Count;
    }
}
