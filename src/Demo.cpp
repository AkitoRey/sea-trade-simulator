#include <compare>
#include <iostream>
#include <memory>
#include <string>
#include <utility>
#include <vector>

#include "Fleet.h"
#include "Galleon.h"
#include "Gold.h"
#include "NavyFrigate.h"
#include "Operations.h"
#include "Statistics.h"
#include "TradeSloop.h"

namespace
{
    void Section(const char* title)
    {
        std::cout << "\n=== " << title << " ===\n";
    }

    const char* Order(const Gold& left, const Gold& right)
    {
        const std::strong_ordering order = left <=> right;
        if (std::is_lt(order))
        {
            return "меньше";
        }
        return std::is_gt(order) ? "больше" : "равно";
    }
}

// Демонстрация заданий ЛР 6: статический полиморфизм (выбор версии при компиляции).
int RunDemo()
{
    std::cout << std::boolalpha;
    const auto port = std::make_shared<Port>("Барнаул");

    Fleet<TradeSloop> sloops{ "Шлюпы" };
    sloops.Add(std::make_unique<TradeSloop>("Ласточка", 40, port));
    sloops.Add(std::make_unique<TradeSloop>("Чайка", 30, port));

    Fleet<NavyFrigate> frigates{ "Фрегаты" };
    frigates.Add(std::make_unique<NavyFrigate>("Стерегущий", 80, port, 2));
    frigates.Add(std::make_unique<NavyFrigate>("Дозорный", 90, port, 4));

    Fleet<Galleon> galleons{ "Галеоны" };
    galleons.Add(std::make_unique<Galleon>("Громовержец", 200, port));

    sloops[0].LoadCargo(30);
    frigates[0].LoadCargo(50);
    galleons[0].LoadCargo(150);

    // ---------------------------------------------------------------
    Section("1. Перегрузка функций и методов");
    {
        // Fleet::Find: одно имя, два параметра. Какая версия — решил компилятор по типу аргумента.
        const NavyFrigate* byName = frigates.Find("Дозорный");   // версия со строкой
        const int number = frigates[1].GetInventoryNumber();
        const NavyFrigate* byNumber = frigates.Find(number);     // версия с числом
        std::cout << "  Find(\"Дозорный\") -> " << (byName ? byName->GetName() : "не найдено") << "\n";
        std::cout << "  Find(" << number << ")      -> "
                  << (byNumber ? byNumber->GetName() : "не найдено") << "\n";
        std::cout << "  Find(\"Призрак\")  -> "
                  << (frigates.Find("Призрак") ? "найдено" : "не найдено") << "\n";
        std::cout << "  найдено одно и то же судно: " << (byName == byNumber) << "\n";

        // Перегрузка и переопределение (ЛР 5): перегрузка выбирается по ТИПУ ССЫЛКИ,
        // переопределение (override) — по настоящему типу объекта.
        const NavyFrigate& asFrigate = frigates[0];
        const BaseShip& asShip = frigates[0];   // тот же самый объект
        std::cout << "  Salute(NavyFrigate&): " << Salute(asFrigate) << "\n";
        std::cout << "  Salute(BaseShip&):    " << Salute(asShip)
                  << "   <- перегрузка: версия по типу ссылки\n";
        std::cout << "  Describe() через BaseShip&: " << asShip.Describe()
                  << "   <- override: версия по настоящему типу\n";
    }

    // ---------------------------------------------------------------
    Section("2. Перегрузка операторов: класс Gold");
    {
        const Gold pricePerTon{ 25 };
        const Gold harbourFee{ 50 };
        const int tons = galleons[0].GetCurrentCargo();

        Gold total = pricePerTon * tons + harbourFee;   // * и + : новые объекты
        std::cout << "  " << tons << " т по " << pricePerTon << " + сбор " << harbourFee
                  << " = " << total << "\n";
        total += Gold{ 100 };                           // += : меняет сам объект
        std::cout << "  после += 100 зол.:   " << total << "\n";
        total *= 2;                                     // *= : меняет сам объект
        std::cout << "  после *= 2:          " << total << "\n";
        std::cout << "  3 * pricePerTon =    " << 3 * pricePerTon
                  << ",  pricePerTon * 3 = " << pricePerTon * 3 << "\n";
        std::cout << "  total - harbourFee = " << total - harbourFee << "\n";

        const Gold fine{ 40 };
        const Gold deposit{ 200 };
        std::cout << "  fine == Gold{40}: " << (fine == Gold{ 40 })
                  << ",  fine != deposit: " << (fine != deposit) << "\n";
        std::cout << "  fine < deposit:   " << (fine < deposit)
                  << ",  fine >= deposit: " << (fine >= deposit) << "\n";

        // == и <=> согласованы: «равно» по <=> означает true по ==, и наоборот.
        const std::vector<std::pair<Gold, Gold>> pairs{
            { Gold{ 10 }, Gold{ 10 } }, { Gold{ 10 }, Gold{ 20 } }, { Gold{ 30 }, Gold{ 20 } } };
        for (const auto& [left, right] : pairs)
        {
            std::cout << "  " << left << " и " << right << ": " << Order(left, right)
                      << ", == даёт " << (left == right) << "\n";
        }
        // Gold bad = 10;   // не скомпилируется: конструктор explicit
    }

    // ---------------------------------------------------------------
    Section("3. Дружественный operator<<");
    {
        // Для Gold: friend, потому что нужен закрытый coins_, а слева стоит поток.
        const Gold reward{ 1250 };
        std::cout << "  награда: " << reward << "\n";

        // Для иерархии: через ссылку на абстрактный класс печатается настоящий тип.
        const BaseShip& first = sloops[0];
        const BaseShip& second = frigates[0];
        const BaseShip& third = galleons[0];
        std::cout << "  " << first << "\n";
        std::cout << "  " << second << "\n";
        std::cout << "  " << third << "\n";
    }

    // ---------------------------------------------------------------
    Section("4. Шаблонная функция с концептом");
    {
        std::cout << "  FillPercent(int):    "
                  << FillPercent(frigates[0].GetCurrentCargo(), frigates[0].GetCargoCapacity())
                  << " %  (Стерегущий)\n";
        std::cout << "  FillPercent(double): " << FillPercent(12.5, 50.0) << " %\n";
        std::cout << "  FillPercent<double>(3, 12): " << FillPercent<double>(3, 12) << " %\n";

        const std::vector<int> days{ 4, 6, 3 };
        const std::vector<Gold> profits{ Gold{ 120 }, Gold{ 80 }, Gold{ 45 } };
        std::cout << "  Sum(дни):  " << Sum(days) << "\n";
        std::cout << "  Sum(золото): " << Sum(profits) << "\n";

        try
        {
            std::cout << FillPercent(10, 0) << "\n";
        }
        catch (const std::invalid_argument& error)
        {
            std::cout << "  вместимость 0: " << error.what() << "\n";
        }

        // Недопустимые типы: каждая из строк ниже не компилируется, ошибка — «constraints not satisfied».
        // FillPercent(Gold{ 3 }, Gold{ 12 });                      // Gold — не Numeric
        // FillPercent(std::string{ "3" }, std::string{ "12" });    // string — не Numeric
        // FillPercent(true, false);                                // bool исключён из Numeric
        // Sum(std::vector<Port>{});                                // Port не складывается
    }

    // ---------------------------------------------------------------
    Section("5. Шаблонный класс Fleet<T>");
    {
        // Один шаблон, четыре разных типа.
        std::cout << "  Fleet<TradeSloop>:   " << sloops.Size() << " суд., трюм "
                  << sloops.TotalCargo() << "/" << sloops.TotalCapacity() << " т\n";
        std::cout << "  Fleet<NavyFrigate>:  " << frigates.Size() << " суд., трюм "
                  << frigates.TotalCargo() << "/" << frigates.TotalCapacity() << " т\n";
        std::cout << "  Fleet<Galleon>:      " << galleons.Size() << " суд., трюм "
                  << galleons.TotalCargo() << "/" << galleons.TotalCapacity() << " т\n";

        // Тип элемента известен точно: GetKind() не виртуальный, но находит версию наследника.
        std::cout << "  sloops[0].GetKind() = " << sloops[0].GetKind()
                  << ",  frigates[0].GetKind() = " << frigates[0].GetKind() << "\n";
        const BaseShip& asBase = frigates[0];
        std::cout << "  тот же фрегат как BaseShip: GetKind() = " << asBase.GetKind() << "\n";

        // Метод, который есть только у вооружённых: requires std::derived_from<T, IArmed>.
        std::cout << "  огневая мощь фрегатов: " << frigates.TotalFirepower() << "\n";
        std::cout << "  огневая мощь галеонов: " << galleons.TotalFirepower() << "\n";

        // Шаблонный метод TakeAll<U>: свой параметр U, помимо T.
        Fleet<BaseShip> all{ "Весь флот" };
        all.TakeAll(sloops);      // U = TradeSloop
        all.TakeAll(frigates);    // U = NavyFrigate
        all.TakeAll(galleons);    // U = Galleon
        std::cout << "  после TakeAll: в общем флоте " << all.Size() << " суд., в «Шлюпах» "
                  << sloops.Size() << ", во «Фрегатах» " << frigates.Size() << "\n";
        for (std::size_t i = 0; i < all.Size(); ++i)
        {
            std::cout << "    " << all[i] << "\n";
        }
        const BaseShip* found = all.Find("Громовержец");
        std::cout << "  Find(\"Громовержец\") в общем флоте: " << (found ? found->GetName() : "нет") << "\n";

        // Ограничения на тип — при компиляции. Каждая строка ниже не компилируется:
        // Fleet<Port> ports{ "Порты" };            // Port не наследник BaseShip
        // Fleet<int> numbers{ "Числа" };           // int не наследник BaseShip
        // sloops.TakeAll(frigates);                // фрегат — не шлюп: derived_from<NavyFrigate, TradeSloop>
        // (void)sloops.TotalFirepower();           // шлюп безоружен: derived_from<TradeSloop, IArmed>
        // (void)all.TotalFirepower();              // BaseShip про оружие не знает
    }

    return 0;
}
