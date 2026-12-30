# Сборка, CI и тесты

Руководства по сборке Docker-образов, CI-конвейеру и тестированию. Источник истины — `src/**/Dockerfile`, `docker-compose*.yml`, `.github/workflows/`, `tests/` и `scripts/`.

| Документ | Назначение |
|---|---|
| [Сборка Docker-образов](docker-build.md) | Общие слои restore/shared, BuildKit cache mounts, пересборка сервиса, переиспользование неизменённых образов релиза, dev/prod compose и CI-кэш |
| [Ускорение e2e и PR-критического пути CI](e2e-ci-optimization.md) | Измерения, архитектура, ограничения и эксплуатация e2e-прогона |
| [Дрейф OpenAPI-контрактов и API MARS.ClientUi](contracts-drift.md) | Офлайн-экспорт `--generate-api`, merged-схемы, Alerts-снимки, генерация `src/shared/api`, проверка в CI и `verify` |
| [Интеграционные тесты сервисов](integration-tests.md) | Матрица host-сервисов, Testcontainers, `.env`-блокеры и живые проверки |
| [Mutation testing (Stryker.NET и StrykerJS)](mutation-testing.md) | Настройка, запуск и анализ mutation-тестов backend и frontend |
