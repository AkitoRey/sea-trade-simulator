using Godot;
using SeaTradeSimulator;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SeaTrade;

public enum BuildingKind { Market, Shipyard, Bar, Store, Office }

/// <summary>Внешность персонажа: рисуется кодом в Portrait.</summary>
/// <remarks>HairStyle: 0 лысый, 1 короткие, 2 длинные. Hat: 0 нет, 1 треуголка, 2 кепка, 3 платок.
/// Accessory: 0 нет, 1 повязка на глазу, 2 фартук, 3 очки, 4 шрам.</remarks>
public sealed record NpcLook(Color Skin, Color Hair, Color Coat, int HairStyle, int Hat, int Accessory, bool Beard);

public sealed class DChoice
{
    public string Text = "";
    public string Next;     // id следующей реплики
    public string Action;   // "close", "rumor" или команда для города ("shop")
}

public sealed class DNode
{
    public string Text = "";
    public List<DChoice> Choices = new();
}

public sealed class Npc
{
    public BuildingKind Kind;
    public string Name = "";
    public string Role = "";
    public NpcLook Look;
    /// <summary>Номер в GameEngine.KeyNpcs или -1 для обычного жителя.</summary>
    public int Key = -1;
    /// <summary>Вера Кассель, капитан стражи Штормграда.</summary>
    public bool Vera;
}

/// <summary>Здания и жители каждого города. Все имена вымышленные.</summary>
public static class TownData
{
    public static readonly string[] Taglines =
    {
        "Над Лунной Гаванью всегда висит бледная луна, а в кассах местных контор висит тишина.",
        "В Штормграде стража стоит под каждым фонарём, так что шёлк лучше не светить.",
        "На Янтарном Мысу тёплый ветер и янтарные бусы на каждом прилавке. Цены, правда, кусаются.",
        "В Железном Утёсе ветер солёный, а характер у людей железный. Шутки здесь не в почёте.",
        "Тихая Бухта мелководна и спокойна. Здесь никто не спрашивает, что у тебя в трюме.",
        "Говорят, туман Призрачного Рейда шепчет чужие имена. Лучше не отвечать.",
    };

    private static readonly string[] BarNames =
    {
        "Солёный якорь", "Три кита", "Торговая галерея", "Задний двор склада", "Рыбацкая таверна", "Подвальная лавка",
    };

    private static readonly string[] SkinHex = { "f1c9a5", "e0a97f", "c98e63", "a86b45", "7a4a2d" };
    private static readonly string[] HairHex = { "2b1a10", "5a3a20", "a8581e", "d8b45a", "8a8a8a", "d0d0d0" };
    private static readonly string[] CoatHex = { "9a3d3d", "3d6286", "6a4126", "55763f", "40405a" };

