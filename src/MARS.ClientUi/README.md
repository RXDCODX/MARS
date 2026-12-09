# MARS Client

Клиентское приложение для стриминговой платформы MARS с поддержкой чата, алертов и интерактивных элементов.

## 🚀 Быстрый старт

```bash
# Установка зависимостей
yarn install

# Запуск в режиме разработки
yarn dev

# Сборка для продакшена
yarn build
```

## 📚 Storybook

Storybook доступен для демонстрации и тестирования компонентов:

### Локальный запуск

```bash
yarn storybook
```

Откроется на http://localhost:6006

### Онлайн версия

Storybook публикуется на GitHub Pages при выпуске релиза:
[https://rxdcodx.github.io/MARS/](https://rxdcodx.github.io/MARS/)

Публикация выполняется workflow `.github/workflows/storybook-pages.yml`: он
запускается по завершении `Release Microservices Images` и вручную
(`workflow_dispatch`). Событие `release: published` здесь не работает: релиз
создаёт job `release` того же релизного workflow через `gh release create` с
`GITHUB_TOKEN`, а события от `GITHUB_TOKEN` не запускают workflow. Собранные
файлы лежат в ветке `gh-pages`; в настройках репозитория **Pages → Source**
должен быть указан `gh-pages` (branch), иначе сайт не поднимется.

### Сборка и развертывание

```bash
# Сборка Storybook
yarn build-storybook

# Локальная публикация в gh-pages (нужны git-права)
yarn deploy-storybook
```

### Активация оверлеев в Storybook

У каждого оверлея есть панель с кнопкой «Активировать»: она выдаёт событие хаба
через фальшивый адаптер, поэтому проверяется настоящий путь «событие → шина →
компонент». Динамичные медиа (`PyroAlerts`, `RandomMem`) используют пять
локальных сэмплов из `src/overlays/__storybook__/media`, каталоги призов
приходят из MSW-моков. Стори открываются галереей `OBS Components/Галерея`.

## 🧩 Компоненты

### Чат

- **ChatHorizontal** - Горизонтальный чат с анимацией
- **ChatVertical** - Вертикальный чат
- **Message** - Отдельное сообщение чата

### Алерты

- **PyroAlerts** - Система алертов для стрима
- **WaifuAlerts** - Вайфу-алерты с рулеткой
- **FumoFriday** - Празднование Fumo Friday

### Частицы

- **Manager** - Менеджер экранных частиц
- **Confetty** - Конфетти эффекты
- **Firework** - Фейерверки

### Анимации

- **GradientText** - Текст с анимированным градиентом
- **RainbowText** - Радужный текст

## 🛠 Технологии

- **React 18** - UI библиотека
- **TypeScript** - Типизация
- **Vite** - Сборщик
- **Storybook** - Документация компонентов
- **SCSS** - Стили
- **SignalR** - Реальное время

## 📖 Документация

- Storybook: `yarn storybook` (http://localhost:6006). Документация компонентов — в `.storybook/` и story-файлах рядом с компонентами.
- План покрытия Storybook-тестами: [`docs/STORYBOOK_TEST_COVERAGE_PLAN.md`](./docs/STORYBOOK_TEST_COVERAGE_PLAN.md).
- Структура API/клиентов: [`docs/API-STRUCTURE.md`](./docs/API-STRUCTURE.md).
- Главная страница `/` — компактная панель: метрики по контейнерам, статусы подключений, плитки сервисов и ссылки на дашборды Grafana. Полный журнал бизнес-активностей — `/activity`. Данные читаются через `/api/ServerStats`, `/api/Dashboard/overview` и `/api/Dashboard/activities`; ключ подставляет Gateway.

## 🧪 Тесты

```bash
# Полный прогон (unit + storybook)
yarn test
# Только unit-тесты (без поднятия Storybook/Playwright)
SKIP_STORYBOOK_VITEST=1 yarn test
# Smoke собранного Storybook под base /MARS/ (ассеты, MSW, кнопка активации)
STORYBOOK_BASE=/MARS/ yarn build-storybook
STORYBOOK_BASE=/MARS/ yarn test:storybook-static
```

```powershell
$env:STORYBOOK_BASE = "/MARS/"
yarn build-storybook
yarn test:storybook-static
```

## 🤝 Разработка

1. Форкните репозиторий
2. Создайте ветку для новой функции
3. Внесите изменения
4. Добавьте тесты
5. Создайте Pull Request

## 📄 Лицензия

MIT License
