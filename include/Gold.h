#pragma once

#include <compare>
#include <ostream>

// Денежная сумма в золотых монетах (ЛР 6). Значимый класс: копируется целиком
// и сравнивается по содержимому, как обычное число.
class Gold
{
private:
    long long coins_{ 0 };

public:
    Gold() = default;
    // explicit: «Gold g = 10;» не скомпилируется, число не превращается в деньги незаметно.
    explicit Gold(long long coins)
        : coins_{ coins }
    {}

    long long GetCoins() const
    {
        return coins_;
    }

    // Составные операторы — методы: меняют левый объект и возвращают ссылку на него.
    Gold& operator+=(Gold other)
    {
        coins_ += other.coins_;
        return *this;
    }

    Gold& operator-=(Gold other)
    {
        coins_ -= other.coins_;
        return *this;
    }

    Gold& operator*=(int count)
    {
        coins_ *= count;
        return *this;
    }

    // Все шесть сравнений (==, !=, <, <=, >, >=) выводятся из этих двух строк.
    // Оба оператора сравнивают одно и то же поле, поэтому не противоречат друг другу.
    bool operator==(const Gold& other) const = default;
    auto operator<=>(const Gold& other) const = default;

    // Оператору вывода нужен закрытый coins_, а левый операнд у него — поток, а не Gold.
    // Значит, это не метод, а друг: класс сам открывает ему доступ.
    friend std::ostream& operator<<(std::ostream& out, Gold gold)
    {
        return out << gold.coins_ << " зол.";
    }
};

// Бинарные операторы — обычные функции, выраженные через составные. Закрытые поля
// им не нужны, поэтому друзьями они не объявлены.
inline Gold operator+(Gold left, Gold right)
{
    left += right;
    return left;
}

inline Gold operator-(Gold left, Gold right)
{
    left -= right;
    return left;
}

inline Gold operator*(Gold price, int count)
{
    price *= count;
    return price;
}

// Чтобы работало и «3 * price», а не только «price * 3».
inline Gold operator*(int count, Gold price)
{
    return price * count;
}
