#include <algorithm>
#include <array>
#include <cstddef>
#include <functional>
#include <iostream>
#include <iterator>
#include <list>
#include <map>
#include <memory>
#include <ranges>
#include <span>
#include <string>
#include <variant>
#include <vector>

#include "Fleet.h"
#include "Galleon.h"
#include "Gold.h"
#include "Goods.h"
#include "Journal.h"
#include "NavyFrigate.h"
#include "Payment.h"
#include "PortRegistry.h"
#include "TradeSloop.h"

namespace
{
    void Section(const char* title)
    {
        std::cout << "\n=== " << title << " ===\n";
    }

    const char* YesNo(bool value)
    {
        return value ? "да" : "нет";
    }

    // Обобщённая лямбда: параметр auto, поэтому одна печать годится для любых контейнеров.
    // auto&&, а не const auto&: представление с фильтром нельзя обойти как константное.
    const auto PrintAll = [](const char* label, auto&& container) {
        std::cout << "  " << label << ": ";
        for (const auto& element : container)
        {
            std::cout << element << "; ";
        }
        std::cout << "\n";
    };

    void PrintShips(const Fleet<BaseShip>& fleet)
    {
        for (std::size_t i = 0; i < fleet.Size(); ++i)
        {
            const BaseShip& ship = fleet[i];
            std::cout << "    " << ship.GetName() << ": трюм " << ship.GetCurrentCargo() << "/"
                      << ship.GetCargoCapacity() << " т, осадка " << ship.GetDraft() << "\n";
        }
    }

    // Как оплачивают: для каждого типа внутри variant своя лямбда.
    std::string Describe(const Payment& payment)
    {
        return std::visit(Overloaded{
            [](const CashPayment& cash) {
                return "золотом, " + std::to_string(cash.amount.GetCoins()) + " зол.";
            },
            [](const CargoPayment& cargo) {
                return "товаром: " + cargo.goodName + ", " + std::to_string(cargo.tons) + " т";
            },
            [](const LetterOfMarque& letter) {
                return "каперским патентом (выдал: " + letter.issuer + ")";
            },
        }, payment);
    }
}

