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

static string Order(Gold left, Gold right) =>
    left.CompareTo(right) switch { < 0 => "меньше", > 0 => "больше", _ => "равно" };

var port = new Port("Барнаул");

var sloops = new Fleet<TradeSloop>("Шлюпы");
sloops.Add(new TradeSloop("Ласточка", 40, port));
sloops.Add(new TradeSloop("Чайка", 30, port));

var frigates = new Fleet<NavyFrigate>("Фрегаты");
frigates.Add(new NavyFrigate("Стерегущий", 80, port, 2));
frigates.Add(new NavyFrigate("Дозорный", 90, port, 4));

var galleons = new Fleet<Galleon>("Галеоны");
galleons.Add(new Galleon("Громовержец", 200, port));

sloops[0].LoadCargo(30);
frigates[0].LoadCargo(50);
galleons[0].LoadCargo(150);

// ---------------------------------------------------------------
Section("1. Перегрузка методов");
{
    // Fleet.Find: одно имя, два параметра. Какая версия — решил компилятор по типу аргумента.
    NavyFrigate? byName = frigates.Find("Дозорный");                      // версия со строкой
    int number = frigates[1].InventoryNumber;
    NavyFrigate? byNumber = frigates.Find(number);                        // версия с числом
    Console.WriteLine($"  Find(\"Дозорный\") -> {byName?.Name ?? "не найдено"}");
    Console.WriteLine($"  Find({number})      -> {byNumber?.Name ?? "не найдено"}");
    Console.WriteLine($"  Find(\"Призрак\")  -> {frigates.Find("Призрак")?.Name ?? "не найдено"}");
    Console.WriteLine($"  найдено одно и то же судно: {object.ReferenceEquals(byName, byNumber)}");

    // Перегрузка и переопределение (ЛР 5): перегрузка выбирается по ТИПУ ПЕРЕМЕННОЙ,
    // переопределение (override) — по настоящему типу объекта.
    NavyFrigate asFrigate = frigates[0];
    BaseShip asShip = frigates[0];   // тот же самый объект
    Console.WriteLine($"  Salute(NavyFrigate): {Operations.Salute(asFrigate)}");
    Console.WriteLine($"  Salute(BaseShip):    {Operations.Salute(asShip)}   <- перегрузка: версия по типу переменной");
    Console.WriteLine($"  Describe() через BaseShip: {asShip.Describe()}   <- override: версия по настоящему типу");
}

// ---------------------------------------------------------------
Section("2. Перегрузка операторов: структура Gold");
{
    var pricePerTon = new Gold(25);
    var harbourFee = new Gold(50);
    int tons = galleons[0].CurrentCargo;

    Gold total = pricePerTon * tons + harbourFee;   // * и + : новые значения
    Console.WriteLine($"  {tons} т по {pricePerTon} + сбор {harbourFee} = {total}");
    total += new Gold(100);                          // += компилятор превращает в total = total + ...
    Console.WriteLine($"  после += 100 зол.:   {total}");
    total *= 2;                                      // *= : total = total * 2
    Console.WriteLine($"  после *= 2:          {total}");
    Console.WriteLine($"  3 * pricePerTon =    {3 * pricePerTon},  pricePerTon * 3 = {pricePerTon * 3}");
    Console.WriteLine($"  total - harbourFee = {total - harbourFee}");

    var fine = new Gold(40);
    var deposit = new Gold(200);
    Console.WriteLine($"  fine == Gold(40): {fine == new Gold(40)},  fine != deposit: {fine != deposit}");
    Console.WriteLine($"  fine < deposit:   {fine < deposit},  fine >= deposit: {fine >= deposit}");

    // == (через Equals) и CompareTo согласованы: «равно» по CompareTo означает true по ==.
    var pairs = new List<(Gold Left, Gold Right)>
    {
        (new Gold(10), new Gold(10)), (new Gold(10), new Gold(20)), (new Gold(30), new Gold(20)),
    };
    foreach (var (left, right) in pairs)
    {
        Console.WriteLine($"  {left} и {right}: {Order(left, right)}, == даёт {left == right}");
    }

    // Equals и GetHashCode согласованы: равные значения находятся в хэш-множестве.
    var set = new HashSet<Gold> { new Gold(10) };
    Console.WriteLine($"  HashSet содержит Gold(10): {set.Contains(new Gold(10))}, хэши равны: "
                      + $"{new Gold(10).GetHashCode() == new Gold(10).GetHashCode()}");
    // Gold bad = 10;   // не скомпилируется: неявного преобразования из числа нет
}

