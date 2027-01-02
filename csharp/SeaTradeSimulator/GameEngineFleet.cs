using static System.String;
using ShipYard = SeaTradeSimulator.Fleet<SeaTradeSimulator.BaseShip>;   // псевдоним типа (ЛР 4)

namespace SeaTradeSimulator;

/// <summary>Верфь, портовый реестр, судовой журнал и расчёты с портами и пиратами.</summary>
public partial class GameEngine
{
    private const int LegalGoods = 3;   // ром, зерно, пушнина идут первыми в списке товаров

    private readonly Journal<string> _logbook = new(30);
    private PortRegistry _registry = null!;

    /// <summary>Записи о рейсах (ЛР 3: их делает VoyageLog внутри using).</summary>
    public IReadOnlyCollection<string> Logbook => _logbook.Entries;

    private void ResetLedger()
    {
        _logbook.Clear();
        // ЛР 7: правило сбора лежит в Func; лямбда захватывает this и видит текущий порт и трюм.
        _registry = new PortRegistry(_ => new Gold(DutyDue(PortIndex)));
    }

    /// <summary>Строит судно по образцу с верфи: Fleet&lt;T&gt;, обобщённый TakeAll, перегрузка Find.</summary>
    private BaseShip BuildShip(ShipKind kind, string shipName)
    {
        Port home = _ports[0].Port;
        var warships = new Fleet<NavyFrigate>("Военные модели");
        warships.Add(new NavyFrigate("Фрегат", 20, home, 6));

        ShipYard yard = new("Верфь");
        yard.Add(new TradeSloop("Шлюп", 30, home));
        yard.Add(new Galleon("Галеон", 40, home, 10));
        yard.TakeAll(warships);                          // Fleet<NavyFrigate> → Fleet<BaseShip>
        yard.Sort((left, right) => left.CompareTo(right));   // IComparable (ЛР 5)

        BaseShip model = yard.Find(kind switch
        {
            ShipKind.Sloop => "Шлюп",
            ShipKind.Frigate => "Фрегат",
            _ => "Галеон",
        })!;
        return yard.Find(model.InventoryNumber)!.Clone(shipName);   // перегрузка Find(int)
    }

    // Метод GetKind не виртуальный: нужную версию даёт только переменная точного типа.
    private static string KindOf(BaseShip ship) => ship switch
    {
        TradeSloop sloop => sloop.GetKind(),
        NavyFrigate frigate => frigate.GetKind(),
        Galleon galleon => galleon.GetKind(),
        _ => ship.GetKind(),
    };

    // switch по типам record — аналог std::visit (ЛР 7).
    private static string Describe(Payment payment) => payment switch
    {
        CashPayment cash => $"откупились от пиратов за {cash.Amount.Coins}",
        CargoPayment cargo => $"откупились грузом ({cargo.GoodName}): пираты довольны",
        LetterOfMarque => "пираты узнали флаг «Вдовы» и пропустили вас без платы",
        _ => throw new ArgumentOutOfRangeException(nameof(payment)),
    };

    // Обобщённый метод вместо обобщённой лямбды (ЛР 7).
    private static string JoinAll<T>(IEnumerable<T> items) => Join(", ", items);

    // Караван под охраной: обобщённый метод расширения с ограничением where T : BaseShip, IArmed (ЛР 6).
    private string EscortReport()
    {
        var guards = new Fleet<NavyFrigate>("Охрана каравана");
        guards.Add(new NavyFrigate("Страж", 20, _ports[PortIndex].Port));
        guards.Add(new NavyFrigate("Дозор", 20, _ports[PortIndex].Port));
        string own = Ship is NavyFrigate ? $" {Ship.UseSpecialAction()}." : "";
        return $"охрана каравана: суммарная мощь {guards.TotalFirepower()}.{own}";
    }
}
