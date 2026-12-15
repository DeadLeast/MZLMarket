# MZLMarket

By **mzlka** · [Telegram](https://t.me/mzlka) · [Support / Донат](https://dalink.to/mazilka)

[English](#english) | [Русский](#русский)

---

## English

An [ArchiSteamFarm](https://github.com/JustArchiNET/ArchiSteamFarm) plugin that sells trading cards, foil cards, profile backgrounds and other items on the Steam Community Market with a single command, priced relative to the current lowest listing.

> **Status: early pre-release.** Please read [Known limitations](#known-limitations) before using it on an account you care about, and always start with `dry`.

### Features

- `sell` command with item types: `cards`, `foil`, `bg`, `all`
- Price modes: below / above / equal to the lowest listing, in kopecks (cents) or percent, or a fixed price
- Exact fee calculation (Steam fee + game fee with the minimum fee), so "1 kopeck below the lowest listing" really is 1 kopeck below, including the new minimum fees of 2025-2026
- `dry` mode: shows what would be listed and at what price, sells nothing
- If the bot has ASF 2FA, only market listings are confirmed automatically (never trades). Otherwise the plugin tells you to confirm the listings manually in the Steam app
- Works with several bots at once (bot names like in other ASF commands)

### Installation

1. Download `MZLMarket.zip` from the [Releases](../../releases) page.
2. Put `MZLMarket.dll` into the `plugins` folder of ASF.
3. Restart ASF. A banner with the plugin version appears a few seconds after start.

### Commands

```
sell [bot] <type> [price] [dry]
MHELP (or MH)  - show help
```

| Type    | What is sold                               |
|---------|--------------------------------------------|
| `cards` | trading cards                              |
| `foil`  | foil trading cards                         |
| `bg`    | profile backgrounds                        |
| `all`   | every tradable and marketable item         |

| Price   | Meaning                                                   |
|---------|-----------------------------------------------------------|
| `-N`    | N cents (kopecks) below the lowest listing, e.g. `-1`, `-5` |
| `+N`    | N cents (kopecks) above the lowest listing                |
| `-N%`   | N percent below the lowest listing, e.g. `-10%`           |
| `0`     | same as the lowest listing                                |
| `5.50`  | fixed price, as shown on the market                       |

The default price is `-1`. If `bot` is omitted, the bot that received the command is used.

Examples:

```
sell cards
sell MyBot cards -5
sell MyBot foil -10%
sell MyBot all 5.50 dry
```

Requires at least Master access to the bot.

### How the price is calculated

1. The plugin asks Steam for the lowest listing price (what the buyer pays) in the bot's wallet currency.
2. The target price is computed from your offset (or the fixed price) and cannot go below the market minimum; if the lowest listing is already at the minimum, the item is listed at the same price.
3. The plugin finds the largest amount you receive for which the buyer pays no more than the target, using Steam's fee rules, and lists the item with that amount.

### Known limitations

- **Currencies.** The minimum fee is verified only for Russian rubles (0.83 RUB, December 2026). For other currencies a minimum fee of 1 cent is assumed, which may be inaccurate. Always run `dry` first and compare with the Steam sell dialog. Reports for other currencies are welcome.
- **Instant selling** (selling into the highest buy order) is not implemented yet.
- **Steam rate limits** price requests. The plugin spaces them out, caches prices for 10 minutes and, if Steam answers "too many requests", waits and then stops with a message. Large inventories take time.
- **Confirmations.** Automatic confirmation works only if the bot has ASF 2FA. Otherwise confirm in the Steam app right after listing: prices move, and a stale listing may sell below the market.
- **Language.** Most runtime messages are in Russian for now.
- **Compatibility.** Tested with ASF V7.0.0.12 on .NET 11, Windows x64. Plugins are compiled against a specific ASF version; if you get `MissingMethodException`, your ASF version most likely differs, please open an issue with your version.

### Disclaimer

Listing items on the market cannot be undone and the plugin is provided as is, use it at your own risk. This project is not affiliated with Valve or ArchiSteamFarm.

### Roadmap

- instant sell
- English messages
- fee detection from Steam for any currency
- listing management (show, cancel, reprice)
- price floor
- auto-sell after farming

### License

Apache License 2.0, see [LICENSE.txt](LICENSE.txt).

### Support

Telegram: https://t.me/mzlka  
Support the project: https://dalink.to/mazilka

---

## Русский

Плагин для [ArchiSteamFarm](https://github.com/JustArchiNET/ArchiSteamFarm): продаёт карточки, металлические карточки, фоны профиля и другие предметы на торговой площадке Steam одной командой, с ценой относительно текущей минимальной.

> **Статус: ранний пре-релиз.** Прочитай [Известные ограничения](#известные-ограничения) до использования на важном аккаунте и всегда начинай с `dry`.

### Возможности

- команда `sell` с типами предметов: `cards`, `foil`, `bg`, `all`
- цена: ниже, выше или вровень с минимальным лотом (в копейках или процентах) либо фиксированная
- точный расчёт комиссий (комиссия Steam и игры с минимальной комиссией), так что «на 1 копейку ниже» действительно на 1 копейку ниже, с учётом новых минимальных комиссий 2025-2026
- режим `dry`: показывает, что и по какой цене было бы выставлено, ничего не продаёт
- если у бота подключён 2FA в ASF, автоматически подтверждаются только лоты маркета (обмены никогда). Иначе плагин попросит подтвердить лоты вручную в приложении Steam
- работает с несколькими ботами сразу (имена ботов как в других командах ASF)

### Установка

1. Скачай `MZLMarket.zip` на странице [Releases](../../releases).
2. Положи `MZLMarket.dll` в папку `plugins` у ASF.
3. Перезапусти ASF. Через несколько секунд после старта появится блок с версией плагина.

### Команды

```
sell [бот] <тип> [цена] [dry]
MHELP (или MH)  - справка
```

| Тип     | Что продаётся                                      |
|---------|----------------------------------------------------|
| `cards` | карточки                                           |
| `foil`  | металлические карточки                                 |
| `bg`    | фоны профиля                                       |
| `all`   | все предметы, которые можно обменять и продать     |

| Цена    | Значение                                                   |
|---------|------------------------------------------------------------|
| `-N`    | на N копеек ниже минимального лота, например `-1`, `-5`    |
| `+N`    | на N копеек выше минимального лота                         |
| `-N%`   | на N процентов ниже минимального лота, например `-10%`     |
| `0`     | вровень с минимальным лотом                                |
| `5.50`  | фиксированная цена, как она видна на площадке              |

Цена по умолчанию `-1`. Если бот не указан, берётся тот, кому пришла команда.

Примеры:

```
sell cards
sell MyBot cards -5
sell MyBot foil -10%
sell MyBot all 5.50 dry
```

Нужен доступ Master к боту.

### Как считается цена

1. Плагин спрашивает у Steam минимальную цену лота (сколько платит покупатель) в валюте кошелька бота.
2. Из неё и твоего отступа (или фиксированной цены) получается целевая цена; ниже минимума площадки она не опускается, а если минимальный лот уже на минимуме, предмет выставляется по той же цене.
3. Плагин подбирает наибольшую сумму «на руки», при которой покупатель заплатит не больше целевой цены, по правилам комиссий Steam, и выставляет предмет с этой суммой.

### Известные ограничения

- **Валюты.** Минимальная комиссия проверена только для российских рублей (0,83 ₽, декабрь 2026). Для других валют берётся минимум 1 цент, что может быть неточным. Всегда запускай `dry` и сверяй с окном продажи в Steam. Отчёты по другим валютам приветствуются.
- **Моментальная продажа** (в самую высокую заявку на покупку) пока не реализована.
- **Лимиты Steam** на запросы цен. Плагин делает паузы, кэширует цены на 10 минут, а при ответе «слишком много запросов» ждёт и затем останавливается с сообщением. Большие инвентари продаются небыстро.
- **Подтверждения.** Автоподтверждение работает только если у бота есть 2FA в ASF. Иначе подтверждай в приложении Steam сразу после выставления: цены меняются, и залежавшийся лот может продаться ниже рынка.
- **Язык.** Большинство сообщений пока на русском.
- **Совместимость.** Проверено на ASF V7.0.0.12, .NET 11, Windows x64. Плагины собираются под конкретную версию ASF; если видишь `MissingMethodException`, скорее всего, версия ASF другая, открой issue и укажи её.

### Отказ от ответственности

Выставление предметов на площадку нельзя отменить задним числом, плагин поставляется как есть, используй на свой риск. Проект не связан с Valve и ArchiSteamFarm.

### Планы

- моментальная продажа
- сообщения на английском
- определение комиссий у Steam для любой валюты
- управление лотами (показать, снять, переоценить)
- нижний порог цены
- автопродажа после фарма

### Лицензия

Apache License 2.0, см. [LICENSE.txt](LICENSE.txt).

### Поддержка

Telegram: https://t.me/mzlka  
Поддержать проект: https://dalink.to/mazilka
