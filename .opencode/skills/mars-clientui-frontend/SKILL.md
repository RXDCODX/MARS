---
name: mars-clientui-frontend
description: Work on MARS.ClientUi React/Vite/TypeScript frontend (src/MARS.ClientUi). Covers stack (React 18, Vite 8, TS, AntD, Tailwind 4, shadcn, Storybook, Vitest), commands, and mandatory use of installed frontend skills (vercel-react-best-practices, vercel-composition-patterns, web-design-guidelines, frontend-design, web-artifacts-builder, webapp-testing, shadcn, accessibility, performance, tailwind-v4-shadcn). Use whenever editing, reviewing, or adding features under src/MARS.ClientUi.
---

# MARS.ClientUi frontend rules

`src/MARS.ClientUi` — отдельный SPA-проект (React 18 + Vite 8 + TypeScript) с Gateway UI.
Отдельной Node/npm-сборки в host-проектах нет; проверяй через `yarn`/`npm` скрипты самого ClientUi.

## Обязательные скиллы

При любой работе с `src/MARS.ClientUi` (написание/ревью/рефакторинг компонентов, стилей, тестов, UX) **обязательно загружай и применяй** следующие установленные скиллы:

| Скилл | Когда применять |
|---|---|
| `vercel-react-best-practices` | React-компоненты, хуки, data fetching, bundle/perf |
| `vercel-composition-patterns` | Композиция компонентов, избегание boolean prop proliferation, compound components |
| `web-design-guidelines` | Ревью UI на соответствие Web Interface Guidelines (a11y, UX) |
| `frontend-design` | Визуальное направление, типографика, избегание шаблонных решений |
| `web-artifacts-builder` | Сложные много-компонентные артефакты (React + Tailwind + shadcn) |
| `webapp-testing` | E2E/визуальная проверка через Playwright |
| `shadcn` | Добавление/настройка shadcn-компонентов |
| `accessibility` | A11y-аудит, WCAG 2.2, клавиатурная навигация, скринридеры |
| `performance` | Оптимизация загрузки/рендера, Core Web Vitals |
| `tailwind-v4-shadcn` | Tailwind v4 + shadcn интеграция |

Загружай их через `skill` tool по id. Если задача затрагивает только один аспект — достаточно релевантных; при сомнении загружай все.

## Стек и команды

- React 18.3, React Router 7, Zustand 5, Ant Design 6, Tailwind 4, shadcn, Storybook 10, Vitest 5, Vite 8, TypeScript ~5.7.
- Пакетный менеджер: `yarn@4.18` (`corepack enable`).

```bash
cd src/MARS.ClientUi
corepack enable
yarn install --immutable
yarn type-check          # tsc -b --noEmit
yarn lint                # eslint --fix
yarn lint:noFix
yarn stylelint           # stylelint --fix
yarn test                # vitest
yarn vitest run src/path/File.test.tsx   # один тест-файл (TDD: быстрый точечный прогон)
yarn test:coverage
yarn build               # vite build --mode production
yarn storybook           # storybook dev -p 6006
```

Полная проверка frontend (как в CI):

```bash
cd src/MARS.ClientUi && corepack enable && yarn install --immutable && npx tsc -b --noEmit && yarn test && yarn build
```

## Правила

- Не вводи новые UI-библиотеки без согласования; предпочитай существующий стек (AntD + shadcn + Tailwind).
- Стили: Tailwind v4 (через `@tailwindcss/vite`) + SCSS; проверяй `stylelint`.
- Компоненты: функциональные, типизированные пропсы, хуки; избегай boolean prop proliferation (используй composition patterns).
- Тесты: Vitest + Testing Library; не требуют сети; передавай CancellationToken где применимо (на backend не относится).
- Доступность: WCAG 2.2, клавиатурная навигация, ARIA; проверяй addon-a11y в Storybook.
- Производительность: code splitting, lazy routes, избегай лишних ре-рендеров.
- Перед завершением: `yarn type-check && yarn lint:noFix && yarn test` минимум.
- Не пушь напрямую в main; создавай ветку `feat/*`/`fix/*` и PR.
