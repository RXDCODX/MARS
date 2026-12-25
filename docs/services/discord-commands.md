# Slash-команды Discord и ответы в interaction

Как MARS.Discord публикует меню нативных slash-команд по гильдиям и доставляет ответ команды из MARS.Commands внутрь interaction с fallback в канал. Источник истины — `src/MARS.Discord`, `src/MARS.Commands`, `src/MARS.Shared/MARS.Shared.Contracts/Protos`, миграция `AddCommandInteractionCorrelation` и тесты `tests/MARS.Discord.Tests`, `tests/MARS.Discord.Integration.Tests`, `tests/MARS.Commands.Tests`, `tests/MARS.Commands.Integration.Tests`.

## Каталог и публикация меню

Меню строится из каталога MARS.Commands по gRPC-методу `CommandsCatalogService.GetDiscordCommands` (запрос `GetDiscordCommandsRequest` с `user_id`, `is_admin`, `roles`). Каталог возвращает команды платформы `Platform.Discord`: `GetUserCommandsInfo` и, при `is_admin = true`, `GetAdminCommandsInfo`; повторы имён убираются без учёта регистра. Алиасы в Discord не регистрируются.

`DiscordCommandMenuPublisher.PublishAsync` запрашивает каталог с `is_admin = true`, потому что в одном меню гильдии публикуются и обычные, и администраторские команды. Встроенная `/play` добавляется публикатором всегда: она обслуживается `DiscordPlayRequestService`, а не MARS.Commands, и сохраняет обязательную строковую опцию `query`. Остальные команды получают необязательную строковую опцию `input`.

Ограничения Discord проверяются в `DiscordCommandMenu.Build`:

| Правило | Значение |
|---|---|
| Имя команды | 1–32 символа из `[a-z0-9_-]` после trim, удаления ведущего `/` и приведения к нижнему регистру |
| Описание | 1–100 символов после trim; пустое или слишком длинное отклоняется с причиной, без замены именем и без обрезки |
| Количество команд | не больше 100 вместе со встроенной `/play` |
| Повторы имён | отбрасываются без учёта регистра |

Неподходящие записи отбрасываются поштучно с причиной в `DiscordCommandMenuResult.Rejected`, перечисляются в предупреждении журнала и не отменяют публикацию остальных команд. Пустой каталог — ошибка: меню не стирается, а попытка повторяется.

Команды регистрируются по гильдиям, а не глобально. `DiscordGuildCommandSync` читает команды приложения в каждой гильдии, строит план `DiscordCommandReconciler` (создать недостающие, обновить изменившиеся, удалить устаревшие команды бота) и применяет его через DSharpPlus. Администраторские команды публикуются с `DefaultMemberPermissions = Administrator` и скрыты от остальных в меню. Фоновый `DiscordCommandMenuSyncHostedService` запускает синхронизацию при старте, повторяет неудачную попытку через 30 секунд и обновляет успешное меню раз в 6 часов; отсутствие подключения к Discord не роняет фоновый сервис.

## Вызов slash-команды

Текстовый ввод с префиксами `/` и `!` обрабатывается `DiscordCommandForwarderService` как раньше: команда ищется по тексту сообщения, а `IsAdmin` для префиксных команд определяется по `DiscordConfig:AdminIdsArray`.

Нативные application commands, кроме `/play`, обрабатывает тот же `DiscordCommandForwarderService` вместе с `DiscordSlashCommandHandler`:

1. Из interaction извлекаются имя команды, опция `input`, пользователь и канал; `/play` полностью пропускается и остаётся у `DiscordPlayRequestService`.
2. Сразу отправляется публичный defer-ответ (`DeferredChannelMessageWithSource`, без ephemeral).
3. В потокобезопасном in-memory реестре `DiscordInteractionRegistry` создаётся случайный correlation id → interaction. Токен и application id interaction остаются только в памяти MARS.Discord; в БД, RabbitMQ и контракты уходит только correlation id.
4. В MARS.Commands публикуется `CommandExecuteRequestedEvent` с `InteractionCorrelationId`, каналом в `ReplyTo` и пустым `SourceMessageId`.
5. Для slash-команд `IsAdmin` определяется только правом Discord `Administrator` участника гильдии (не `AdminIdsArray`). В личных сообщениях администраторского права нет, поэтому администраторские команды там отклоняются гейтом MARS.Commands.
6. Запись корреляции живёт 15 минут — столько же, сколько interaction принимает ответы Discord. Таймер реестра удаляет запись на момент истечения TTL, даже если после регистрации обращений больше не было. При ошибке публикации запись удаляется, а исходный deferred-ответ завершается понятным текстом ошибки, чтобы interaction не оставался в состоянии «thinking».

