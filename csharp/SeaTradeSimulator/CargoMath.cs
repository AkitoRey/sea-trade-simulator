namespace SeaTradeSimulator;

/// <summary>Подсчёты по грузу (ЛР 7).</summary>
public static class CargoMath
{
    /// <summary>
    /// ReadOnlySpan — «окно» на чужие элементы (аналог std::span): метод принимает массив
    /// или любую его часть и ничего не копирует.
    /// </summary>
    public static int TotalTons(ReadOnlySpan<int> tons)
    {
        int total = 0;
        foreach (int value in tons)   // у Span нет методов LINQ, поэтому обычный обход
        {
            total += value;
        }
        return total;
    }
}