    // порт -> здание -> (имя, роль, кожа, волосы, причёска, шляпа, аксессуар, борода)
    private static readonly (string Name, string Role, int Skin, int Hair, int Style, int Hat, int Acc, bool Beard)[][] Table =
    {
        new[]
        {
            ("Мирна Солт", "торговка", 1, 1, 2, 0, 0, false),
            ("Гундар Молот", "мастер верфи", 2, 4, 0, 2, 2, true),
            ("Борис «Крюк» Марен", "контрабандист", 2, 1, 1, 2, 1, true),
            ("Тётушка Бетти", "хозяйка лавки", 1, 5, 1, 3, 2, false),
            ("Эдмунд Перо", "клерк", 0, 0, 1, 0, 3, false),
        },
        new[]
        {
            ("Харальд Бочкин", "торговец", 2, 1, 1, 1, 0, true),
            ("Эльза Киль", "мастерица верфи", 1, 3, 2, 0, 2, false),
            ("Кривой Тео", "бармен", 3, 0, 0, 0, 1, true),
            ("Ной Сухарь", "лавочник", 2, 4, 0, 2, 2, false),
            ("Вера Кассель", "капитан стражи", 1, 2, 1, 1, 4, false),
        },
        new[]
        {
            ("Лиара Вейн", "торговка", 3, 2, 2, 3, 0, false),
            ("Брок Железнобокий", "мастер верфи", 4, 0, 0, 0, 4, true),
            ("Изабелла Вейн", "торговка редкостями", 0, 3, 2, 0, 0, false),
            ("Фрида Квашня", "лавочница", 3, 1, 1, 3, 2, false),
            ("Нотариус Ферн", "нотариус", 1, 3, 1, 0, 3, false),
        },
        new[]
        {
            ("Томас Лукавый", "торговец", 1, 0, 1, 2, 0, false),
            ("Ханна Верёвка", "мастерица верфи", 2, 0, 2, 3, 2, false),
            ("Грегор Шталь", "оружейный барыга", 3, 4, 0, 0, 4, true),
            ("Дедушка Моро", "лавочник", 0, 5, 0, 2, 0, true),
            ("Мистер Грейвс", "клерк", 2, 1, 1, 0, 3, true),
        },
        new[]
        {
            ("Орса Медник", "торговка", 4, 0, 2, 3, 0, false),
            ("Лукас Мачта", "мастер верфи", 3, 3, 1, 2, 0, false),
            ("Элиза Морн", "связная пиратов", 1, 0, 2, 1, 1, false),
            ("Роза Мука", "лавочница", 2, 3, 1, 3, 2, false),
            ("Госпожа Ларк", "клерк", 0, 4, 1, 0, 3, false),
        },
        new[]
        {
            ("Пьер Фонтейн", "торговец", 0, 5, 1, 1, 0, true),
            ("Седрик Смола", "мастер верфи", 1, 4, 0, 2, 1, true),
            ("Старик Соломон", "торговец реликвиями", 0, 5, 0, 1, 3, true),
            ("Яго Тушёнка", "лавочник", 4, 1, 1, 0, 2, false),
            ("Оскар Тень", "писарь", 0, 5, 0, 0, 3, false),
        },
    };

    private static readonly Npc[][] Cache = new Npc[6][];

    public static string BuildingName(BuildingKind kind, int port) => kind switch
    {
        BuildingKind.Market => "Рынок",
        BuildingKind.Shipyard => "Верфь",
        BuildingKind.Bar => port is 2 or 3 or 5 ? BarNames[port] : $"Бар «{BarNames[port]}»",
        BuildingKind.Store => "Лавка провианта",
        _ => "Порт-контора",
    };

    public static string ShortName(BuildingKind kind) => kind switch
    {
        BuildingKind.Market => "Рынок",
        BuildingKind.Shipyard => "Верфь",
        BuildingKind.Bar => "Бар",
        BuildingKind.Store => "Лавка",
        _ => "Контора",
    };

    public static Npc[] For(int port) => Cache[port] ??= Make(port);

    private static Npc[] Make(int port)
    {
        var list = new Npc[5];
        for (int k = 0; k < 5; k++)
        {
            var t = Table[port][k];
            Color coat = Color.FromHtml(CoatHex[k]).Lightened(0.04f * (port % 3));
            list[k] = new Npc
            {
                Kind = (BuildingKind)k,
                Name = t.Name,
                Role = t.Role,
                Look = new NpcLook(Color.FromHtml(SkinHex[t.Skin]), Color.FromHtml(HairHex[t.Hair]), coat, t.Style, t.Hat, t.Acc, t.Beard),
            };
            if (k == (int)BuildingKind.Bar) list[k].Key = GameEngine.NpcAtPort(port);
            if (port == 1 && k == (int)BuildingKind.Office) list[k].Vera = true;
        }
        return list;
    }
}

