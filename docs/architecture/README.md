# Архитектура MARS

Документы о сквозных подсистемах и общих соглашениях кода. Описывают текущее поведение; источник истины — код, тесты и конфигурация.

| Документ | Назначение |
|---|---|
| [Межсервисные события: Wolverine + RabbitMQ](messaging-wolverine.md) | Контракты, reflection discovery, публикация через `IMessageBus`, listener-классы, exchange/queue, DLQ, конфигурация и тесты |
| [Бизнес-логирование в MARS](business-activity-logging.md) | Единый `IBusinessActivityLogger`, формат бизнес-активностей, Loki labels, Dashboard API, доступ и проверка |
| [Константы проекта](constants.md) | `MARS.Shared.Constants`, правило хранения общих `const`, структура, исключения и Docker-сборка |
| [Архитектурные инварианты сервисов](runtime-invariants.md) | Владение подключением Twitch, gRPC-контракты и порты, готовность схемы БД |
| [Наблюдаемость MARS](observability.md) | Стек метрик, логов, трейсов и алертов, панели, порты, тома, Tempo вместо Jaeger |
