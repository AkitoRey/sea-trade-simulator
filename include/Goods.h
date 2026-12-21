#pragma once

#include <algorithm>
#include <array>
#include <cstddef>
#include <numeric>
#include <span>
#include <string_view>

// Товары рынка (ЛР 7). Их всегда ровно четыре, поэтому std::array, а не std::vector:
// размер известен при компиляции, доступ по номеру товара мгновенный, память в куче не нужна.
struct GoodInfo
{
    std::string_view name;
    int basePrice;
    bool contraband;
};

inline constexpr std::size_t GOODS_COUNT = 4;

inline constexpr std::array<GoodInfo, GOODS_COUNT> GOODS{ {
    { "Ром", 12, false },
    { "Зерно", 6, false },
    { "Пушнина", 22, false },
    { "Шёлк", 45, true },
} };

// Трюм: сколько тонн каждого товара на борту. Индекс совпадает с индексом в GOODS.
using Hold = std::array<int, GOODS_COUNT>;

// std::span — «окно» на чужие элементы: одна функция принимает и std::array, и std::vector,
// и их часть, ничего не копируя.
[[nodiscard]] inline int TotalTons(std::span<const int> tons)
{
    return std::accumulate(tons.begin(), tons.end(), 0);
}

// Стоимость груза по базовым ценам.
[[nodiscard]] inline int CargoValue(const Hold& hold)
{
    return std::transform_reduce(hold.begin(), hold.end(), GOODS.begin(), 0, std::plus<>{},
                                 [](int tons, const GoodInfo& good) { return tons * good.basePrice; });
}

// Есть ли на борту хоть тонна контрабанды.
[[nodiscard]] inline bool HasContraband(const Hold& hold)
{
    return std::ranges::any_of(GOODS, [&hold](const GoodInfo& good) {
        const auto index = static_cast<std::size_t>(&good - GOODS.data());
        return good.contraband && hold[index] > 0;
    });
}
