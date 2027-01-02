namespace SeaTradeSimulator;

// Сюжет: письма Грэя, три главы, взнос, выбор пути и три концовки; улучшения корабля.
// Как и остальной движок, ничего не печатает: интерфейс забирает письма через TakeStory().

/// <summary>Три пути к финалу: честный капитан, «Чёрная Вдова», сделка со стражей.</summary>
public enum StoryPath { None, Honest, Widow, Deal }

/// <summary>Письмо или весть, которую нужно показать игроку.</summary>
public sealed record StoryItem(string Title, string Text);

/// <summary>Путь в финале: можно ли его выбрать сейчас и почему нет.</summary>
public sealed record PathInfo(StoryPath Path, string Name, string Pitch, bool Available, string Why);

public enum Upgrade { Hull, Sails, Stash, Cannons }

public sealed record UpgradeInfo(Upgrade Id, string Name, int Price, string Desc);

public partial class GameEngine
{
    /// <summary>График долга: к какому дню и сколько. Последняя часть закрывается расчётом.</summary>
    public static readonly (int Day, int Amount)[] Installments = { (12, 200), (22, 400), (32, 600), (45, 1800) };
    public const int LateDays = 5;          // отсрочка после первой просрочки
    public const int LateHullDamage = 30;
    public static int FinalGrace = 3;          // если деньги собраны, Грэй ждёт ещё столько суток после срока
    public const int CannonBonus = 14;        // добавка к огневой мощи за «+2 орудия»

    public static readonly IReadOnlyList<UpgradeInfo> UpgradeList = new UpgradeInfo[]
    {
        new(Upgrade.Hull, "Усиленный корпус", 350, "+30 к прочности корпуса, судно сразу чинится на эти 30."),
        new(Upgrade.Sails, "Улучшенные паруса", 450, "Дальние переходы (3 суток) становятся на сутки короче; проще уйти от пиратов."),
        new(Upgrade.Stash, "Расширенный тайник", 500, "+5 мест в тайнике; стража находит его реже."),
        new(Upgrade.Cannons, "Дополнительные орудия", 400, $"+2 пушки: огневая мощь +{CannonBonus}. Только для вооружённых судов."),
    };

    private readonly bool[] _upg = new bool[4];
    private readonly Queue<StoryItem> _story = new();
    private bool _ch2Told, _ch3Told, _goalTold;

    public int PaidToGrey { get; private set; }
    public int InstallmentsPaid { get; private set; }
    public int MissedPayments { get; private set; }
    private int _extraDays;
    private int _surcharge;

    /// <summary>Есть ли ещё промежуточный взнос (последняя часть платится при расчёте).</summary>
    public bool HasInstallment => InstallmentsPaid < Installments.Length - 1;
    public int Part(int i) => (int)Math.Round(Installments[i].Amount * DebtFactor(Level) / 50) * 50;
    public int Goal => Enumerable.Range(0, Installments.Length).Sum(Part);
    public string Schedule => string.Join(", ", Enumerable.Range(0, Installments.Length).Select(i => $"{Part(i)} к {Installments[i].Day}-м суткам"));
    public int NextPayment => Part(InstallmentsPaid) + _surcharge;
    public int NextPaymentDay => Installments[InstallmentsPaid].Day + _extraDays;
    public StoryPath Pledge { get; private set; }
    public StoryPath EndingPath { get; private set; }
    public int EndingTier { get; private set; }
    public string EndingTitle { get; private set; } = "";

    /// <summary>Глава сюжета: I — 1–15 сутки, II — 16–30, III — с 31-х.</summary>
    public int Chapter => Day <= 15 ? 1 : Day <= 30 ? 2 : 3;

    public static string ChapterName(int chapter) => chapter switch
    {
        1 => "Глава I. Долг",
        2 => "Глава II. Чёрная Вдова",
        _ => "Глава III. Расчёт",
    };

    /// <summary>Сколько в сумме уже собрано на выплату долга: золото на руках плюс взнос Грэю.</summary>
    public int Progress => Gold + PaidToGrey;

