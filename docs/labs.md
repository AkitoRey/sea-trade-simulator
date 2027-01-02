# Темы лабораторных работ в игре

Пути даны от `csharp/SeaTradeSimulator`. «Демо» означает, что приём показан, но в самой игре не участвует.

| ЛР | Тема | Где в игре |
|---|---|---|
| 2 | композиция | `TradingCompany` владеет кораблём (`GameEngine.StartNewGame`) |
| 2 | агрегация | корабль ссылается на `Port`, созданный вне его |
| 2 | инкапсуляция, проверки правил | `BaseShip.LoadCargo` |
| 3 | освобождение ресурса | `using var log = new VoyageLog(...)` в `GameEngine.Sail` |
| 4 | абстрактный класс, `protected`, `base(...)`, `sealed` | `BaseShip.cs`, `Ships.cs` |
| 4 | переопределение с `base.Describe()` и без | `Ships.cs` |
| 4 | конструктор копирования, глубокая копия | `Clone` в `Ships.cs`, покупка по образцу в `GameEngine.BuildShip` |
| 4 | поверхностная копия | `ShallowCopy` в `GameEngine.StormOptions` |
| 4 | статические члены, `Equals`, `GetHashCode` | `BaseShip.cs`, `Fleet.Add` |
| 4 | псевдоним типа, `using static` | `GameEngineFleet.cs` |
| 5 | интерфейс, `is` и `as` | `IArmed`, `GameEngine.Armed` |
| 5 | раннее связывание (`new`) | `GameEngine.KindOf` |
| 5 | конфигурирование объектом поведения | `IStormTactic`, `Captain.Tactic` |
| 5 | свои исключения, `catch`, `finally` | `Exceptions.cs`, `GameEngine.Sail` |
| 5 | `IComparable` | сортировка верфи в `BuildShip` |
| 6 | перегрузка методов | `Operations.Salute`, `Fleet.Find`, `Journal.Forget` |
| 6 | операторы, `==` и `Equals` | `Gold`, кошелёк `GameEngine.Purse` |
| 6 | `internal` вместо `friend` | `Fleet.Ships` |
| 6 | обобщённые методы с ограничением | `Statistics.FillPercent`, `Statistics.Sum` |
| 6 | обобщённый класс и метод в нём | `Fleet<T>`, `TakeAll<U>` |
| 7 | массив, `List`, `LinkedList`, `SortedDictionary`, `Span` | трюм, `Fleet`, `Journal<T>`, `PortRegistry`, `CargoMath` |
| 7 | алгоритмы LINQ, `MinBy`, `MaxBy`, `RemoveAll` | `GameEngine*.cs`, `Fleet.cs` |
| 7 | `record` и `switch` вместо `std::variant` | `Payment`, выкуп пиратам и пошлина |
| 7 | лямбда в `Func`, захват `this` | `PortRegistry.FeeRule`, `ResetLedger` |
| 7 | обобщённый метод вместо обобщённой лямбды | `GameEngine.JoinAll` |

## Что показывается только отдельно

- Сборщик мусора, разница ссылки и структуры (ЛР 3): ветка `lab-03-csharp`.
- Умные указатели, `friend`, виртуальный деструктор, перемещение: это C++, ветки `lab-*-cpp`.
- Ошибки компиляции при недопустимых типах (ЛР 6): ветка `lab-06-csharp`.
- Захват переменной и копии, замена правила в `Func` на ходу: `--demo`.
- `CrewMember` (ЛР 2): в игре не используется.
