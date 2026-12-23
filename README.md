# Sea Trade Simulator

Курсовой проект: игровой симулятор управления торговым судном
и морскими маршрутами.

## Автор

- Соколова Д. С.
- Группа: ПИ-51
- Дисциплина: Объектно-ориентированное программирование
- Преподаватель: доцент, к.ф.-м.н. Троицкий В. С.
- Учебное заведение: АлтГТУ им. И. И. Ползунова
- Год: 2026

## Описание

Однопользовательский консольный игровой симулятор с элементами
ролевой игры. Игрок управляет торговой компанией: нанимает
капитана и команду, выбирает судно, закупает товары, прокладывает
морские маршруты, сталкивается со случайными событиями (штормы,
пираты, таможенные досмотры) и взаимодействует с фракциями.

## Технологии

- **C++** (стандарт C++17)
- **ООП** (инкапсуляция, наследование, полиморфизм)
- Сборка: CMake (планируется)
- Формат данных: JSON/XML
- Интерфейс: консоль (ANSI-панели, ASCII/Unicode)

## Структура проекта
sea-trade-simulator/
├── src/ # исходный код (.cpp)
├── include/ # заголовочные файлы (.h)
├── docs/ # документация
├── tests/ # тесты
├── data/ # данные (сохранения, справочники)
├── .gitignore
└── README.md

## Статус проекта

- [x] Создан репозиторий и структура
- [x] Настроен `.gitignore`
- [ ] Реализованы классы (в процессе)
- [ ] Реализована игровая логика
- [ ] Добавлены тесты

> Проект находится в начальной стадии разработки. Классы, логика
> и документация будут дополняться по мере выполнения курсового.

## Лабораторная работа 3, часть 1 (C#)

Требуется .NET SDK 8.0 или новее. Команды выполняются из корня репозитория:

```
dotnet build csharp/SeaTradeSimulator
dotnet run --project csharp/SeaTradeSimulator
```

Если в консоли Windows вместо русских букв вопросительные знаки, выполните `chcp 65001`.

## Лабораторная работа 4, часть 2 (C#)

Ветка Git: `lab-04-csharp`. Иерархия судов из части 1 (C++) перенесена на C#:

- `BaseShip` — абстрактный базовый класс (`abstract`);
- `TradeSloop`, `NavyFrigate` — наследники;
- `Galleon` — `sealed`-класс;
- `Port` — порт приписки, вложенный объект для демонстрации копирования.

Показаны: `protected`, `: base(...)`, `: this(...)`, `override` с вызовом `base.Describe()` и без него,
`sealed override`, конструктор копирования, `MemberwiseClone()` (поверхностная и глубокая копия),
`this`, статическое поле и метод, `Equals`/`GetHashCode`, `using var`, `using static`
и псевдоним типа (`using Fleet = ...`).

Требуется .NET SDK 8.0 или новее. Команды выполняются из корня репозитория:

```
dotnet build csharp/SeaTradeSimulator
dotnet run --project csharp/SeaTradeSimulator
```

Если в консоли Windows вместо русских букв вопросительные знаки, выполните `chcp 65001`.

## Лабораторная работа №6, часть 2 (C#)

Ветка Git: `lab-06-csharp`. Тема: **«Статический полиморфизм»**, часть 1 (C++20) перенесена на C#.

- **Перегрузка методов:** `Fleet<T>.Find(string)` и `Find(int)`; `Operations.Salute(BaseShip)` и `Salute(NavyFrigate)`
  (версия выбирается по типу переменной, в отличие от `override`).
- **Операторы:** структура `Gold` (денежная сумма): `+`, `-`, `*` (составные `+=`, `*=` компилятор строит сам),
  `==` и `!=` поверх `Equals` и `GetHashCode`, `<`, `>`, `<=`, `>=` поверх `CompareTo`.
- **Вывод и аналог `friend`:** `ToString()` у `Gold` и виртуальный `BaseShip.ToString()` (печатает `Describe()`
  настоящего типа); вместо `friend` — `internal` (`Fleet<T>.Ships` виден всей сборке).