    public bool GoalReached => Progress >= Goal;

    /// <summary>Крайний срок расчёта: 45 суток, а если деньги собраны, ещё несколько на дорогу в Лунную Гавань.</summary>
    public int Deadline => MaxDay + (GoalReached ? FinalGrace : 0);

    public bool Has(Upgrade u) => _upg[(int)u];

    private void ResetStory()
    {
        Array.Clear(_upg);
        _story.Clear();
        _ch2Told = _ch3Told = _goalTold = false;
        PaidToGrey = 0;
        MissedPayments = _extraDays = _surcharge = InstallmentsPaid = 0;
        
        Pledge = StoryPath.None;
        EndingPath = StoryPath.None;
        EndingTier = 0;
        EndingTitle = "";
        _story.Enqueue(new StoryItem("Письмо старика Грэя",
            $"Капитан {Captain.Name}!\n\n" +
            $"Напоминаю, как обстоят дела. Я Грэй, хозяин верфи в Лунной Гавани. Ваша торговая компания «Лунный Прилив» взяла у меня " +
            $"корабль «{Ship.Name}» в долг. Теперь вы должны мне {Goal} золотых, и срок на это {MaxDay} суток. " +
            "Не вернёте, корабль снова мой.\n\n" +
            "Начните с «Солёного якоря» в Лунной Гавани: хозяин, Борис Марен по прозвищу Крюк, знает, где платят. " +
            "Только держитесь подальше от Веры Кассель из Штормграда. Она читает чужие трюмы лучше, чем свои бумаги.\n\n" +
            "Платить будете частями: " +
            Schedule + ". " +
            "Просрочите раз, пришлю людей. Просрочите дважды, заберу корабль. " +
            $"Команде платите сами: {DailyWage} золотых за сутки в море.\n\n" +
            "Деньги несите мне в Порт-контору Лунной Гавани.\n\nЭ. Грэй"));
    }

    // ---------- письма ----------
    public bool HasStory => _story.Count > 0;

    public StoryItem? TakeStory() => _story.Count > 0 ? _story.Dequeue() : null;

    private void CheckStory()
    {
        if (Day >= 16 && !_ch2Told)
        {
            _ch2Told = true;
            _story.Enqueue(new StoryItem(ChapterName(2),
                "Две недели прошло, и старик Грэй внимательно следит, платите ли вы в срок.\n\n" +
                "В портах шепчутся о «Чёрной Вдове», пиратском бриге, который берёт не только золото. " +
                "Вера Кассель в Штормграде присматривается к вашему кораблю. А Элиза Морн из Тихой Бухты намекает, что пираты любят полезных людей.\n\n" +
                "Говорят, у самого Грэя в прошлом не всё чисто. Борис знает больше, чем говорит."));
        }
        if (Day >= 31 && !_ch3Told)
        {
            _ch3Told = true;
            _story.Enqueue(new StoryItem(ChapterName(3),
                "Грэй узнал, что вы слишком много знаете о его прошлом. Теперь он смотрит на вас иначе.\n\n" +
                "Пришло время выбрать сторону. Предложения уже ждут:\n" +
                "· Борис Марен (Лунная Гавань) предлагает честный путь: выкупить корабль и сохранить компанию.\n" +
                "· Элиза Морн (Тихая Бухта) зовёт на «Чёрную Вдову».\n" +
                "· Вера Кассель (Штормград) обещает чистое досье за имена контрабандистов.\n\n" +
                "Когда деньги будут собраны, вернитесь в Порт-контору Лунной Гавани и закройте долг."));
        }
        CheckPayments();
        if (!_goalTold && GoalReached)
        {
            _goalTold = true;
            _story.Enqueue(new StoryItem("Деньги собраны",
                $"В трюме и на счету у вас набралось {Goal} золотых. Осталось вернуться в Лунную Гавань и закрыть долг в Порт-конторе " +
                $"(не позже {MaxDay + FinalGrace}-х суток). Но Грэй принимает расчёт только с 31-х суток: до тех пор торгуйте дальше и решайте, чью сторону принять."));
        }
    }