/// <summary>Реплики персонажей. Тексты собираются при каждом разговоре, поэтому зависят от состояния игры.</summary>
public static class Dialogues
{
    private static readonly string[][] Greetings =
    {
        new[]
        {
            "Подходи, капитан! У меня на прилавке всё, кроме совести. Её давно разобрали.",
            "О, новый клиент! Или старый, но с новым кошельком?",
            "Торговля дело тонкое. Присматривайся, не стесняйся.",
        },
        new[]
        {
            "Корпус скрипит? Паруса рвутся? Значит, ты пришёл по адресу.",
            "Хорошая посудина. Пока ещё хорошая.",
            "Молоток у меня тяжёлый, а цены лёгкие. Ну… относительно.",
        },
        new[]
        {
            "Присаживайся. Здесь пьют, слушают и ничего не запоминают.",
            "Кружку? Или новости? Новости дороже.",
            "Ага, свежий капитан. Давненько таких не видели.",
        },
        new[]
        {
            "Сухари, солонина, вода. Всё, чтобы команда не взбунтовалась от голода.",
            "Заходи, милый, накормим! Только не в долг.",
            "Провизия свежая. Ну… не вся, но почти.",
        },
        new[]
        {
            "Контора слушает. Печать у нас одна, терпение на исходе.",
            "Документы, сборы, заявки. Не всё бесплатно.",
            "Присаживайтесь. Или стойте, но тихо.",
        },
    };

    private static readonly string[] CommonRumors =
    {
        "Говорят, у берегов Южных Земель видели чёрный бриг без флага.",
        "Капитан стражи Штормграда Вера Кассель знает в лицо каждого контрабандиста. Или делает вид.",
        "Старик Грэй вчера пересчитывал чужие долги. Говорят, ваш он помнит до последней монеты.",
        "В шторм лучше идти по ветру. Или в обход. Или не идти вовсе.",
        "Тихая Бухта мелковата для больших судов. Галеон там сядет на мель, а за ним сядет и капитан.",
        "Видели смерч у берегов. Ни одна лодка оттуда не возвращалась. Ну, одна вернулась, но без паруса.",
        "Киты в этих водах добрые, дельфины тоже. А вот рыбаки не очень.",
        "Шёлк в Призрачном Рейде стоит вдвое дороже, но он там запрещён. Попадёшься, придётся договариваться.",
        "Пиратам можно заплатить золотом или отдать груз. Жизнь дороже.",
        "Самый дорогой груз тот, о котором никто не знает.",
    };

    private static readonly string[] BarRumors =
    {
        "Один тип в углу уже третий вечер считает чужие корабли. Не нравится он мне.",
        "Слышал, в Штормграде стража нашла двойное дно в бочке с мукой. Мука была обычная. Дно нет.",
        "Если тебя ищет стража, не прячься в бочку с ромом. Они там смотрят в первую очередь.",
        "Хозяин верфи в Лунной Гавани долгов не прощает. У опоздавших почему-то сами собой ломаются борта.",
    };

    private static DNode N(string text, params DChoice[] choices)
    {
        var node = new DNode { Text = text };
        node.Choices.AddRange(choices);
        return node;
    }

    private static DChoice Go(string text, string next) => new() { Text = text, Next = next };
    private static DChoice Act(string text, string action) => new() { Text = text, Action = action };

    public static string[] RumorsFor(Npc npc, GameEngine game)
    {
        var list = new List<string>(CommonRumors);
        if (npc.Kind == BuildingKind.Bar) list.AddRange(BarRumors);
        // настоящие слухи о ближайших событиях мира: они правдивы, поэтому звучат втрое чаще
        foreach (WorldEvent e in game.Events)
        {
            for (int k = 0; k < 3; k++) list.Add(e.Rumor);
        }
        return list.ToArray();
    }

