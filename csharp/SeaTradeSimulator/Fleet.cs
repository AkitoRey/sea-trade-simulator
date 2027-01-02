namespace SeaTradeSimulator;

/// <summary>
/// Флот: хранит суда одного вида. Вид задаётся параметром T, но только из иерархии BaseShip:
/// Fleet&lt;Port&gt; и Fleet&lt;int&gt; не скомпилируются (ограничение where T : BaseShip).
/// Эквивалент Fleet&lt;T&gt; из части 1 (C++).
/// </summary>
public class Fleet<T> where T : BaseShip
{
    private readonly List<T> _ships = new();

    public string Name { get; }

    public Fleet(string name) => Name = name;

    // ---- Обычные методы: параметр T один на весь класс ----

    public int Count => _ships.Count;

    public void Add(T ship)
    {
        ArgumentNullException.ThrowIfNull(ship);
        if (_ships.Contains(ship))   // сравнение по Equals (ЛР 4)
        {
            throw new SeaTradeException($"судно «{ship.Name}» уже есть во флоте");
        }
        _ships.Add(ship);
    }

    // Тип известен точно: Fleet<NavyFrigate>[0] — это NavyFrigate, приведение не нужно.
    public T this[int index] => _ships[index];

    // Перегрузка: одно имя, два параметра. Версию выбирает компилятор по типу аргумента.
    // Возвращают null, если судна нет.
    public T? Find(string shipName) => FindIf(ship => ship.Name == shipName);

    public T? Find(int inventoryNumber) => FindIf(ship => ship.InventoryNumber == inventoryNumber);

    // ---- ЛР 7: методы списка и LINQ. Условие или правило передаётся лямбдой ----

    /// <summary>Первое подходящее судно или null (аналог std::find_if).</summary>
    public T? FindIf(Func<T, bool> matches) => _ships.FirstOrDefault(matches);

    public bool Any(Func<T, bool> matches) => _ships.Any(matches);

    /// <summary>Подборка подходящих судов (аналог std::copy_if).</summary>
    public List<T> Matching(Func<T, bool> matches) => _ships.Where(matches).ToList();

    public void Sort(Comparison<T> compare) => _ships.Sort(compare);

    /// <summary>Судно с наименьшим значением key; null для пустого флота.</summary>
    public T? MinBy<TKey>(Func<T, TKey> key) => _ships.MinBy(key);

    public T? MaxBy<TKey>(Func<T, TKey> key) => _ships.MaxBy(key);

    /// <summary>Списать суда (аналог remove_if + erase). Возвращает, сколько списано.</summary>
    public int RemoveIf(Predicate<T> matches) => _ships.RemoveAll(matches);

    public List<string> Names() => _ships.Select(ship => ship.Name).ToList();

    public int TotalCapacity => _ships.Sum(ship => ship.CargoCapacity);

    public int TotalCargo => _ships.Sum(ship => ship.CurrentCargo);

    /// <summary>
    /// Что напишет GetKind(), если вызвать его ВНУТРИ обобщённого класса. Класс компилируется один раз,
    /// а T известен только как «наследник BaseShip», поэтому вызывается BaseShip.GetKind() — «судно»,
    /// даже для Fleet&lt;TradeSloop&gt;. В шаблоне C++ для каждого T была бы своя версия кода.
    /// </summary>
    public string KindsInside() => string.Join(", ", _ships.Select(ship => ship.GetKind()));

    // ---- Аналог friend: доступ в пределах сборки ----

    // internal: список видят все классы этой сборки (например, FleetExtensions ниже), но не чужой код.
    // В C++ друг назначается поимённо, здесь доступ получает вся сборка целиком.
    internal IReadOnlyList<T> Ships => _ships;

    /// <summary>Отдать все суда наружу, флот остаётся пустым.</summary>
    public T[] ReleaseAll()
    {
        T[] all = _ships.ToArray();
        _ships.Clear();
        return all;
    }

    // ---- Обобщённый метод: свой параметр U, помимо T ----

    /// <summary>
    /// Принять суда из другого флота. U должен быть T или его наследником (where U : T):
    /// Fleet&lt;BaseShip&gt; принимает фрегаты, а Fleet&lt;TradeSloop&gt; фрегаты не принимает.
    /// Fleet&lt;NavyFrigate&gt; не является Fleet&lt;BaseShip&gt; (у классов нет ковариантности), поэтому нужен метод.
    /// </summary>
    public void TakeAll<U>(Fleet<U> other) where U : T
    {
        _ships.AddRange(other.ReleaseAll().Cast<T>());   // U -> T
    }
}

/// <summary>
/// Методы, доступные только флоту вооружённых судов. В C++ это был метод класса с условием
/// requires std::derived_from&lt;T, IArmed&gt;. У обобщённого класса C# так ограничить отдельный метод нельзя,
/// зато можно сделать метод расширения с собственным ограничением на T.
/// </summary>
public static class FleetExtensions
{
    public static int TotalFirepower<T>(this Fleet<T> fleet) where T : BaseShip, IArmed
    {
        return fleet.Ships.Sum(ship => ship.Firepower);   // Ships — internal: видно в этой сборке
    }
}
