#pragma once

#include <concepts>

// Число: целое (кроме bool) или с плавающей точкой. Gold и std::string не подходят.
template <typename T>
concept Numeric = (std::integral<T> && !std::same_as<T, bool>) || std::floating_point<T>;

// Тип, значения которого можно складывать: a + b даёт тот же тип, есть значение по умолчанию.
// Подходят int, double, Gold; Port не подходит.
template <typename T>
concept Summable = std::default_initializable<T> && requires(T a, T b)
{
    { a + b } -> std::same_as<T>;
};