    public static Dictionary<string, DNode> Build(Npc npc, int port, GameEngine game)
    {
        var nodes = new Dictionary<string, DNode>();
        bool banned = GameEngine.BannedGoods(port).Count > 0;
        string banList = Gui.BanList(port);
        string greeting = Greetings[(int)npc.Kind][(port + (int)npc.Kind) % 3];

        nodes["about"] = N(
            TownData.Taglines[port] + (banned
                ? $" Стража здесь строгая: под запретом {banList}."
                : " Здесь ничего не запрещено, но и афишировать особо не стоит."),
            Go("Другой вопрос", "start"));

        var tail = new[] { Act("Что слышно?", "rumor"), Go("Расскажи о городе", "about"), Act("До свидания", "close") };

        switch (npc.Kind)
        {
            case BuildingKind.Market:
            {
                nodes["start"] = N(greeting,
                    Act("Показать товары", "shop"), Go("Что здесь выгодно?", "prices"), Go("Что здесь запрещено?", "silk"), Go("Почему цены меняются?", "why"), tail[0], tail[1], tail[2]);
                nodes["prices"] = N(PriceAdvice(game, port), Go("Понятно", "start"));
                nodes["why"] = N(
                    "В каждом порту свои цены: где товар делают, там дёшево, где не хватает, там дорого. " +
                    "Каждый день они чуть гуляют. Скупишь много, подорожает, завалишь рынок, подешевеет, потом понемногу вернётся. " +
                    "А ещё слухи в барах: война, неурожай или праздник меняют цены на несколько дней.",
                    Go("Понятно", "start"));
                nodes["silk"] = N(banned
                    ? $"Тише ты! У нас открыто не продают: {banList}. Но если привёз, купят из-под полы, и заплатят хорошо. Спрячь в тайник, трюм стража смотрит первым."
                    : "У нас можно всё. Зато в других портах есть запреты: там запрещённое стоит в разы дороже. Только таможню обходи стороной или умей договариваться.",
                    Go("Понятно", "start"));
                break;
            }
            case BuildingKind.Shipyard:
            {
                nodes["start"] = N(greeting,
                    Act("Ремонт и боезапас", "shop"), Go("Что с моим кораблём?", "ship"), Go("А улучшения есть?", "upgrades"), tail[0], tail[1], tail[2]);
                double ratio = game.HullMax > 0 ? (double)game.Hull / game.HullMax : 1;
                string verdict = ratio >= 0.9 ? "Красавец! Хоть на выставку."
                    : ratio >= 0.5 ? "Потрёпан, но ещё держится."
                    : "Это не корабль, это решето. Чини, пока не пошёл ко дну.";
                nodes["ship"] = N($"«{game.Ship.Name}»: корпус {game.Hull} из {game.HullMax}. {verdict}", Go("Понятно", "start"));
                nodes["upgrades"] = N(
                    "Есть что показать. Усиленный корпус: плюс тридцать к прочности. Улучшенные паруса: дальние переходы короче на сутки, и от пиратов проще уйти. Тайник побольше: стража ищет хуже. И пара лишних пушек, если корабль вооружён. Каждое ставлю один раз, зато на совесть.",
                    Act("Смотреть улучшения", "shop"), Go("Понятно", "start"));
                break;
            }
            case BuildingKind.Store:
            {
                nodes["start"] = N(greeting,
                    Act("Закупить провизию", "shop"), Go("Сколько брать?", "food"), tail[0], tail[1], tail[2]);
                nodes["food"] = N(
                    "Одна мера провизии уходит за каждые сутки в море. Бери с запасом: если шторм задержит, а еды не хватит, дальше не уплывёшь.",
                    Go("Понятно", "start"));
                break;
            }
            case BuildingKind.Bar when npc.Key >= 0:
            {
                BuildKeyNpc(nodes, npc.Key, game, tail);
                break;
            }
            case BuildingKind.Bar:
            {
                nodes["start"] = N(greeting,
                    Go("Налей кружку", "drink"), Go("Кто сидит в углу?", "corner"), tail[0], tail[1], tail[2]);
                nodes["drink"] = N(
                    "Ставит перед тобой кружку. «Первая за счёт заведения. Вторая за счёт того, кто не заметил, как ты её взял». Ром тёплый и крепкий.",
                    Go("Другой вопрос", "start"));
                nodes["corner"] = N(
                    "В углу сидит человек в капюшоне. Он поднимает глаза, смотрит на твой корабль в окне и качает головой. «Не здесь, капитан. В Штормграде стены слушают. Найди Бориса «Крюка» в «Солёном якоре», в Лунной Гавани. Скажи, что от меня. Хотя нет, не говори».",
                    Go("Понятно", "start"));
                break;
            }
            case BuildingKind.Office when npc.Vera:
            {
                BuildVera(nodes, game, tail);
                break;
            }
            default:
            {
                nodes["start"] = N(greeting,
                    Go("Что это за контора?", "company"), Act("Есть заказы?", "board"),
                    Go($"Подмазать стражу ({GameEngine.GuardsBribePrice} золота)", "calm"), tail[0], tail[1], tail[2]);
                nodes["calm"] = N(
                    "Клерк понижает голос. «Стражу можно уговорить забыть ваше лицо. Дорого, зато надёжно. Решайтесь».",
                    Act("Дать денег", "calm"), Go("Не сейчас", "start"));
                nodes["company"] = N(
                    $"Торговая компания «Лунный Прилив»? Это же ваша компания. Она должна старику Грэю {game.Goal} золотых за корабль. Срок {GameEngine.MaxDay} суток, потом корабль уйдёт с молотка. Собрано {game.Progress}, осталось {Math.Max(0, game.Goal - game.Progress)}. Расплатиться нужно здесь, в Порт-конторе Лунной Гавани. Работайте, капитан.",
                    Go("Понятно", "start"));
                if (port == 0)
                {
                    var st = nodes["start"].Choices;
                    int at = st.Count - 3;
                    nodes["grey"] = N(game.Chapter switch
                    {
                        1 => "Старик Грэй? Хозяин верфи, любит тишину и точные суммы. Лично он сюда не ходит, платежи принимаю я.",
                        2 => "Грэй считает каждый взнос. Опоздаете раз, придут его люди. Опоздаете дважды, прощайтесь с кораблём.",
                        _ => "Грэй в последние дни сам не свой. Говорят, ему рассказали, что вы знаете лишнее. Закрывайте долг и не задерживайтесь.",
                    }, Go("Понятно", "start"));
                    st.Insert(at, Go("Что слышно про Грэя?", "grey"));
                    if (game.HasInstallment)
                    {
                        st.Insert(at, Act($"Внести взнос Грэю ({game.NextPayment} до {game.NextPaymentDay}-х суток)", "interim"));
                    }
                    if (game.GoalReached)
                    {
                        st.Insert(at, Act($"Расплатиться с Грэем полностью ({game.Progress} из {game.Goal})", "settle"));
                    }
                }
                break;
            }
        }
        return nodes;
    }

