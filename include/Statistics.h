#pragma once

#include <stdexcept>
#include <vector>

#include "Concepts.h"

// Какая доля вместимости занята, в процентах. Формула одна, типы разные:
// тонны — целые, масса с учётом дробной части — double. Бросает std::invalid_argument
// при вместимости <= 0 (ошибка программиста).
template <Numeric T>
[[nodiscard]] double FillPercent(T loaded, T capacity)
{
    if (capacity <= T{})
    {
        throw std::invalid_argument{ "FillPercent: вместимость должна быть положительной" };
    }
    return 100.0 * static_cast<double>(loaded) / static_cast<double>(capacity);
}

// Сумма значений любого складываемого типа: тонн, дней, золота.
template <Summable T>
[[nodiscard]] T Sum(const std::vector<T>& values)
{
    T total{};
    for (const T& value : values)
    {
        total = total + value;
    }
    return total;
}
