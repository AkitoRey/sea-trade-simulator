using System.Numerics;

namespace SeaTradeSimulator;

/// <summary>
/// Обобщённые функции-вычисления. В C# функций вне классов нет, ближайший аналог
/// свободной функции C++ — статический метод статического класса.
/// </summary>
public static class Statistics
{
    /// <summary>
    /// Какая доля вместимости занята, в процентах. Тип ограничен INumber&lt;T&gt; (аналог концепта Numeric):
    /// подходят int, long, double, decimal и другие числа; Gold и string — нет.
    /// ArgumentException при вместимости &lt;= 0 (ошибка программиста).
    /// </summary>
    public static double FillPercent<T>(T loaded, T capacity) where T : INumber<T>
    {
        if (capacity <= T.Zero)
        {
            throw new ArgumentException("вместимость должна быть положительной");
        }
        return 100.0 * double.CreateChecked(loaded) / double.CreateChecked(capacity);
    }

    /// <summary>
    /// Сумма значений любого складываемого типа: тонн, дней, золота (аналог концепта Summable).
    /// Нуль берётся у самого типа: T.AdditiveIdentity.
    /// </summary>
    public static T Sum<T>(IEnumerable<T> values)
        where T : IAdditionOperators<T, T, T>, IAdditiveIdentity<T, T>
    {
        T total = T.AdditiveIdentity;
        foreach (T value in values)
        {
            total = total + value;
        }
        return total;
    }
}