    private static readonly string[][] KeyGreet =
    {
        new[] { "Эй, салага. Хочешь подзаработать — говори тише. Хочешь выпить — говори громче.", "А, капитан! Садись. Для тебя у меня есть дела покрупнее." },
        new[] { "Присаживайтесь. Я не торгую запрещённым. Я торгую редкостями, которые иногда оказываются запрещёнными.", "Рада вас видеть. Для вас у меня найдутся дела поприличнее." },
        new[] { "Чего надо? Если не порох, не трать моё время.", "Ага, живой. Хорошо. Мёртвые не платят." },
        new[] { "Тише, тише… Входи. Реликвии любят тишину и людей без лишних вопросов.", "А, ты вернулся. Вещи помнят тех, кто о них заботится." },
        new[] { "Ты новенький. Смотришь, будто купить хочешь. Я не продаюсь, я передаю.", "О, ты ещё жив. Приятно удивлена." },
    };

    private static readonly string[] KeyWho =
    {
        "Бывший моряк. Руку потерял, когда таможня решила, что мои бочки слишком тяжёлые для рома. С тех пор вожу то, что тяжелее закона. Слово держу. А за чужое невыполненное спрашиваю.",
        "Янтарный Мыс считает меня благотворительницей. Я не спорю. Мои клиенты платят за аккуратность и молчание. Вы, надеюсь, умеете и то и другое.",
        "Снабженец. Двадцать лет кормил армию порохом, потом армия кормила меня обещаниями. Теперь я сам себе армия, и платят вперёд.",
        "Я знаю историю каждой вещи в этом подвале. Некоторые истории лучше не рассказывать. Некоторые не успеваешь дослушать до конца.",
        "Я говорю с теми, кого боятся. «Чёрная Вдова» платит вовремя и любит, когда ей не врут. Не строй из себя честнее, чем ты есть.",
    };