// ---------------------------------------------------------------
Section("3. Вывод вместо friend: ToString и internal");
{
    // Gold: ToString — метод самой структуры, закрытому состоянию друг не нужен.
    var reward = new Gold(1250);
    Console.WriteLine($"  награда: {reward}");

    // Иерархия: ToString виртуальный, через BaseShip печатается настоящий тип.
    BaseShip first = sloops[0];
    BaseShip second = frigates[0];
    BaseShip third = galleons[0];
    Console.WriteLine($"  {first}");
    Console.WriteLine($"  {second}");
    Console.WriteLine($"  {third}");

    // Аналог friend — internal: Fleet<T>.Ships закрыт для других сборок, но виден этой.
    Console.WriteLine($"  Fleet.Ships (internal) виден здесь: {frigates.Ships.Count} суд.");
}

// ---------------------------------------------------------------
Section("4. Обобщённая функция с ограничением");
{
    Console.WriteLine($"  FillPercent(int):    {Statistics.FillPercent(frigates[0].CurrentCargo, frigates[0].CargoCapacity)} %  (Стерегущий)");
    Console.WriteLine($"  FillPercent(double): {Statistics.FillPercent(12.5, 50.0)} %");
    Console.WriteLine($"  FillPercent<double>(3, 12): {Statistics.FillPercent<double>(3, 12)} %");

    var days = new List<int> { 4, 6, 3 };
    var profits = new List<Gold> { new Gold(120), new Gold(80), new Gold(45) };
    Console.WriteLine($"  Sum(дни):  {Statistics.Sum(days)}");
    Console.WriteLine($"  Sum(золото): {Statistics.Sum(profits)}");

    try
    {
        Console.WriteLine(Statistics.FillPercent(10, 0));
    }
    catch (ArgumentException error)
    {
        Console.WriteLine($"  вместимость 0: {error.Message}");
    }

    // Недопустимые типы: каждая из строк ниже не компилируется (ошибка CS0315 или CS0311).
    // Statistics.FillPercent(new Gold(3), new Gold(12));        // Gold — не INumber<Gold>
    // Statistics.FillPercent("3", "12");                        // string — не INumber<string>
    // Statistics.Sum(new List<string> { "a" });                 // string не имеет AdditiveIdentity
}

// ---------------------------------------------------------------
Section("5. Обобщённый класс Fleet<T>");
{
    // Один класс, четыре разных типа.
    Console.WriteLine($"  Fleet<TradeSloop>:   {sloops.Count} суд., трюм {sloops.TotalCargo}/{sloops.TotalCapacity} т");
    Console.WriteLine($"  Fleet<NavyFrigate>:  {frigates.Count} суд., трюм {frigates.TotalCargo}/{frigates.TotalCapacity} т");
    Console.WriteLine($"  Fleet<Galleon>:      {galleons.Count} суд., трюм {galleons.TotalCargo}/{galleons.TotalCapacity} т");

    // Снаружи тип элемента известен точно: sloops[0] — это TradeSloop, и GetKind() даёт версию шлюпа.
    // Внутри обобщённого класса компилятор знает только BaseShip, поэтому там — «судно».
    // В C++ внутри шаблона было бы «шлюп»: шаблон компилируется заново для каждого T.
    Console.WriteLine($"  снаружи:  sloops[0].GetKind() = {sloops[0].GetKind()},  frigates[0].GetKind() = {frigates[0].GetKind()}");
    Console.WriteLine($"  внутри Fleet<TradeSloop>: {sloops.KindsInside()}");

    // Метод расширения с ограничением T : BaseShip, IArmed — только для вооружённых.
    Console.WriteLine($"  огневая мощь фрегатов: {frigates.TotalFirepower()}");
    Console.WriteLine($"  огневая мощь галеонов: {galleons.TotalFirepower()}");

    // Обобщённый метод TakeAll<U>: свой параметр U, помимо T.
    var all = new Fleet<BaseShip>("Весь флот");
    all.TakeAll(sloops);      // U = TradeSloop
    all.TakeAll(frigates);    // U = NavyFrigate
    all.TakeAll(galleons);    // U = Galleon
    Console.WriteLine($"  после TakeAll: в общем флоте {all.Count} суд., в «Шлюпах» {sloops.Count}, во «Фрегатах» {frigates.Count}");
    for (int i = 0; i < all.Count; i++)
    {
        Console.WriteLine($"    {all[i]}");
    }
    Console.WriteLine($"  Find(\"Громовержец\") в общем флоте: {all.Find("Громовержец")?.Name ?? "нет"}");

    // Ограничения на тип — при компиляции. Каждая строка ниже не компилируется:
    // var ports = new Fleet<Port>("Порты");            // Port не наследник BaseShip
    // var numbers = new Fleet<int>("Числа");           // int не наследник BaseShip
    // sloops.TakeAll(frigates);                        // фрегат — не шлюп: U : T не выполнено
    // int power = sloops.TotalFirepower();             // шлюп безоружен: T : IArmed не выполнено
    // int allPower = all.TotalFirepower();             // BaseShip про оружие не знает
}

Section("Конец программы");
