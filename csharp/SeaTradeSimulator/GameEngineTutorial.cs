namespace SeaTradeSimulator;

public enum TutorialStep
{
    Off, TakeOrder, BuyCargo, BuyProvisions, SailToClient, DeliverOrder,
    ReturnHome, VisitBar, BuySmuggle, HideSmuggle, SailSmuggle, DeliverSmuggle,
}

/// <summary>Обучающий старт: два рейса с подсказками и общий текст «Как играть».</summary>
public partial class GameEngine
{
    public const int TutorialClient = 2;       // Янтарный Мыс: честный заказ
    public const int TutorialSmugglePort = 1;  // Штормград: контрабанда
    private const int HonestId = -1, SmuggleId = -2;
    private const int Rum = 0, Silk = 3, HonestTons = 5, SmuggleTons = 3;

    private bool _tutorial;
    private bool _tutProvisions, _tutHonestDone;

    public bool TutorialActive => _tutorial;

    /// <summary>Включить подсказки сразу после начала новой игры.</summary>
    public void StartTutorial()
    {
        _tutorial = true;
        _tutProvisions = _tutHonestDone = false;
    }

    private static readonly Contract TutorialHonest = new(HonestId, ContractKind.Delivery, "Первый заказ",
        "Трактирщику в Янтарном Мысе нужен ром. Купите на рынке и привезите.", -1, false,
        0, TutorialClient, Rum, HonestTons, 8, 0, 170, 40, false);

    private static readonly Contract TutorialSmuggle = new(SmuggleId, ContractKind.Smuggle, "Шёлк для Штормграда",
        "Борис: «В Штормграде шёлк под запретом, потому и платят. Спрячь в тайник и вези».", 0, true,
        0, TutorialSmugglePort, Silk, SmuggleTons, 8, 0, 270, 60, false);

    private IReadOnlyList<Contract> TutorialOffers(bool illegal) => TutorialStep switch
    {
        TutorialStep.TakeOrder when !illegal && PortIndex == 0 => new[] { TutorialHonest },
        TutorialStep.VisitBar when illegal => new[] { TutorialSmuggle },
        _ => Array.Empty<Contract>(),
    };

    public TutorialStep TutorialStep
    {
        get
        {
            if (!_tutorial)
            {
                return TutorialStep.Off;
            }
            if (!_tutHonestDone)
            {
                if (!_active.Any(c => c.Id == HonestId)) return TutorialStep.TakeOrder;
                if (PortIndex == TutorialClient && _cargo[Rum] + _stash[Rum] >= HonestTons) return TutorialStep.DeliverOrder;
                if (_cargo[Rum] < HonestTons) return TutorialStep.BuyCargo;
                return _tutProvisions ? TutorialStep.SailToClient : TutorialStep.BuyProvisions;
            }
            if (!_active.Any(c => c.Id == SmuggleId))
            {
                return PortIndex == 0 ? TutorialStep.VisitBar : TutorialStep.ReturnHome;
            }
            int silk = _cargo[Silk] + _stash[Silk];
            if (PortIndex == TutorialSmugglePort && silk >= SmuggleTons) return TutorialStep.DeliverSmuggle;
            if (silk < SmuggleTons) return TutorialStep.BuySmuggle;
            return _stash[Silk] < SmuggleTons ? TutorialStep.HideSmuggle : TutorialStep.SailSmuggle;
        }
    }

    public string TutorialHint => TutorialStep switch
    {
        TutorialStep.TakeOrder => "Это ваш долг: деньги копят торговлей и заказами. Зайдите в Порт-контору, спросите про заказы и возьмите первый.",
        TutorialStep.BuyCargo => $"Заказ взят. Теперь на Рынке купите {HonestTons} т рома (цена слева, сколько на борту рядом).",
        TutorialStep.BuyProvisions => "В пути команда ест. Зайдите в Лавку провианта и купите провизию: без неё из порта не выйти.",
        TutorialStep.SailToClient => "Пора плыть. Нажмите «Отплыть», потом щёлкните по Янтарному Мысу. Перед выходом покажут расходы, доход и риски.",
        TutorialStep.DeliverOrder => "Вы на месте. Откройте «Контракты» и сдайте груз.",
        TutorialStep.ReturnHome => "Отлично, это честный путь: репутация торговца растёт. Теперь вернитесь в Лунную Гавань: вас ждёт Борис.",
        TutorialStep.VisitBar => "Зайдите в бар и спросите Бориса о тихих заказах. Это контрабанда: платят больше, но рискуете. Можно и отказаться.",
        TutorialStep.BuySmuggle => $"Купите на Рынке {SmuggleTons} т шёлка. Здесь он разрешён, а в Штормграде запрещён.",
        TutorialStep.HideSmuggle => "Нажмите на свой кораблик и переложите шёлк «В тайник». Честный груз в трюме тоже прикрывает тайник.",
        TutorialStep.SailSmuggle => "Плывите в Штормград: там строгая стража. В расчёте перед отплытием смотрите на шанс обыска.",
        TutorialStep.DeliverSmuggle => "Досмотр позади. Откройте «Контракты» и отдайте шёлк.",
        _ => "",
    };

