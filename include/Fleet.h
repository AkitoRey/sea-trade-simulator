#pragma once

#include <concepts>
#include <cstddef>
#include <memory>
#include <stdexcept>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

#include "BaseShip.h"
#include "IArmed.h"

// Флот: хранит суда одного вида. Вид задаётся параметром T, но только из иерархии BaseShip:
// Fleet<Port> не скомпилируется. Суда принадлежат флоту (unique_ptr).
template <typename T>
    requires std::derived_from<T, BaseShip>
class Fleet
{
private:
    std::string name_{};
    std::vector<std::unique_ptr<T>> ships_{};

public:
    explicit Fleet(std::string_view name)
        : name_{ name }
    {}

    // ---- Обычные методы: параметр T один на весь класс ----

    void Add(std::unique_ptr<T> ship)
    {
        if (!ship)
        {
            throw std::invalid_argument{ "в флот нельзя добавить пустое судно" };
        }
        ships_.push_back(std::move(ship));
    }

    [[nodiscard]] const std::string& GetName() const
    {
        return name_;
    }

    [[nodiscard]] std::size_t Size() const
    {
        return ships_.size();
    }

    // Тип известен точно: Fleet<NavyFrigate>[0] — это NavyFrigate&, проверка типа не нужна.
    [[nodiscard]] T& operator[](std::size_t index)
    {
        return *ships_.at(index);   // at проверяет границы
    }

    [[nodiscard]] const T& operator[](std::size_t index) const
    {
        return *ships_.at(index);
    }

    // Перегрузка: одно имя, два параметра. Версию выбирает компилятор по типу аргумента.
    // Возвращают nullptr, если судна нет.
    [[nodiscard]] const T* Find(std::string_view shipName) const
    {
        for (const auto& ship : ships_)
        {
            if (ship->GetName() == shipName)
            {
                return ship.get();
            }
        }
        return nullptr;
    }

    [[nodiscard]] const T* Find(int inventoryNumber) const
    {
        for (const auto& ship : ships_)
        {
            if (ship->GetInventoryNumber() == inventoryNumber)
            {
                return ship.get();
            }
        }
        return nullptr;
    }

    [[nodiscard]] int TotalCapacity() const
    {
        int total = 0;
        for (const auto& ship : ships_)
        {
            total += ship->GetCargoCapacity();
        }
        return total;
    }

    [[nodiscard]] int TotalCargo() const
    {
        int total = 0;
        for (const auto& ship : ships_)
        {
            total += ship->GetCurrentCargo();
        }
        return total;
    }

    // Метод есть только у флота вооружённых судов: у Fleet<TradeSloop> и Fleet<BaseShip>
    // вызов не скомпилируется — шлюп безоружен, а BaseShip про оружие не знает.
    [[nodiscard]] int TotalFirepower() const
        requires std::derived_from<T, IArmed>
    {
        int total = 0;
        for (const auto& ship : ships_)
        {
            total += ship->GetFirepower();
        }
        return total;
    }

    // Отдать все суда наружу, флот остаётся пустым.
    [[nodiscard]] std::vector<std::unique_ptr<T>> ReleaseAll()
    {
        return std::exchange(ships_, {});
    }

    // ---- Шаблонный метод: свой параметр U, помимо параметра класса T ----

    // Принять суда из другого флота. U должен быть T или его наследником:
    // Fleet<BaseShip> принимает фрегаты, а Fleet<TradeSloop> фрегаты не принимает.
    template <typename U>
        requires std::derived_from<U, T>
    void TakeAll(Fleet<U>& other)
    {
        for (auto& ship : other.ReleaseAll())
        {
            ships_.push_back(std::move(ship));   // unique_ptr<U> -> unique_ptr<T>
        }
    }
};
