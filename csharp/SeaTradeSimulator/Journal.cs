namespace SeaTradeSimulator;

/// <summary>
/// Журнал, который хранит только последние записи (ЛР 7). LinkedList (аналог std::list):
/// новая запись добавляется в конец, самая старая убирается из начала без сдвига остальных.
/// </summary>
public class Journal<T> where T : notnull
{
    private readonly LinkedList<T> _entries = new();
    private readonly int _capacity;

    public Journal(int capacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "вместимость должна быть положительной");
        }
        _capacity = capacity;
    }

    public IReadOnlyCollection<T> Entries => _entries;

    public void Clear() => _entries.Clear();

    public void Add(T entry)
    {
        _entries.AddLast(entry);
        if (_entries.Count > _capacity)
        {
            _entries.RemoveFirst();
        }
    }

    /// <summary>Вычеркнуть записи, где встречается слово. Возвращает, сколько вычеркнуто.</summary>
    public int Forget(string word) => Forget(entry => entry.ToString()!.Contains(word));

    /// <summary>Та же операция с произвольным условием (перегрузка).</summary>
    public int Forget(Predicate<T> matches)
    {
        // Сначала копия подходящих записей: менять список во время его обхода нельзя.
        List<T> doomed = _entries.Where(entry => matches(entry)).ToList();
        doomed.ForEach(entry => _entries.Remove(entry));
        return doomed.Count;
    }
}
