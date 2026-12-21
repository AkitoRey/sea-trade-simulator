#include "PortRegistry.h"

#include <algorithm>
#include <numeric>
#include <stdexcept>
#include <utility>

PortRegistry::PortRegistry(FeeRule rule)
{
    SetFeeRule(std::move(rule));
}

void PortRegistry::SetFeeRule(FeeRule rule)
{
    if (!rule)
    {
        throw std::invalid_argument{ "PortRegistry: правило сбора не задано" };
    }
    feeRule_ = std::move(rule);
}

void PortRegistry::SetDebtLimit(Gold limit)
{
    debtLimit_ = limit;
}

Gold PortRegistry::Charge(const std::string& portName, const BaseShip& ship)
{
    const Gold fee = feeRule_(ship);
    debts_[portName] += fee;   // нет такого порта — operator[] создаст запись с нулём
    return fee;
}

Gold PortRegistry::Pay(const std::string& portName, const Payment& payment)
{
    const auto entry = debts_.find(portName);
    if (entry == debts_.end())
    {
        return Gold{};
    }
    Gold& debt = entry->second;

    // Компилятор требует обработчик для каждого варианта: забыть один нельзя.
    const Gold offered = std::visit(Overloaded{
        [](const CashPayment& cash) { return cash.amount; },
        [](const CargoPayment& cargo) { return cargo.pricePerTon * cargo.tons; },
        [&debt](const LetterOfMarque&) { return debt; },
    }, payment);

    const Gold paid = std::min(offered, debt);
    debt -= paid;
    return paid;
}

Gold PortRegistry::DebtOf(const std::string& portName) const
{
    const auto entry = debts_.find(portName);   // find, а не operator[]: запись не создаётся
    return entry == debts_.end() ? Gold{} : entry->second;
}

Gold PortRegistry::TotalDebt() const
{
    return std::accumulate(debts_.begin(), debts_.end(), Gold{},
                           [](Gold sum, const auto& entry) { return sum + entry.second; });
}

std::size_t PortRegistry::CountBigDebts() const
{
    // [this]: лямбда внутри метода видит поле debtLimit_ этого объекта.
    return static_cast<std::size_t>(std::ranges::count_if(
        debts_, [this](const auto& entry) { return entry.second > debtLimit_; }));
}

std::size_t PortRegistry::ForgetPaid()
{
    return std::erase_if(debts_, [](const auto& entry) { return entry.second == Gold{}; });
}

const std::map<std::string, Gold>& PortRegistry::Debts() const
{
    return debts_;
}