    private static readonly string[] KeyGossip =
    {
        "Грэй? Старый скряга с хорошей памятью на чужие долги. А Вера Кассель в Штормграде запомнила моё лицо. Если она запомнит и твоё, шёлк туда не вози.",
        "Стража берёт там, где ей выгодно. Остальное вопрос терпения. Грэй когда-то брал у меня янтарь. Расплачивался обещаниями.",
        "Элиза? Девчонка с «Вдовой» за спиной. Дружишь с ней, и я тебе порох по хорошей цене не продам. Не личное, бизнес.",
        "Вера Кассель? Умная женщина. Ей нужны имена, а не золото. А Грэй… Грэй сам когда-то носил в мой подвал то, о чём теперь молчит.",
        "Грегор прячет порох от моих друзей. Пусть. Грэй должен «Вдове» больше, чем тебе кажется.",
    };

    private static void BuildKeyNpc(Dictionary<string, DNode> nodes, int key, GameEngine game, DChoice[] tail)
    {
        int trust = game.Trust(key);
        string greeting = KeyGreet[key][trust >= 40 ? 1 : 0];
        var start = N(greeting, Act("Есть тихие заказы?", "deals"), Go("Кто ты такой?", "who"), Go("Что слышно про Грэя и стражу?", "gossip"), Go("Как мы с тобой, по-честному?", "trust"));
        if (trust >= 80) start.Choices.Add(Go("Расскажи то, что другим не говоришь", "secret"));
        if (key == 0 && game.Chapter >= 2)
        {
            nodes["greyhist"] = N("Борис мнётся, потом машет рукой. «Грэй возил контрабанду через мой бар. Выкупил верфь на чужие деньги. Теперь он сама добропорядочность, а ты ему должен. Рассказывай кому хочешь».", Go("Вот оно что", "start"));
            start.Choices.Add(Go("Правда, что Грэй раньше возил контрабанду?", "greyhist"));
        }
        if (key == 4 && game.Chapter >= 2)
        {
            nodes["widow2"] = N("Элиза прищуривается. «Чёрная Вдова» не режет всех подряд. Она берёт тех, кто полезен. Приходи с нужным доверием, и разговор будет другой».", Go("Понятно", "start"));
            start.Choices.Add(Go("Расскажи про «Чёрную Вдову»", "widow2"));
        }
        if (game.Chapter >= 3)
        {
            if (key == 0) AddOffer(nodes, start, game, StoryPath.Honest, "pledge_honest",
                "«Выкупи корабль у Грэя по-честному. Я помогу с бумагами и людьми. Деньги тебе остаются, а совесть чистая. Или почти».");
            else if (key == 4) AddOffer(nodes, start, game, StoryPath.Widow, "pledge_widow",
                "«Пора решить, капитан. «Вдова» берёт тебя в команду. Грэй получит своё, а ты станешь своим среди тех, кого боятся. Назад пути не будет».");
        }
        start.Choices.Add(tail[0]);
        start.Choices.Add(tail[1]);
        start.Choices.Add(tail[2]);
        nodes["start"] = start;
        nodes["who"] = N(KeyWho[key], Go("Понятно", "start"));
        nodes["gossip"] = N(KeyGossip[key], Go("Понятно", "start"));
        nodes["secret"] = N("Он оглядывается и понижает голос. «" + GameEngine.Secret(key) + "»", Go("Спасибо", "start"));
        string remark = trust >= 100 ? "Я доверяю тебе, как себе. Может, больше, чем себе."
            : trust >= 80 ? "Ты свой. Почти. Для остального нужна ещё пара дел."
            : trust >= 60 ? "Для тебя у меня есть кое-что по знакомству. Редкие товары отдам дешевле."
            : trust >= 40 ? "Ты показал себя. Дела пойдут крупнее."
            : trust >= 20 ? "Ты не подвёл. Кое-что особое для тебя найдётся."
            : "Пока ты для меня никто. Сделай пару дел, тогда поговорим.";
        string rival = key == 4 && game.GregorCold ? " И да, Грегор из-за нашей дружбы на тебя дуется." : "";
        nodes["trust"] = N($"Доверие: {trust} из 100. {remark}{rival}", Go("Понятно", "start"));
    }

