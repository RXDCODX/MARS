# Архитектура MARS

Документы о сквозных подсистемах и общих соглашениях кода. Описывают текущее поведение; источник истины — код, тесты и конфигурация.

| Документ | Назначение |
|---|---|
| [Межсервисные события: Wolverine + RabbitMQ](messaging-wolverine.md) | Контракты, reflection discovery, публикация через `IMessageBus`, listener-классы, exchange/queue, DLQ, конфигурация и тесты |
| [Бизнес-логирование в MARS](business-activity-logging.md) | Единый `IBusinessActivityLogger`, формат бизнес-активностей, Loki labels, Dashboard API, доступ и проверка |
| [Константы проекта](constants.md) | `MARS.Shared.Constants`, `.constants`, реестр, runtime-переопределения Admin, техническое состояние vs конфигурация и проверка |
