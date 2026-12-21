namespace SeaTradeSimulator;

/// <summary>
/// Чем платят портовый сбор (ЛР 7). Аналог std::variant из C++: абстрактный record и три наследника.
/// </summary>
public abstract record Payment;

public sealed record CashPayment(Gold Amount) : Payment;

/// <summary>Расчёт товаром из трюма по оценочной цене.</summary>
public sealed record CargoPayment(string GoodName, int Tons, Gold PricePerTon) : Payment;

/// <summary>Каперский патент: долг списывается целиком.</summary>
public sealed record LetterOfMarque(string Issuer) : Payment;
