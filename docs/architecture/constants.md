# Константы проекта

Единое место общих значений MARS — проект `MARS.Shared.Constants`
(`src/MARS.Shared/MARS.Shared.Constants/MARS.Shared.Constants.csproj`, корневое
пространство имён `MARS.Shared.Constants`), файл `.constants` в корне репозитория
и runtime-переопределения из Admin. Документ описывает все три слоя и то, как
значение из них доходит до потребителя без перезапуска сервиса.

## Правило

1. Все `public` и `internal` объявления `const` из `src` обязаны жить в
   `MARS.Shared.Constants`.
2. Приватные (`private`) и локальные (`const` внутри метода) константы остаются
   в своём типе.
3. `static readonly` переносится в `MARS.Shared.Constants` только если это
   общее неизменяемое значение (например, `TimeSpan`, массивы, строки,
   `TimeSpan`-лимиты). Метрики, кэши, `Regex`, коллекции и `JsonSerializerOptions`
   остаются в типах, которые ими владеют.
4. `MARS.Shared.Constants` не ссылается на другие проекты репозитория и не
   содержит бизнес-логики. Допустимы только пакеты, типы которых нужны самим
   константам (например, `Serilog` для `LogEventLevel`).
5. Любая сборка репозитория автоматически получает ссылку на
   `MARS.Shared.Constants` через `Directory.Build.props`; отдельная
   `ProjectReference` в каждом `.csproj` не нужна.
6. В Docker-образах все `.csproj` (включая `MARS.Shared.Constants`) копируются
   до общего `dotnet restore`, а каталог `src/MARS.Shared/` — до стадии
   `shared`; см. [Сборка Docker-образов](../development/docker-build.md).

Настраиваемые значения (адреса, идентификаторы, лимиты, интервалы, флаги)
не являются `const`: они живут в `.constants` под `UPPER_SNAKE`-ключом и
читаются через конфигурацию. В коде остаётся только строка ключа или имя
свойства options.

## Файл `.constants`

Значения, одинаковые для обоих стендов, живут в корневом `.constants`
(`KEY=VALUE`, `UPPER_SNAKE`). Это не секреты: секреты и различающиеся между
средами переменные остаются в `.env.development.example` /
`.env.production.example`.

Перед каждым ключом обязательны ровно две строки комментария:

```text
# Что это за константа.
# Где в C#: src/Путь/Файл.cs: Тип.Член
KEY=VALUE
```

Вторая строка начинается с `# Где в C#:` и содержит путь к `.cs` и явное
объявление (константа или свойство options), либо
`нет объявления (используется в compose/скриптах)`. Ссылка на символ, а не на
номер строки: номер устаревает при первой же правке файла.

## Реестр констант

`ConstantsRegistry` (`Platform/ConstantsRegistry.cs`) связывает ключ `.constants`
с путём конфигурации C#, например:

```text
TEKKEN_STREAMS_DISCORD_CHANNEL_ID -> Twitch:TekkenStreamsDiscordChannelId
```

- Реестр читают runtime-провайдер (чтобы записать действующие значения в
  конфигурацию) и инструменты проверки.
- Ключ без пути конфигурации (например, `POSTGRES_USER`) остаётся только в
  `.constants` и в реестр не попадает: его читают compose и скрипты.
- Для пути должен существовать потребитель: options-класс с этим свойством или
  прямой читатель ключа. Добавляя ключ, добавь и путь, и читателя.

## Runtime-переопределения

Значение константы можно изменить на работающем стенде: Admin хранит
переопределение, сервисы получают его по gRPC и по событию RabbitMQ.

### Приоритет

```text
runtime-переопределение > значение окружения > значение из .env/.constants
```

Значения окружения запоминаются один раз при старте, до первой записи
констант: иначе собственные значения констант выглядели бы как окружение.

### Как значение доходит до сервиса

1. `ConstantsProvider` (singleton, hosted service в
   `MARS.Platform.Infrastructure.Web.AspNetCore/Configuration/Constants`)
   на старте читает `.constants`, окружение и переопределения из
   `IConstantsOverrideSource`.
2. Действующие значения пишутся в `ConfigurationProvider` по путям из
   `ConstantsRegistry`; изменение вызывает `OnReload`, а
   `IConfigurationRoot.Reload()` обновляет конфигурацию хоста.
3. `IOptionsMonitor<T>` видит изменение и отдаёт новое `CurrentValue`.
   `IOptions<T>` остаётся со снимком, поэтому для значений, которые могут
   измениться во время работы, он не годится.
4. Имя файла задаёт `Constants:FileName` (по умолчанию `.constants`); тот же
   ключ читает Admin, когда разбирает каталог переопределений.
   Файл и переопределения перечитываются по таймеру
   (`Constants:RefreshSeconds`, 5–3600): потерянное событие не оставляет
   сервис со старым значением навсегда. Ошибка чтения или пустой ответ
   источника оставляют последние известные значения. В журнал попадают только
   имена ключей и файлов, никогда значения.

### Чтение в коде

- Значение, которое может измениться во время работы: `IOptionsMonitor<T>` и
  `CurrentValue` в момент использования, либо `IConstantsProvider`
  (`Values`, `Get(key)`, событие `Changed`).
- Нельзя кэшировать такое значение в конструкторе, поле, статическом поле или
  читать `IOptions<T>.Value` один раз.
