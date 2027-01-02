using SeaTradeSimulator;

Ui.Init();
if (args.Contains("--fast"))
{
    Ui.Fast = true;
}
// Без аргументов запускается игра; ключ --demo показывает по пунктам все задания ЛР.
if (!args.Contains("--demo"))
{
    new Game().Run();
    return;
}

static void Section(string title) => Console.WriteLine($"\n=== {title} ===");

static string YesNo(bool value) => value ? "да" : "нет";

// Обобщённых лямбд в C# нет, их заменяет обобщённый метод: одна печать для любых коллекций.
static void PrintAll<T>(string label, IEnumerable<T> items) =>
    Console.WriteLine($"  {label}: {string.Join("; ", items)}");

// switch по типу record — аналог std::visit.
static string Describe(Payment payment) => payment switch
{
    CashPayment cash => $"золотом, {cash.Amount}",
    CargoPayment cargo => $"товаром: {cargo.GoodName}, {cargo.Tons} т",
    LetterOfMarque letter => $"каперским патентом (выдал: {letter.Issuer})",
    _ => throw new ArgumentOutOfRangeException(nameof(payment)),
};

var port = new Port("Барнаул");

// Тот же набор судов, что в части 1: List<BaseShip> внутри Fleet<BaseShip>.
var fleet = new Fleet<BaseShip>("Флот компании");
fleet.Add(new TradeSloop("Ласточка", 40, port));
fleet.Add(new NavyFrigate("Стерегущий", 80, port, 2));
fleet.Add(new Galleon("Громовержец", 200, port));
fleet.Add(new TradeSloop("Чайка", 30, port));
fleet.Add(new NavyFrigate("Дозорный", 90, port, 4));

fleet[0].LoadCargo(30);
fleet[1].LoadCargo(50);
fleet[2].LoadCargo(150);
fleet[4].LoadCargo(90);

// Трюм по восьми товарам игры: массив фиксированного размера.
int[] hold = new int[GameEngine.GoodsCount];
(hold[0], hold[1], hold[3]) = (10, 25, 4);

// ---------------------------------------------------------------
Section("1. Коллекции");
{
    Console.WriteLine($"  массив      — {GameEngine.Goods.Count} товаров, в трюме {CargoMath.TotalTons(hold)} т");
    Console.WriteLine($"  List<T>     — флот из {fleet.Count} судов: объекты разных классов в одном списке");
    for (int i = 0; i < fleet.Count; i++)
    {
        BaseShip ship = fleet[i];
        Console.WriteLine($"    {ship.Name}: трюм {ship.CurrentCargo}/{ship.CargoCapacity} т, осадка {ship.Draft}");
    }

    var journal = new Journal<string>(3);
    journal.Add("вышли из Барнаула");
    journal.Add("шторм у мыса");
    journal.Add("пришли в Бийск");
    journal.Add("шторм на рейде");   // самая старая запись вытесняется из начала
    PrintAll("LinkedList<T> — журнал на 3 записи", journal.Entries);
    Console.WriteLine($"  вычеркнули записи про шторм: {journal.Forget("шторм")}");
    PrintAll("осталось", journal.Entries);

    var prices = new SortedDictionary<string, Gold>
    {
        ["Томск"] = new Gold(15), ["Барнаул"] = new Gold(10), ["Бийск"] = new Gold(20),
    };
    PrintAll("SortedDictionary — обход по алфавиту", prices.Select(pair => $"{pair.Key} {pair.Value}"));

    int[] convoy = { 30, 50, 150 };
    Console.WriteLine($"  ReadOnlySpan<int> — один метод: весь конвой {CargoMath.TotalTons(convoy)} т, "
                      + $"первые два судна {CargoMath.TotalTons(convoy.AsSpan(0, 2))} т");
}

// ---------------------------------------------------------------
Section("2. Сортировка и поиск");
{
    fleet.Sort((left, right) => left.CargoCapacity.CompareTo(right.CargoCapacity));
    PrintAll("Sort по вместимости", fleet.Names());

    fleet.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
    PrintAll("Sort по названию", fleet.Names());

    Console.WriteLine($"  FirstOrDefault, осадка больше 4: {fleet.FindIf(ship => ship.Draft > 4)?.Name ?? "нет"}");

    var route = new List<string> { "Барнаул", "Бийск", "Томск" };
    int stop = route.IndexOf("Бийск");
    if (stop >= 0)
    {
        Console.WriteLine($"  IndexOf: Бийск — остановка маршрута №{stop + 1}");
    }
}

// ---------------------------------------------------------------
Section("3. Минимум и максимум");
{
    Console.WriteLine($"  MaxBy, самый большой трюм: {fleet.MaxBy(ship => ship.CargoCapacity)?.Name}");
    Console.WriteLine($"  MinBy, меньше всего груза: {fleet.MinBy(ship => ship.CurrentCargo)?.Name}");
}

