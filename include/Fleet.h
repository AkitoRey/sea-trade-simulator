#pragma once

#include <algorithm>
#include <concepts>
#include <cstddef>
#include <iterator>
#include <memory>
#include <numeric>
#include <ranges>
#include <stdexcept>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

#include "BaseShip.h"
#include "IArmed.h"

// Флот: хранит суда одного вида. Контейнер — std::vector: суда обходят и берут по номеру
// постоянно, а добавляют только в конец.
// Вид задаётся параметром T, но только из иерархии BaseShip:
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
        return FindIf([shipName](const T& ship) { return ship.GetName() == shipName; });
    }

    [[nodiscard]] const T* Find(int inventoryNumber) const
    {
        return FindIf(
            [inventoryNumber](const T& ship) { return ship.GetInventoryNumber() == inventoryNumber; });
    }

    // ---- ЛР 7: алгоритмы. Условие или правило передаётся лямбдой ----

    // Первое судно, подходящее под условие, или nullptr.
    template <std::predicate<const T&> Predicate>
    [[nodiscard]] const T* FindIf(Predicate matches) const
    {
        const auto found = std::ranges::find_if(
            ships_, [&matches](const auto& ship) { return matches(*ship); });
        return found == ships_.end() ? nullptr : found->get();
    }

    template <std::predicate<const T&> Predicate>
    [[nodiscard]] bool Any(Predicate matches) const
    {
        return std::ranges::any_of(ships_, [&matches](const auto& ship) { return matches(*ship); });
    }

    // Подборка без передачи владения: обычные указатели. Годится, пока флот не менялся.
    template <std::predicate<const T&> Predicate>
    [[nodiscard]] std::vector<const T*> Select(Predicate matches) const
    {
        const auto all = ships_
            | std::views::transform([](const auto& ship) -> const T* { return ship.get(); });
        std::vector<const T*> selected;
        std::ranges::copy_if(all, std::back_inserter(selected),
                             [&matches](const T* ship) { return matches(*ship); });
        return selected;
    }

    // less(a, b) отвечает «a строго раньше b?».
    template <std::strict_weak_order<const T&, const T&> Less>
    void Sort(Less less)
    {
        std::ranges::sort(ships_, [&less](const auto& left, const auto& right) {
            return less(*left, *right);
        });
    }

    // Судно с наименьшим и наибольшим значением key(ship). Для пустого флота — nullptr.
    template <typename Key>
    [[nodiscard]] const T* MinBy(Key key) const
    {
        const auto found = std::ranges::min_element(
            ships_, {}, [&key](const auto& ship) { return key(*ship); });
        return found == ships_.end() ? nullptr : found->get();
    }

    template <typename Key>
    [[nodiscard]] const T* MaxBy(Key key) const
    {
        const auto found = std::ranges::max_element(
            ships_, {}, [&key](const auto& ship) { return key(*ship); });
        return found == ships_.end() ? nullptr : found->get();
    }

    // Списать суда из флота (они уничтожаются). remove_if только переставляет элементы,
    // удаляет хвост метод erase. Возвращает, сколько судов списано.
    template <std::predicate<const T&> Predicate>
    std::size_t RemoveIf(Predicate matches)
    {
        const auto tail = std::ranges::remove_if(
            ships_, [&matches](const auto& ship) { return matches(*ship); });
        const std::size_t removed = tail.size();
        ships_.erase(tail.begin(), tail.end());
        return removed;
    }

    [[nodiscard]] std::vector<std::string> Names() const
    {
        std::vector<std::string> names;
        names.reserve(ships_.size());
        std::ranges::transform(ships_, std::back_inserter(names),
                               [](const auto& ship) { return ship->GetName(); });
        return names;
    }

    [[nodiscard]] int TotalCapacity() const
    {
        return SumOf([](const T& ship) { return ship.GetCargoCapacity(); });
    }

    [[nodiscard]] int TotalCargo() const
    {
        return SumOf([](const T& ship) { return ship.GetCurrentCargo(); });
    }

    // Метод есть только у флота вооружённых судов: у Fleet<TradeSloop> и Fleet<BaseShip>
    // вызов не скомпилируется — шлюп безоружен, а BaseShip про оружие не знает.
    [[nodiscard]] int TotalFirepower() const
        requires std::derived_from<T, IArmed>
    {
        return SumOf([](const T& ship) { return ship.GetFirepower(); });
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
        auto incoming = other.ReleaseAll();
        std::ranges::move(incoming, std::back_inserter(ships_));   // unique_ptr<U> -> unique_ptr<T>
    }

private:
    template <typename Value>
    [[nodiscard]] int SumOf(Value value) const
    {
        return std::accumulate(ships_.begin(), ships_.end(), 0,
                               [&value](int sum, const auto& ship) { return sum + value(*ship); });
    }
};