- Исключение — стартовая инфраструктура: `IOptions<T>` допустим, если изменение
  физически не может примениться к уже открытому ресурсу (адрес брокера,
  строка подключения к БД, sink логгера, Git-репозиторий при старте хоста,
  базовый адрес уже созданного `HttpClient`, multipart-лимит Kestrel). Причина
  такого исключения фиксируется в обзоре потребителей рядом с константой.

### Admin: хранение и API

- Таблица `ConstantOverrides` (`Key` — первичный ключ, `Value`, `Description`,
  `UpdatedAt`) в базе Admin. Ключ совпадает с ключом `.constants`; строка
  устаревшего ключа сохраняется, чтобы её можно было прочитать и удалить.
- REST: `GET /api/ConstantOverride` (все переопределения),
  `GET /api/ConstantOverride/catalog` (каталог `.constants` вместе с
  действующими переопределениями), `GET /api/ConstantOverride/{key}`
  (переопределение, а при его отсутствии — значение по умолчанию из
  `.constants` с описанием «Значение по умолчанию из .constants»),
  `POST /api/ConstantOverride` (upsert), `PATCH /api/ConstantOverride/{key}/value`,
  `DELETE /api/ConstantOverride/{key}`. Новый ключ вне `.constants` не
  принимается; пустое значение отклоняется.
- gRPC: `ConstantOverrideService.GetOverrides` отдаёт все переопределения
  сервисам стенда. Без настроенного Admin сервис работает на `.constants` и
  окружении.
- Событие `ConstantOverrideChangedEvent` (`updated`/`deleted`) публикуется в
  RabbitMQ; `ConstantOverrideChangedListener` применяет его сразу, не дожидаясь
  таймера обновления.

## Техническое состояние и конфигурация

`RootState` как источник runtime-конфигурации удалён. Разделение теперь такое:

- **Конфигурация** (то, что можно задать заново без потери данных) — ключи
  `.constants` и переопределения Admin: адреса, идентификаторы каналов,
  лимиты, интервалы, тема пульта.
- **Техническое состояние** (то, что накапливается в работе) — собственные
  таблицы сервисов: токены, сессии, очереди, журналы событий. Оно не
  переезжает в константы и не редактируется через страницу Constants.
- Ручное переключение в UI (например, пауза ленты) живёт до перезапуска;
  постоянное значение задаётся переопределением в Admin.

## Структура

Константы группируются по владельцу:

```text
src/MARS.Shared/MARS.Shared.Constants/
  <Owner>/
    <OriginalOrDescriptiveName>.cs
```

Чистые классы констант сохраняют исходное имя (`TwitchConstants`). Из
смешанных классов константы выносятся в класс с суффиксом
`Constants`/`Keys` (`YouTubeOptionsConstants.SectionName`,
`TelegramSettingsKeys.RandomMemOnlineIsStop`), а исходный класс остаётся только
с поведением и свойствами.

## Исключения

- Тестовые проекты могут иметь собственные локальные константы-фикстуры.
- Приватные и локальные `const` в production-коде.
- `static readonly`, не являющиеся общими неизменяемыми значениями.

## Проверка

Правило контролирует Roslyn-инструмент
`.github/tools/ConstantsConformance` (`dotnet run --project
.github/tools/ConstantsConformance/ConstantsConformance.csproj -c Release --
--all --max-files 20`). Он запускается шагом в job `build` workflow CI и в
локальных гейтах `scripts/windows/verify.ps1` / `scripts/unix/verify.sh` и
запрещает в `src` вне `MARS.Shared.Constants`:

- `public`/`internal` `const`;
- `public`/`internal` `static readonly`, кроме объектов инфраструктуры
  времени выполнения: метрик (`Meter`, `Counter`, `Histogram`,
  `UpDownCounter` и наблюдаемых счётчиков), `ActivitySource`, `Regex`,
  `JsonSerializerOptions`, кэшей и коллекций (`ConcurrentDictionary`,
  `Dictionary`, `HashSet`, `List`, `IReadOnly*`, `Immutable*`). Массивы
  неизменяемых значений не являются исключением и переносятся.

Приватные и локальные `const`, instance-поля и исключённые `static readonly`
остаются у владельца.

Архитектурный тест в `tests/MARS.Gateway.Tests` (рядом с
`ProjectLayeringTests`) остаётся быстрой дополнительной проверкой: он
запрещает `public`/`internal` `const` в `src` вне `MARS.Shared.Constants` и
проверяет, что каждый .NET `Dockerfile` копирует проект
`MARS.Shared.Constants` до восстановления и сборки.

`Directory.Build.targets` дополнительно проверяет сам `.constants` перед
каждой сборкой: отсутствие файла, строку не формата `KEY=VALUE`, дубликат
ключа, пустое значение, значение-заглушку (`<...>`, `TODO`, `CHANGE_ME`,
`REPLACE_ME`) и отсутствие двух обязательных строк комментария. Ошибка валит
сборку того проекта, который собирается, поэтому Dockerfile'ы копируют
`.constants` в стадию restore рядом с `Directory.Build.targets`.

## Страница Constants

В `MARS.ClientUi` есть страница Constants
(`src/MARS.ClientUi/src/pages/ConstantsPage`): она читает каталог через
`GET /api/ConstantOverride/catalog`, показывает описание и ссылку на C# из
`.constants`, позволяет изменить или сбросить переопределение. Это
единственный UI для runtime-значений; отдельной формы RootState больше нет.