// ---------------------------------------------------------------
Section("4. Копирование, преобразование, ленивые запросы");
{
    PrintAll("Where + ToList, свободно от 30 т", fleet.Matching(ship => ship.FreeCapacity >= 30).Select(ship => ship.Name));

    var roster = new LinkedList<string>(fleet.Names());   // Select и копия в другую коллекцию
    PrintAll("Select + копия, список названий", roster);

    // Where и Select ленивые (аналог std::views): считают только при обходе.
    var onSale = GameEngine.Goods.Where(good => !good.Contraband).Select(good => good.Name);
    PrintAll("Where + Select, легальные товары", onSale);
}

// ---------------------------------------------------------------
Section("5. Захват переменных");
{
    int minFree = 10;
    int snapshot = minFree;   // захвата по значению в C# нет: делаем копию сами
    Func<BaseShip, bool> byCopy = ship => ship.FreeCapacity >= snapshot;
    Func<BaseShip, bool> byVariable = ship => ship.FreeCapacity >= minFree;
    Console.WriteLine($"  minFree = {minFree}: через копию {fleet.Matching(byCopy).Count}, "
                      + $"напрямую {fleet.Matching(byVariable).Count}");
    minFree = 40;
    Console.WriteLine($"  minFree = {minFree}: через копию {fleet.Matching(byCopy).Count} (помнит 10), "
                      + $"напрямую {fleet.Matching(byVariable).Count} (видит 40)");
}

// ---------------------------------------------------------------
Section("6. Func в свойстве: правило портового сбора");
var registry = new PortRegistry(ship => new Gold(20) * ship.Draft);
{
    BaseShip? galleon = fleet.Find("Громовержец");
    if (galleon != null)
    {
        Console.WriteLine($"  сбор по осадке, Барнаул: {registry.Charge("Барнаул", galleon)}");
        Console.WriteLine($"  сбор по осадке, Томск:   {registry.Charge("Томск", galleon)}");

        // Меняем поведение: тот же реестр, другая лямбда.
        var perTon = new Gold(2);
        registry.FeeRule = ship => perTon * ship.CurrentCargo;
        Console.WriteLine($"  сбор по грузу, Бийск:    {registry.Charge("Бийск", galleon)}");
    }
    Console.WriteLine($"  всего долгов: {registry.TotalDebt()}");

    registry.DebtLimit = new Gold(100);
    Console.Write($"  лямбда видит свойство объекта: долгов больше 100 зол. — {registry.CountBigDebts()}");
    registry.DebtLimit = new Gold(200);
    Console.WriteLine($", больше 200 зол. — {registry.CountBigDebts()}");
}

// ---------------------------------------------------------------
Section("7. record и switch вместо std::variant: оплата сбора");
{
    var payments = new SortedDictionary<string, Payment>(StringComparer.Ordinal)
    {
        ["Барнаул"] = new CashPayment(new Gold(90)),
        ["Бийск"] = new CargoPayment("Ром", 5, new Gold(12)),
        ["Томск"] = new LetterOfMarque("губернатор"),
    };
    foreach (var (portName, payment) in payments)
    {
        Gold before = registry.DebtOf(portName);
        Gold paid = registry.Pay(portName, payment);
        Console.WriteLine($"  {portName}: долг {before}, платим {Describe(payment)} — погашено {paid}, "
                          + $"остаток {registry.DebtOf(portName)}");
    }
    Gold cashOffered = Statistics.Sum(payments.Values.OfType<CashPayment>().Select(cash => cash.Amount));
    Console.WriteLine($"  из них наличными предложено: {cashOffered}");
}

// ---------------------------------------------------------------
Section("8. Удаление и проверка условий");
{
    Console.WriteLine($"  Any, есть пустое судно: {YesNo(fleet.Any(ship => ship.CurrentCargo == 0))}");
    Console.WriteLine($"  Any, контрабанда в трюме: "
                      + YesNo(GameEngine.Goods.Select((good, index) => good.Contraband && hold[index] > 0).Any(found => found)));
    Console.WriteLine($"  RemoveAll, списано пустых судов: {fleet.RemoveIf(ship => ship.CurrentCargo == 0)}");
    PrintAll("остались", fleet.Names());
    Console.WriteLine($"  закрыто оплаченных записей в реестре: {registry.ForgetPaid()}, открыто: {registry.Debts.Count}");
}

// ---------------------------------------------------------------
Section("9. Обобщённый метод вместо обобщённой лямбды");
{
    PrintAll("List<string>", fleet.Names());
    PrintAll("int[]", hold);
    PrintAll("LinkedList<Gold>", new LinkedList<Gold>(new[] { new Gold(40), new Gold(75) }));
}