- **Обобщённые методы:** `Statistics.FillPercent<T>` (`where T : INumber<T>`) и
  `Statistics.Sum<T>` (`IAdditionOperators<T, T, T>`, `IAdditiveIdentity<T, T>`).
- **Обобщённый класс:** `Fleet<T> where T : BaseShip`; обобщённый метод `TakeAll<U>() where U : T`;
  метод расширения `TotalFirepower()` с ограничением `where T : BaseShip, IArmed`.

Требуется .NET SDK 8.0 или новее (обобщённая математика появилась в .NET 7). Команды из корня репозитория:

```
dotnet build csharp/SeaTradeSimulator
dotnet run --project csharp/SeaTradeSimulator -- --demo
```

Без `--demo` запускается игра. Если в консоли Windows вместо русских букв вопросительные знаки, выполните `chcp 65001`.
Строки с недопустимыми типами закомментированы в `Program.cs` (разделы 4 и 5): раскомментируйте любую,
чтобы увидеть ошибку компилятора.

## Лабораторная работа №7, часть 2 (C#)

Ветка Git: `lab-07-csharp`. Тема: **«Контейнеры, алгоритмы и лямбда-функции»**, перенос части 1 (C++) на C#.
Ветка построена поверх `game-godot`: консольная и графическая версии пользуются общей логикой.

| C++ | C# в проекте | Где |
|---|---|---|
| `std::array` | массив `T[]` (трюм, конвой) | `Program.cs` |
| `std::vector` | `List<T>` | суда в `Fleet<T>` |
| `std::list` | `LinkedList<T>` | `Journal.cs` |
| `std::map` | `SortedDictionary<TKey, TValue>` | долги портам в `PortRegistry.cs` |
| `std::span` | `ReadOnlySpan<int>` | `CargoMath.TotalTons` |
| `sort`, `find_if` | `List.Sort`, `FirstOrDefault` | `Fleet.cs` |
| `min_element`, `max_element` | `MinBy`, `MaxBy` | `Fleet.cs` |
| `copy_if`, `transform` | `Where(...).ToList()`, `Select` | `Fleet.cs` |
| `remove_if` + `erase` | `RemoveAll` | `Fleet.RemoveIf` |
| `any_of` | `Any` | `Fleet.cs` |
| `std::views` | ленивые `Where` и `Select` | `Program.cs`, `GameEngine.cs` |
| `std::variant` + `std::visit` | `abstract record Payment`, наследники и `switch` | `Payment.cs`, `PortRegistry.cs` |
| `std::function` | свойство `Func<BaseShip, Gold>` | `PortRegistry.FeeRule` |
| обобщённая лямбда | обобщённый метод `PrintAll<T>` | `Program.cs` |

В C# лямбда захватывает саму переменную и видит её изменения; захвата по значению нет, для этого делают копию.

```bash
dotnet build csharp/SeaTradeSimulator
dotnet run --project csharp/SeaTradeSimulator -- --demo   # демонстрация заданий ЛР 7
dotnet run --project csharp/SeaTradeSimulator             # игра
```

## Графическая версия (Godot 4, C#)

Ветка Git: `game-godot`. Игра с графикой лежит в `godot/SeaTrade`. Правила и состояние игры вынесены из консоли
в `csharp/SeaTradeSimulator/GameEngine.cs`: движок ничего не печатает и не читает с клавиатуры, им пользуются и консольная
версия (`Game.cs`), и Godot (проект подключает файлы логики ссылками, копий нет).

- Нужен **Godot 4.8 .NET** (godotengine.org, версия «.NET») и .NET SDK 10.0.
- Запуск: в Godot нажать **Import**, выбрать `godot/SeaTrade/project.godot`, затем F5.
- Управление: ЛКМ — плыть в точку, колесо мыши — масштаб.
- Консольная версия работает как раньше: `dotnet run --project csharp/SeaTradeSimulator`.