    private static void AddOffer(Dictionary<string, DNode> nodes, DNode start, GameEngine game, StoryPath path, string action, string text)
    {
        PathInfo info = game.PathOptions().First(p => p.Path == path);
        var choices = new List<DChoice>();
        string tail = "";
        if (game.Pledge == path) tail = "\n\n(Вы уже приняли это предложение.)";
        else if (game.Pledge != StoryPath.None) tail = "\n\n(Вы уже выбрали другой путь.)";
        else if (!info.Available) tail = $"\n\n({info.Why})";
        else choices.Add(Act("Принять предложение", action));
        choices.Add(Go("Мне надо подумать", "start"));
        nodes["offer"] = N(text + tail, choices.ToArray());
        start.Choices.Add(Go($"Предложение: {info.Name}", "offer"));
    }

    private static void BuildVera(Dictionary<string, DNode> nodes, GameEngine game, DChoice[] tail)
    {
        int s = game.Suspicion;
        string greeting = s >= 60 ? "Капитан. Я вас ждала. Присаживайтесь, разговор будет долгий."
            : s >= 25 ? "А, это вы. Ваш корабль я видела в порту чаще, чем мне нравится."
            : "Порт-контора Штормграда. Если вы торгуете честно, вам здесь бояться нечего.";
        nodes["start"] = N(greeting,
            Go("Что это за контора?", "company"), Act("Есть заказы?", "board"), Go("Что вы обо мне знаете?", "know"), Go("Говорят, стражу можно уговорить", "bribe"),
            tail[0], tail[1], tail[2]);
        nodes["company"] = N(
            $"Контора как контора. Только стража здесь подчиняется мне, а не клерку. Долг «Лунного Прилива» Грэю в {game.Goal} золотых известен всем. И то, как капитаны его гасят, тоже.",
            Go("Понятно", "start"));
        nodes["know"] = N(s >= 60
                ? $"Подозрение: {s} из 100. Про вас я знаю больше, чем вы думаете. Я знаю, где вы были, и догадываюсь, что везли. Приходите с именами, и мы договоримся."
                : s >= 25
                    ? $"Подозрение: {s} из 100. Пока только слухи. Но слухи у меня копятся, и обыск в моём порту вам обойдётся недёшево."
                    : $"Подозрение: {s} из 100. Для меня вы пока чистый лист. Не портите его.",
            Go("Понятно", "start"));
        if (game.Chapter >= 2)
        {
            nodes["widow"] = N("Вера постукивает пальцами по столу. «Чёрная Вдова» выходит из тумана и уходит в туман. Мне нужен тот, кто знает, где она бросает якорь. Слухи слухами, а имена имена».", Go("Понятно", "start"));
            nodes["start"].Choices.Insert(nodes["start"].Choices.Count - 3, Go("Что вы знаете о «Чёрной Вдове»?", "widow"));
        }
        if (game.Chapter >= 3)
        {
            AddOffer(nodes, nodes["start"], game, StoryPath.Deal, "pledge_deal",
                "«Давайте без игр, капитан. Вы вращались среди этих людей и многое знаете. Дайте имена, и ваше досье станет чистым, а подозрение испарится. Но они вам этого не простят».");
            var c = nodes["start"].Choices; var last = c[^1]; c.RemoveAt(c.Count - 1); c.Insert(c.Count - 3, last);
        }
        nodes["bribe"] = N("Стражу? Здесь не пытайтесь. Мои люди не берут. Те, кто брал, давно служат в других портах. Вот имена контрабандистов, это другое дело. Но вы же не из таких?",
            Go("Не из таких", "start"));
    }

    private static string PriceAdvice(GameEngine game, int port)
    {
        double[] mod = game.Ports[port].Mod;
        int cheap = 0, dear = 0;
        for (int g = 1; g < GameEngine.GoodsCount; g++)
        {
            if (mod[g] < mod[cheap]) cheap = g;
            if (mod[g] > mod[dear]) dear = g;
        }
        string a = GameEngine.Goods[cheap].Name.ToLower();
        string b = GameEngine.Goods[dear].Name.ToLower();
        return $"Дёшево у нас сейчас: {a}. Бери и вези туда, где цена выше. А вот за {b} здесь дают хорошо: если привёз, самое время продавать.";
    }
}