    /// <summary>Отказ от контрабанды или пропуск обучения.</summary>
    public void SkipTutorial()
    {
        if (!_tutorial)
        {
            return;
        }
        _tutorial = false;
        _story.Enqueue(new StoryItem("Дальше сами", TutorialSummary));
    }

    private const string TutorialSummary =
        "Главное:\n" +
        "• Репутация торговца даёт крупные заказы, скидки и редкие обыски.\n" +
        "• Слава контрабандиста поднимает плату за тёмные дела, но отпугивает купцов.\n" +
        "• Подозрение растёт после находок и спадает со временем.\n" +
        "• В море будут шторма, пираты и патрули: теперь они настоящие.\n\n" +
        "Долг платят частями в Порт-конторе. Правила всегда под кнопкой «?» справа вверху.";

    private void TutorialDelivered(int contractId)
    {
        if (!_tutorial)
        {
            return;
        }
        if (contractId == HonestId)
        {
            _tutHonestDone = true;
        }
        if (contractId == SmuggleId)
        {
            SkipTutorial();
        }
    }

    // В учебных рейсах досмотр всегда проходит благополучно: игрок только знакомится с ним.
    private void TutorialCustoms()
    {
        if (BannedByPort[PortIndex].Any(g => _cargo[g] + _stash[g] > 0))
        {
            _story.Enqueue(new StoryItem("Первый досмотр",
                $"Стража перерыла трюм и ничего не нашла. Шанс обыска зависит от порта, подозрения, репутации и честного груза, " +
                $"а тайник сейчас нашли бы с шансом {StashFindPercent()}%.\n\n" +
                "Попадётесь по-настоящему: груз заберут, выпишут штраф, поднимется подозрение. Можно будет дать взятку или прорываться."));
        }
    }

    // ---------- как играть ----------
    public const string HowToPlay =
        "ЦЕЛЬ\n" +
        "Вернуть корабелу Грэю долг за корабль за 45 суток. Платят частями в Порт-конторе Лунной Гавани: к 12, 22, 32 и 45-м суткам. Вторая просрочка: конец игры.\n\n" +
        "ЧЕСТНАЯ ТОРГОВЛЯ\n" +
        "• Покупайте дешевле, продавайте дороже. Проданная партия сбивает цену в порту примерно на 6 суток.\n" +
        "• Заказы клерка платят надёжно. Соперник Гаспар Вольт везёт такой же груз: опоздаете, получите 70%.\n" +
        "• В порту берут пошлину за честный товар.\n\n" +
        "КОНТРАБАНДА\n" +
        "• В части портов шёлк, порох, реликвии, настойки и камни запрещены и стоят дороже.\n" +
        "• Прячьте их в тайник (щелчок по кораблю). Честный груз в трюме прикрывает тайник.\n" +
        "• При обыске: заплатить штраф, дать взятку или прорываться.\n\n" +
        "РЕПУТАЦИИ\n" +
        "• Торговец: крупные заказы, скидки, реже обыски.\n" +
        "• Контрабандист: дороже тёмные заказы, но купцы сторонятся.\n" +
        "• Подозрение: чаще обыски и патрули, спадает на 1 за сутки.\n\n" +
        "В ПУТИ\n" +
        "• Каждые сутки тратятся провизия и жалованье. Перед отплытием смотрите расчёт.\n" +
        "• Шторм: капитан выбирает тактику. Пираты: бой (орудия есть у фрегата и галеона), бегство, выкуп или переговоры.\n" +
        "• Корпус разбит больше чем наполовину: путь на сутки дольше, можно утонуть.\n" +
        "• Галеон в мелком порту платит за шлюпки.\n\n" +
        "СЮЖЕТ\n" +
        "Три главы. В третьей выберите путь: честный капитан, «Чёрная Вдова» или сделка со стражей. Концовка зависит от пути и репутаций. На верфи есть улучшения корабля.";
}