    // ---------- взносы Грэю ----------
    private void CheckPayments()
    {
        if (IsOver || !HasInstallment || GoalReached || Day <= NextPaymentDay)
            return;
        MissedPayments++;
        if (MissedPayments >= 2)
        {
            Finish(false, $"Вторая просрочка: люди Грэя забрали корабль. Выплачено {PaidToGrey} из {Goal}.");
            return;
        }
        _surcharge = Part(InstallmentsPaid) / 10;
        _extraDays = Day - Installments[InstallmentsPaid].Day + LateDays;
        Hull = Math.Max(1, Hull - LateHullDamage);
        ChangeSuspicion(15);
        ChangeMerchant(-8);
        _story.Enqueue(new StoryItem("Люди Грэя",
            $"Срок взноса прошёл. Ночью люди Грэя прорубили вам борт и шепнули страже ваше имя.\n\n" +
            $"Теперь нужно внести {NextPayment} золотых до {NextPaymentDay}-х суток. Второй раз предупреждать не будут."));
        Note("просрочен взнос Грэю: корпус повреждён, стража настороже", NoteKind.Bad);
    }

    public bool CanPayInterim => CanAct() && PortIndex == 0 && HasInstallment && Purse >= new Gold(NextPayment);

    public ActionResult PayInterim()
    {
        if (!CanAct() || PortIndex != 0)
            return Fail("Платить Грэю можно в Порт-конторе Лунной Гавани");
        if (!HasInstallment)
            return Fail("Остался только окончательный расчёт");
        if (Purse < new Gold(NextPayment))
            return Fail($"Для взноса нужно {NextPayment} золота");
        int amount = NextPayment;
        Purse -= new Gold(amount);
        PaidToGrey += amount;
        InstallmentsPaid++;
        _surcharge = 0;
        _extraDays = 0;
        ChangeMerchant(3);
        return Done($"взнос Грэю: {amount} золота зачтено в счёт долга", NoteKind.Good);
    }

    public IReadOnlyList<PathInfo> PathOptions()
    {
        int trustSum = 0;
        for (int i = 0; i < 5; i++)
        {
            trustSum += _trust[i];
        }
        bool late = Chapter >= 3;
        string wait = "Предложение будет с 31-х суток (глава III).";
        return new[]
        {
            new PathInfo(StoryPath.Honest, "Честный капитан",
                "Рассчитаться с Грэем без тёмных сделок. Борис поможет выкупить корабль.",
                late && Pledge == StoryPath.None && MerchantRep >= HonestPledgeRep && !MerchantsWary,
                !late ? wait : Pledge != StoryPath.None ? "Выбор уже сделан." : $"Нужны репутация торговца {HonestPledgeRep}+ и слава контрабандиста ниже {WaryFame}."),
            new PathInfo(StoryPath.Widow, "Чёрная Вдова",
                "Принять предложение Элизы: пираты и контрабандисты станут вашей командой.",
                late && Pledge == StoryPath.None && _trust[4] >= 40 && SmugglerFame >= 10,
                !late ? wait : Pledge != StoryPath.None ? "Выбор уже сделан." : "Нужны доверие Элизы 40+ и известность среди барыг 10+."),
            new PathInfo(StoryPath.Deal, "Сделка со стражей",
                "Сдать Вере имена контрабандистов в обмен на чистое досье и защиту.",
                late && Pledge == StoryPath.None && trustSum >= 60,
                !late ? wait : Pledge != StoryPath.None ? "Выбор уже сделан." : "Вере нужны имена: суммарное доверие контрабандистов должно быть 60+."),
        };
    }

