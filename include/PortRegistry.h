#pragma once

#include <cstddef>
#include <functional>
#include <map>
#include <string>

#include "BaseShip.h"
#include "Gold.h"
#include "Payment.h"

// Правило расчёта портового сбора: любое, что вызывается от судна и даёт сумму.
using FeeRule = std::function<Gold(const BaseShip&)>;

// Портовый реестр: сколько компания должна каждому порту (ЛР 7).
// std::map: долг ищется по названию порта за O(log n), а обход идёт по алфавиту.
class PortRegistry
{
private:
    std::map<std::string, Gold> debts_{};
    FeeRule feeRule_{};        // поведение в поле: меняется во время работы
    Gold debtLimit_{ 100 };    // долг выше лимита считается крупным

public:
    // Бросают std::invalid_argument, если правило не задано.
    explicit PortRegistry(FeeRule rule);
    void SetFeeRule(FeeRule rule);
    void SetDebtLimit(Gold limit);

    // Начислить сбор за заход судна. Возвращает начисленную сумму.
    Gold Charge(const std::string& portName, const BaseShip& ship);

    // Погасить долг. Возвращает, на сколько он уменьшился (сдачу порт не даёт).
    Gold Pay(const std::string& portName, const Payment& payment);

    [[nodiscard]] Gold DebtOf(const std::string& portName) const;
    [[nodiscard]] Gold TotalDebt() const;
    [[nodiscard]] std::size_t CountBigDebts() const;

    // Убрать порты без долга. Возвращает, сколько записей удалено.
    std::size_t ForgetPaid();

    [[nodiscard]] const std::map<std::string, Gold>& Debts() const;
};