## Доставка ответа

Корреляция проходит через весь конвейер MARS.Commands: `CommandExecuteRequestedEvent` → `CommandInvocation` → `CommandResponsePayload`; у durable-команд она сохраняется в `CommandExecutions.InteractionCorrelationId` и переносится из ledger в outbox и `MediaDownloadJobFinalizer`.

`CommandResponseDelivery` для Discord сначала проверяет `CommandResponsePayload.InteractionCorrelationId`:

- если корреляция есть, вызывается gRPC-метод `DiscordMessageService.DeliverInteractionResponse` (запрос `DiscordInteractionResponseRequest` с correlation id, текстом и вложениями; ответ содержит статус `Delivered`, `NotFound` или `Failed`);
- в MARS.Discord `DiscordInteractionDelivery` находит interaction по correlation id, редактирует исходный deferred-ответ текстом (при отсутствии текста подставляется «Готово.»), а вложения отправляет follow-up сообщениями; каждый файл скачивается через `IMediaArtifactDownloader` с лимитом 19 МБ;
- mention пользователя в interaction-ответ не добавляется;
- если записи корреляции нет, она истекла, взаимодействие недоступно или доставка не удалась, ответ доставляется обычным сообщением или файлами в канал как раньше (без reply на несуществующее сообщение);
- для префиксных команд без correlation id поведение с reply и fallback на упоминание не меняется.

Повторные вызовы доставки по одной correlation id допустимы, пока запись не истекла: текст снова обновляет исходный ответ interaction, вложения отправляются заново.

## Проверка и диагностика

Целевые тесты:

```powershell
dotnet test tests/MARS.Discord.Tests/MARS.Discord.Tests.csproj -c Release -- --filter-class "*DiscordCommandMenu*"
dotnet test tests/MARS.Discord.Tests/MARS.Discord.Tests.csproj -c Release -- --filter-class "*DiscordInteraction*"
dotnet test tests/MARS.Discord.Tests/MARS.Discord.Tests.csproj -c Release -- --filter-class "*DiscordCommandForwarderServiceTests"
dotnet test tests/MARS.Discord.Tests/MARS.Discord.Tests.csproj -c Release -- --filter-class "*DiscordGuildCommandSyncTests"
dotnet test tests/MARS.Commands.Tests/MARS.Commands.Tests.csproj -c Release -- --filter-class "*CommandResponseDeliveryTests"
dotnet test tests/MARS.Commands.Tests/MARS.Commands.Tests.csproj -c Release -- --filter-class "*CommandsCatalogGrpcServiceTests"
dotnet test tests/MARS.Commands.Integration.Tests/MARS.Commands.Integration.Tests.csproj -c Release -- --filter-class "*DiscordCommandsCatalogIntegrationTests"
dotnet test tests/MARS.Commands.Integration.Tests/MARS.Commands.Integration.Tests.csproj -c Release -- --filter-class "*CommandsPersistenceIntegrationTests"
dotnet test tests/MARS.Discord.Integration.Tests/MARS.Discord.Integration.Tests.csproj -c Release -- --filter-class "*DiscordInteractionDeliveryGrpcTests"
```

Отброшенные записи каталога и ошибки по гильдиям пишутся в журнал предупреждениями с префиксами `В меню команд Discord не попадут` и `Не удалось синхронизировать slash-команды Discord для guild`. Бизнес-активности пересылки команд — категория `discord-commands`, действия `forwarded` и `forward-failed`. Токены interaction и бота, сообщения и URI DSharpPlus-исключений в журналы не попадают: ошибки описываются через `DiscordLogSanitizer` только типом, HTTP-статусом и кодом Discord.