    /// <summary>Сделать выбор. Честный путь решается в «Солёном якоре», пираты в Тихой Бухте, стража в Штормграде.</summary>
    public ActionResult MakePledge(StoryPath path)
    {
        if (!CanAct())
        {
            return new ActionResult(false);
        }
        int place = path switch { StoryPath.Honest => 0, StoryPath.Widow => 4, StoryPath.Deal => 1, _ => -1 };
        if (place < 0 || PortIndex != place)
        {
            return Fail("Этот разговор нужно вести в другом порту");
        }
        PathInfo info = PathOptions().First(p => p.Path == path);
        if (!info.Available)
        {
            return Fail(info.Why.Length > 0 ? info.Why : "Сейчас это недоступно");
        }
        Pledge = path;
        switch (path)
        {
            case StoryPath.Honest:
                ChangeMerchant(8);
                ChangeTrust(0, 10);
                Note("вы выбрали честный путь: Борис поможет с выкупом корабля", NoteKind.Good);
                break;
            case StoryPath.Widow:
                ChangeFame(15);
                ChangeMerchant(-15);
                ChangeSuspicion(10);
                ChangeTrust(4, 10);
                Note("вы приняли предложение Элизы: «Чёрная Вдова» теперь на вашей стороне", NoteKind.Warn);
                break;
            default:
                for (int i = 0; i < 5; i++)
                {
                    ChangeTrust(i, -15);
                }
                ChangeFame(-30);
                ChangeSuspicion(-25);
                ChangeMerchant(5);
                Note("вы передали Вере имена: досье чисто, но контрабандисты вас не простят", NoteKind.Warn);
                break;
        }
        return new ActionResult(true, "");
    }

    // ---------- расчёт с Грэем ----------
    public bool CanSettle => CanAct() && PortIndex == 0 && GoalReached && Chapter >= 3;

    private static readonly string[] PathTitles =
    {
        "Скромный выкуп", "Капитан честного флага", "Верфь у вас в руках",
        "Гость «Вдовы»", "Команда «Чёрной Вдовы»", "Хозяйка тёмных вод",
        "Тихая сделка", "Человек стражи", "Тень в мундире",
    };

    public ActionResult Settle()
    {
        if (!CanSettle)
        {
            if (!GoalReached)
            {
                return Fail($"Пока собрано {Progress} из {Goal}");
            }
            return Fail(PortIndex != 0 ? "Расплатиться можно только в Порт-конторе Лунной Гавани"
                : Chapter < 3 ? "Грэй назначил расчёт не раньше 31-х суток (глава III): пока можно продолжать торговлю и сделать выбор"
                : "Сейчас расплатиться нельзя");
        }
        // без объявленного выбора капитана судят по репутации: контрабандиста честным не назовут
        bool freelancer = Pledge == StoryPath.None && SmugglerFame >= WaryFame && SmugglerFame > MerchantRep;
        StoryPath path = Pledge != StoryPath.None || freelancer ? Pledge : StoryPath.Honest;

        int pts = Math.Clamp((Progress - Goal) / 250, 0, 3)
                  + Math.Min(3, ContractsDone / 4)
                  + FinalsDone * 2
                  + (MissedPayments == 0 ? 1 : 0)
                  + (Pledge != StoryPath.None ? 1 : 0);
        pts += path switch
        {
            StoryPath.Honest => Math.Clamp(MerchantRep / 25, 0, 3),
            StoryPath.Widow => Math.Clamp(_trust[4] / 25, 0, 3) + Math.Clamp(SmugglerFame / 40, 0, 2),
            StoryPath.Deal => Math.Clamp((_trust.Sum()) / 80, 0, 3),
            _ => Math.Clamp(SmugglerFame / 25, 0, 3),
        };
        int tier = pts < 5 ? 0 : pts < 9 ? 1 : 2;

        EndingPath = path;
        EndingTier = tier;
        EndingTitle = path == StoryPath.None ? FreeTitles[tier] : PathTitles[((int)path - 1) * 3 + tier];
        string body = (path == StoryPath.None ? FreeEnding(tier) : EndingBody(path, tier))
                      + $"\n\nРепутация торговца: {MerchantRep}, слава контрабандиста: {SmugglerFame}.";
        string money = $"Долг {Goal} золотых закрыт на {Day}-е сутки. Итог: {Progress} золотых (с взносом Грэю), заказов выполнено {ContractsDone}.";
        string grey = MissedPayments == 0
            ? "Грэй пересчитал монеты дважды и промолчал о прошлом."
            : "Грэй пересчитал монеты и припомнил вам просрочку.";
        Finish(true, $"{EndingTitle}\n\n{body}\n\n{grey}\n{money}");
        return new ActionResult(true, EndingTitle);
    }

