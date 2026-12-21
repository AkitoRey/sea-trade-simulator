#pragma once

#include <cstddef>
#include <list>
#include <stdexcept>
#include <string>
#include <string_view>

// Судовой журнал на экране: хранит только последние записи (ЛР 7).
// std::list: новая запись добавляется в конец, самая старая убирается из начала,
// записи о ненужном вычёркиваются из середины — всё это без сдвига остальных элементов.
class Journal
{
private:
    std::list<std::string> entries_{};
    std::size_t capacity_{ 0 };

public:
    explicit Journal(std::size_t capacity)
        : capacity_{ capacity }
    {
        if (capacity == 0)
        {
            throw std::invalid_argument{ "Journal: вместимость должна быть положительной" };
        }
    }

    void Add(std::string entry)
    {
        entries_.push_back(std::move(entry));
        if (entries_.size() > capacity_)
        {
            entries_.pop_front();
        }
    }

    // Вычеркнуть все записи, где встречается слово. Возвращает, сколько вычеркнуто.
    std::size_t Forget(std::string_view word)
    {
        return std::erase_if(entries_, [word](const std::string& entry) {
            return entry.find(word) != std::string::npos;
        });
    }

    void Clear()
    {
        entries_.clear();
    }

    [[nodiscard]] const std::list<std::string>& Entries() const
    {
        return entries_;
    }
};