// Демонстрация заданий ЛР 7: контейнеры, алгоритмы и лямбда-функции.
int RunDemo()
{
    const auto port = std::make_shared<Port>("Барнаул");

    // Массив unique_ptr из пункта 12 ЛР 4 теперь std::vector внутри Fleet<BaseShip>.
    Fleet<BaseShip> fleet{ "Флот компании" };
    fleet.Add(std::make_unique<TradeSloop>("Ласточка", 40, port));
    fleet.Add(std::make_unique<NavyFrigate>("Стерегущий", 80, port, 2));
    fleet.Add(std::make_unique<Galleon>("Громовержец", 200, port));
    fleet.Add(std::make_unique<TradeSloop>("Чайка", 30, port));
    fleet.Add(std::make_unique<NavyFrigate>("Дозорный", 90, port, 4));

    // operator[] возвращает неконстантную ссылку, пока неконстантен сам флот.
    fleet[0].LoadCargo(30);
    fleet[1].LoadCargo(50);
    fleet[2].LoadCargo(150);
    fleet[4].LoadCargo(90);

    const Hold hold{ 10, 25, 0, 4 };

    // ---------------------------------------------------------------
    Section("1. Контейнеры");
    {
        std::cout << "  std::array  — " << GOODS.size() << " товара, в трюме " << TotalTons(hold)
                  << " т на " << CargoValue(hold) << " зол.\n";
        std::cout << "  std::vector — флот из " << fleet.Size()
                  << " судов: объекты разных классов через unique_ptr<BaseShip>\n";
        PrintShips(fleet);

        Journal journal{ 3 };
        journal.Add("вышли из Барнаула");
        journal.Add("шторм у мыса");
        journal.Add("пришли в Бийск");
        journal.Add("шторм на рейде");   // самая старая запись вытесняется из начала
        PrintAll("std::list   — журнал на 3 записи", journal.Entries());
        const std::size_t forgotten = journal.Forget("шторм");
        std::cout << "  вычеркнули записи про шторм: " << forgotten << "\n";
        PrintAll("осталось", journal.Entries());

        const std::map<std::string, Gold> prices{
            { "Томск", Gold{ 15 } }, { "Барнаул", Gold{ 10 } }, { "Бийск", Gold{ 20 } } };
        std::cout << "  std::map    — обход по алфавиту:";
        for (const auto& [name, price] : prices)
        {
            std::cout << " " << name << " " << price << ";";
        }
        std::cout << "\n";

        const std::vector<int> convoy{ 30, 50, 150 };
        std::cout << "  std::span   — одна функция TotalTons: трюм (array) " << TotalTons(hold)
                  << " т, конвой (vector) " << TotalTons(convoy) << " т, первые два судна "
                  << TotalTons(std::span{ convoy }.first(2)) << " т\n";
    }

    // ---------------------------------------------------------------
    Section("2. Сортировка и поиск");
    {
        fleet.Sort([](const BaseShip& left, const BaseShip& right) {
            return left.GetCargoCapacity() < right.GetCargoCapacity();
        });
        PrintAll("std::sort по вместимости", fleet.Names());

        fleet.Sort([](const BaseShip& left, const BaseShip& right) {
            return left.GetName() < right.GetName();
        });
        PrintAll("std::sort по названию", fleet.Names());

        const BaseShip* deep = fleet.FindIf([](const BaseShip& ship) { return ship.GetDraft() > 4; });
        std::cout << "  std::find_if, осадка больше 4: " << (deep ? deep->GetName() : "нет") << "\n";

        const std::vector<std::string> route{ "Барнаул", "Бийск", "Томск" };
        const auto stop = std::ranges::find(route, std::string{ "Бийск" });
        if (stop != route.end())
        {
            std::cout << "  std::find: Бийск — остановка маршрута №"
                      << std::distance(route.begin(), stop) + 1 << "\n";
        }
    }

    // ---------------------------------------------------------------
    Section("3. Минимум и максимум");
    {
        const BaseShip* biggest = fleet.MaxBy([](const BaseShip& ship) { return ship.GetCargoCapacity(); });
        const BaseShip* emptiest = fleet.MinBy([](const BaseShip& ship) { return ship.GetCurrentCargo(); });
        if (biggest != nullptr && emptiest != nullptr)
        {
            std::cout << "  std::max_element, самый большой трюм: " << biggest->GetName() << "\n";
            std::cout << "  std::min_element, меньше всего груза: " << emptiest->GetName() << "\n";
        }
    }

    // ---------------------------------------------------------------
    Section("4. Копирование, преобразование, представления");
    {
        const std::vector<const BaseShip*> withSpace =
            fleet.Select([](const BaseShip& ship) { return ship.GetFreeCapacity() >= 30; });
        std::cout << "  std::copy_if, свободно от 30 т:";
        for (const BaseShip* ship : withSpace)
        {
            std::cout << " " << ship->GetName() << ";";
        }
        std::cout << "\n";

        const std::vector<std::string> names = fleet.Names();   // std::transform
        std::list<std::string> roster;
        std::ranges::copy(names, std::back_inserter(roster));
        PrintAll("std::transform + std::copy, список названий", roster);

        // Представления ленивые: ничего не копируют и считают при обходе.
        auto onSale = GOODS
            | std::views::filter([](const GoodInfo& good) { return !good.contraband; })
            | std::views::transform([](const GoodInfo& good) { return good.name; });
        PrintAll("views::filter + views::transform, легальные товары", onSale);
    }

    // ---------------------------------------------------------------
    Section("5. Захват переменных");
    {
        int minFree = 10;
        const auto byValue = [minFree](const BaseShip& ship) { return ship.GetFreeCapacity() >= minFree; };
        const auto byReference = [&minFree](const BaseShip& ship) {
            return ship.GetFreeCapacity() >= minFree;
        };
        std::cout << "  minFree = " << minFree << ": по значению " << fleet.Select(byValue).size()
                  << ", по ссылке " << fleet.Select(byReference).size() << "\n";
        minFree = 40;
        std::cout << "  minFree = " << minFree << ": по значению " << fleet.Select(byValue).size()
                  << " (помнит 10), по ссылке " << fleet.Select(byReference).size() << " (видит 40)\n";
    }

    // ---------------------------------------------------------------
    Section("6. std::function в поле: правило портового сбора");
    PortRegistry registry{ [](const BaseShip& ship) { return Gold{ 20 } * ship.GetDraft(); } };
    {
        const BaseShip* galleon = fleet.Find("Громовержец");
        if (galleon != nullptr)
        {
            std::cout << "  сбор по осадке, Барнаул: " << registry.Charge("Барнаул", *galleon) << "\n";
            std::cout << "  сбор по осадке, Томск:   " << registry.Charge("Томск", *galleon) << "\n";

            // Меняем поведение: тот же реестр, другая лямбда.
            const Gold perTon{ 2 };
            registry.SetFeeRule([perTon](const BaseShip& ship) { return perTon * ship.GetCurrentCargo(); });
            std::cout << "  сбор по грузу, Бийск:    " << registry.Charge("Бийск", *galleon) << "\n";
        }
        std::cout << "  всего долгов: " << registry.TotalDebt() << "\n";

        registry.SetDebtLimit(Gold{ 100 });
        std::cout << "  захват [this]: долгов больше 100 зол. — " << registry.CountBigDebts();
        registry.SetDebtLimit(Gold{ 200 });
        std::cout << ", больше 200 зол. — " << registry.CountBigDebts() << "\n";
    }

    // ---------------------------------------------------------------
    Section("7. std::variant и std::visit: оплата сбора");
    {
        const std::map<std::string, Payment> payments{
            { "Барнаул", CashPayment{ Gold{ 90 } } },
            { "Бийск", CargoPayment{ "Ром", 5, Gold{ 12 } } },
            { "Томск", LetterOfMarque{ "губернатор" } },
        };
        for (const auto& [portName, payment] : payments)
        {
            const Gold before = registry.DebtOf(portName);
            const Gold paid = registry.Pay(portName, payment);
            std::cout << "  " << portName << ": долг " << before << ", платим " << Describe(payment)
                      << " — погашено " << paid << ", остаток " << registry.DebtOf(portName) << "\n";
        }

        // Обобщённая лямбда в visit: есть ли у варианта поле amount.
        Gold cash{};
        for (const auto& entry : payments)
        {
            std::visit([&cash](const auto& concrete) {
                if constexpr (requires { concrete.amount; })
                {
                    cash += concrete.amount;
                }
            }, entry.second);
        }
        std::cout << "  из них наличными предложено: " << cash << "\n";
    }

    // ---------------------------------------------------------------
    Section("8. Удаление и проверка условий");
    {
        std::cout << "  std::any_of, есть пустое судно: "
                  << YesNo(fleet.Any([](const BaseShip& ship) { return ship.GetCurrentCargo() == 0; }))
                  << "\n";
        std::cout << "  std::any_of, контрабанда в трюме: " << YesNo(HasContraband(hold)) << "\n";

        // Указатели из Select и Find после удаления использовать нельзя: берём новые.
        const std::size_t removed =
            fleet.RemoveIf([](const BaseShip& ship) { return ship.GetCurrentCargo() == 0; });
        std::cout << "  std::remove_if + erase, списано пустых судов: " << removed << "\n";
        PrintAll("остались", fleet.Names());

        const std::size_t closed = registry.ForgetPaid();
        std::cout << "  std::erase_if, закрыто оплаченных записей в реестре: " << closed
                  << ", открыто: " << registry.Debts().size() << "\n";
    }

    // ---------------------------------------------------------------
    Section("9. Обобщённая лямбда");
    {
        PrintAll("vector<string>", fleet.Names());
        PrintAll("array<int, 4>", hold);
        const std::list<Gold> fees{ Gold{ 40 }, Gold{ 75 } };
        PrintAll("list<Gold>", fees);

        // Шаблонная лямбда C++20: только для std::vector с любым типом элементов.
        const auto lastOf = []<typename T>(const std::vector<T>& values) {
            return values.empty() ? T{} : values.back();
        };
        std::cout << "  последний в vector<int>: " << lastOf(std::vector<int>{ 1, 2, 3 })
                  << ", в vector<string>: " << lastOf(fleet.Names()) << "\n";
    }

    return 0;
}
