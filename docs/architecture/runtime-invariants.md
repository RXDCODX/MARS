# Архитектурные инварианты сервисов

Сквозные правила, которые действуют во всех сервисах MARS: владение подключением Twitch, межсервисные gRPC-контракты, отдельные порты и готовность схемы БД. Источник истины: `src/MARS.Twitch`, `src/MARS.Shared/MARS.Shared.Contracts`, `src/MARS.Platform/MARS.Platform.Infrastructure.Grpc`, `src/MARS.Platform/MARS.Platform.Infrastructure.Postgres/Extensions/IMarsSchemaReady.cs`, `docker-compose.yml`, конфигурация `Grpc:Endpoints` и тесты.

## Один владелец подключения Twitch

Подключение к Twitch держит только `MARS.Twitch` (runtime ID `MARS.TwitchCore`): IRC-чат и EventSub. Остальные сервисы не открывают второе соединение, потому что Twitch отключает более старое, а получают события через RabbitMQ и gRPC-контракты. Устройство надёжности чата описано в [Twitch Chat: живость подключения и диагностика](../services/twitch-chat-reliability.md).

## Контракты gRPC и порты

- Все межсервисные вызовы используют typed Protobuf из `src/MARS.Shared/MARS.Shared.Contracts/Protos`. JSON-in-bytes и параллельные обёртки ошибок запрещены.
- Клиентские фасады сервисов предоставляет `IMarsGrpcClient` в `MARS.Platform.Infrastructure.Grpc`; самовызов заблокирован в property getter.
- Бизнес-ошибки возвращаются стандартными gRPC-статусами.
- REST остаётся для браузера и Gateway, SignalR, health, Swagger, OAuth, медиа-URL, внешних провайдеров, webhook Alertmanager и `MARS.AudioController` (Windows-хост вне Docker).
- В контейнерах HTTP/1.1 слушает `8080`, а h2c gRPC слушает `8081`. `AddMarsGrpcHosting()` поднимает сервисы с живыми gRPC-контрактами. `MARS.AudioController` вне Docker слушает REST на `30695`.
- Адреса клиентов берутся из `Grpc:Endpoints`, а не выводом «REST-порт + 1». `ServiceEndpoints` остаётся HTTP-only для Swagger и YARP. Dev-стенд публикует отдельные `MARS_PORT_*_GRPC`, production держит их только во внутренней сети compose.
- Межсервисный ключ проверяет глобальный `ServiceApiKeyGrpcServerInterceptor`, а сопоставленные gRPC-эндпоинты сохраняют политику `ServiceApiKey`. Подробности о добавлении клиентов и провайдеров в skill `mars-grpc-service-clients`.

## Готовность схемы БД

Миграции EF Core применяются синхронно до запуска приложения (`RunMarsSchemaMigrationsAsync`), иначе фоновые службы успевают обратиться к несуществующим таблицам и сервис уходит в цикл перезапуска с ошибкой `42P01`. Интерфейс `IMarsSchemaReady<TContext>` с методом `WaitAsync` позволяет службам, стартующим динамически, дождаться готовности своего контекста.

## Связанные документы

- [Константы проекта](constants.md): общие `const` в `MARS.Shared.Constants` и автоматическая ссылка через `Directory.Build.props`.
- [Межсервисные события: Wolverine + RabbitMQ](messaging-wolverine.md): типизированная шина, `IMessageBus`, `MarsEventListener<T>`, очереди и DLQ.
- [Наблюдаемость MARS](observability.md): метрики, логи, трейсы и алерты.

Неймспейсы остаются `MARS.*` независимо от имён папок в `src/`.
