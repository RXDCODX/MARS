# Константы проекта

Единая точка хранения общих констант MARS — проект `MARS.Shared.Constants`
(`src/MARS.Shared/MARS.Shared.Constants/MARS.Shared.Constants.csproj`, корневое
пространство имён `MARS.Shared.Constants`).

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

## Структура

Константы группируются по владельцу:

```text
src/MARS.Shared/MARS.Shared.Constants/
  <Owner>/
    <OriginalOrDescriptiveName>.cs
```

Чистые классы констант сохраняют исходное имя (`TwitchConstants`,
`RootStateKeys`). Из смешанных классов константы выносятся в класс с суффиксом
`Constants`/`Keys` (`YouTubeOptionsConstants.SectionName`), а исходный класс
остаётся только с поведением и свойствами.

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
"