    private static string EndingBody(StoryPath path, int tier) => (path, tier) switch
    {
        (StoryPath.Honest, 0) => "Вы расплатились с Грэем, и «Лунный Прилив» остался за вами. Без блеска, без тайн, зато с чистой совестью и целым корпусом.",
        (StoryPath.Honest, 1) => "Вы закрыли долг и выкупили корабль с помощью Бориса. Торговцы в портах узнают ваш флаг и охотно дают кредит.",
        (StoryPath.Honest, _) => "Вы не только расплатились, но и выкупили у Грэя долю в верфи. «Лунный Прилив» стал известен честной торговлей, а стража в портах салютует вашему флагу.",
        (StoryPath.Widow, 0) => "Вы расплатились с Грэем и ушли к Элизе. «Вдова» приняла вас, но пока вы скорее гость, чем свой.",
        (StoryPath.Widow, 1) => "Долг закрыт, а «Чёрная Вдова» стала вашим вторым домом. Стража запомнила вас, зато в тёмных портах для вас всегда есть причал.",
        (StoryPath.Widow, _) => "Вы закрыли долг и встали рядом с Элизой. Пираты и контрабандисты называют вас хозяйкой тёмных вод. Слух о Грэе вы припасли на чёрный день.",
        (StoryPath.Deal, 0) => "Вы расплатились и сдали Вере имена. Досье чисто, но подпольные друзья отвернулись, и теперь вы ходите по краю.",
        (StoryPath.Deal, 1) => "Сделка закрыта: долг погашен, а Вера обеспечила вам защиту. Контрабанда в этих водах теперь называется вашим именем с другой стороны.",
        _ => "Вера Кассель назначила вас своим человеком в портах. Вы закрыли долг и получили жетон стражи. Те, кого вы сдали, больше не выходят в море, и вы стали тенью в мундире.",
    };

    // ---------- улучшения корабля ----------
    public string? UpgradeBlocker(Upgrade u)
    {
        UpgradeInfo info = UpgradeList[(int)u];
        if (_upg[(int)u])
        {
            return "Уже установлено";
        }
        if (u == Upgrade.Cannons && Armed == null)
        {
            return "На шлюпе нет орудийной палубы";
        }
        if (Purse < new Gold(info.Price))
        {
            return $"Нужно {info.Price} золота";
        }
        return null;
    }

    public ActionResult BuyUpgrade(Upgrade u)
    {
        if (!CanAct())
        {
            return new ActionResult(false);
        }
        string? why = UpgradeBlocker(u);
        if (why != null)
        {
            return Fail(why);
        }
        UpgradeInfo info = UpgradeList[(int)u];
        Purse -= new Gold(info.Price);
        _upg[(int)u] = true;
        switch (u)
        {
            case Upgrade.Hull:
                HullMax += 30;
                Hull += 30;
                break;
            case Upgrade.Stash:
                StashLevel++;
                break;
        }
        return Done($"верфь: «{info.Name}» установлено за {info.Price}", NoteKind.Good);
    }

    /// <summary>Огневая мощь с учётом улучшений.</summary>
    public int EffectiveFirepower => Armed == null ? 0 : Armed.Firepower + (Has(Upgrade.Cannons) ? CannonBonus : 0);

    /// <summary>Сутки в пути с учётом парусов.</summary>
    /// <summary>Корпус разбит больше чем наполовину: любой переход на сутки дольше.</summary>
    public bool Damaged => Hull * 2 < HullMax;

    public int TravelDays(int from, int to)
    {
        int d = DaysBetween(from, to);
        if (d == 0)
            return 0;
        if (d >= 3 && Has(Upgrade.Sails))
            d--;
        return Damaged ? d + 1 : d;
    }
}
