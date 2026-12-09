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
        _ships.Add(ship);
    }

    // Тип известен точно: Fleet<NavyFrigate>[0] — это NavyFrigate, приведение не нужно.
    public T this[int index] => _ships[index];

    // Перегрузка: одно имя, два параметра. Версию выбирает компилятор по типу аргумента.
    // Возвращают null, если судна нет.
    public T? Find(string shipName)
    {
        foreach (T ship in _ships)
        {
            if (ship.Name == shipName)
            {
                return ship;
            }
        }
        return null;
    }

    public T? Find(int inventoryNumber)
    {
        foreach (T ship in _ships)
        {
            if (ship.InventoryNumber == inventoryNumber)
            {
                return ship;
            }
        }
        return null;
    }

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
        foreach (U ship in other.ReleaseAll())
        {
            _ships.Add(ship);   // U -> T: неявное приведение к базовому типу
        }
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
