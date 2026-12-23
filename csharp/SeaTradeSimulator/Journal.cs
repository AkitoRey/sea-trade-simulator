namespace SeaTradeSimulator;

/// <summary>
/// Журнал, который хранит только последние записи (ЛР 7). LinkedList (аналог std::list):
/// новая запись добавляется в конец, самая старая убирается из начала без сдвига остальных.
/// </summary>
public class Journal
{
    private readonly LinkedList<string> _entries = new();
    private readonly int _capacity;

    public Journal(int capacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "вместимость должна быть положительной");
        }
        _capacity = capacity;
    }

    public IReadOnlyCollection<string> Entries => _entries;

    public void Add(string entry)
    {
        _entries.AddLast(entry);
        if (_entries.Count > _capacity)
        {
            _entries.RemoveFirst();
        }
    }

    /// <summary>Вычеркнуть записи, где встречается слово. Возвращает, сколько вычеркнуто.</summary>
    public int Forget(string word)
    {
        // Сначала копия подходящих записей: менять список во время его обхода нельзя.
        List<string> doomed = _entries.Where(entry => entry.Contains(word)).ToList();
        doomed.ForEach(entry => _entries.Remove(entry));
        return doomed.Count;
    }
}
