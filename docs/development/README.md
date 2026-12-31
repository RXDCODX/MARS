# Сборка, CI и тесты

Руководства по сборке Docker-образов, CI-конвейеру и тестированию. Источник истины — `src/**/Dockerfile`, `docker-compose*.yml`, `.github/workflows/`, `tests/` и `scripts/`.

| Документ | Назначение |
|---|---|
| [Сборка Docker-образов](docker-build.md) | Общие слои restore/shared, BuildKit cache mounts, пересборка сервиса, переиспользование неизменённых образов релиза, dev/prod compose и CI-кэш |
| [Ускорение e2e и PR-критического пути CI](e2e-ci-optimization.md) | Измерения, архитектура, ограничения и эксплуатация e2e-прогона |
| [Дрейф OpenAPI-контрактов и API MARS.ClientUi](contracts-drift.md) | Офлайн-экспорт `--generate-api`, merged-схемы, Alerts-снимки, генерация `src/shared/api`, проверка в CI и `verify` |
| [Интеграционные тесты сервисов](integration-tests.md) | Матрица host-сервисов, Testcontainers, `.env`-блокеры и живые проверки |
| [Тестирование и покрытие кода](testing.md) | Устройство .NET-тестов и Testcontainers, MTP-фильтры, `coverlet.MTP`, локальное покрытие, проверки клиента и `routes.generated.json` |
| [Mutation testing (Stryker.NET и StrykerJS)](mutation-testing.md) | Настройка, запуск и анализ mutation-тестов backend и frontend |
| [Локальный стенд MARS](local-stack.md) | Dev и production compose, скрипты `stack`/`ports`, хостовые порты, переменные окружения, admin-API и базы данных |
| [CI-конвейер MARS](ci-pipeline.md) | Задачи GitHub Actions, матрица тестов, покрытие, e2e и автоформатирование |
| [Релиз и развёртывание](release-and-deploy.md) | Публикация образов по тегу, локальный `release`, `deploy` из опубликованных образов |
