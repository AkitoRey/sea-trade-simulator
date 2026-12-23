using System.Numerics;

namespace SeaTradeSimulator;

/// <summary>
/// Денежная сумма в золотых монетах (ЛР 6). Неизменяемая структура: значение, а не «личность».
/// Эквивалент класса Gold из части 1 (C++).
/// </summary>
/// <remarks>
/// Интерфейсы IAdditionOperators и IAdditiveIdentity (.NET 7+) сообщают обобщённому коду,
/// что значения складываются и что у сложения есть нуль. Это аналог концепта Summable из C++.
/// </remarks>
public readonly struct Gold :
    IEquatable<Gold>,
    IComparable<Gold>,
    IAdditionOperators<Gold, Gold, Gold>,
    IAdditiveIdentity<Gold, Gold>
{
    public long Coins { get; }

    public Gold(long coins) => Coins = coins;

    /// <summary>Нуль сложения: нужен обобщённому коду, который складывает значения (Statistics.Sum).</summary>
    public static Gold AdditiveIdentity => new(0);

    // Арифметика. Составные операторы (+=, -=, *=) в C# отдельно не перегружаются:
    // «a += b» компилятор превращает в «a = a + b», поэтому достаточно +, - и *.
    public static Gold operator +(Gold left, Gold right) => new(left.Coins + right.Coins);

    public static Gold operator -(Gold left, Gold right) => new(left.Coins - right.Coins);

    public static Gold operator *(Gold price, int count) => new(price.Coins * count);

    // Чтобы работало и «3 * price», а не только «price * 3».
    public static Gold operator *(int count, Gold price) => price * count;

    // Равенство: Equals и GetHashCode (как в ЛР 4) и операторы == и != поверх них.
    // Компилятор требует переопределять их вместе: равные значения обязаны давать одинаковый хэш.
    public bool Equals(Gold other) => Coins == other.Coins;

    public override bool Equals(object? obj) => obj is Gold other && Equals(other);

    public override int GetHashCode() => Coins.GetHashCode();

    public static bool operator ==(Gold left, Gold right) => left.Equals(right);

    public static bool operator !=(Gold left, Gold right) => !left.Equals(right);

    // Порядок: CompareTo (как в ЛР 5) и операторы <, >, <=, >= поверх него.
    // Оба способа сравнивают одно и то же поле Coins, поэтому не противоречат Equals:
    // CompareTo == 0 тогда и только тогда, когда Equals == true.
    public int CompareTo(Gold other) => Coins.CompareTo(other.Coins);

    public static bool operator <(Gold left, Gold right) => left.CompareTo(right) < 0;

    public static bool operator >(Gold left, Gold right) => left.CompareTo(right) > 0;

    public static bool operator <=(Gold left, Gold right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Gold left, Gold right) => left.CompareTo(right) >= 0;

    // Вывод — обычный метод ToString (ЛР 3): ему доступно закрытое состояние, friend не нужен.
    public override string ToString() => $"{Coins} зол.";
}
