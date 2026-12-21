#pragma once

#include <string>
#include <variant>

#include "Gold.h"

// Чем платят портовый сбор (ЛР 7). Вариантов всего три, и данные у них разные,
// поэтому std::variant: в каждый момент в нём лежит ровно один из них.
struct CashPayment
{
    Gold amount{};
};

struct CargoPayment   // расчёт товаром из трюма по оценочной цене
{
    std::string goodName{};
    int tons{ 0 };
    Gold pricePerTon{};
};

struct LetterOfMarque   // каперский патент: долг списывается целиком
{
    std::string issuer{};
};

using Payment = std::variant<CashPayment, CargoPayment, LetterOfMarque>;

// Собирает несколько лямбд в один объект с перегруженным operator() для std::visit.
template <typename... Handlers>
struct Overloaded : Handlers...
{
    using Handlers::operator()...;
};

// Подсказка вывода типов: нужна clang и старым компиляторам.
template <typename... Handlers>
Overloaded(Handlers...) -> Overloaded<Handlers...>;
