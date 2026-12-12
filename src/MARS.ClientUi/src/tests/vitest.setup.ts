import "@testing-library/jest-dom/vitest";
import { cleanup } from "@testing-library/react";
import { afterEach } from "vitest";
import { vi } from "vitest";

/**
 * Размонтирование компонентов после каждого теста.
 *
 * Автоочистки библиотеки тестов здесь нет: она опирается на `globals`, а в
 * конфигурации они не включены. Без явного `cleanup` размонтированный
 * компонент продолжает жить до конца файла и остаётся подписчиком хаба.
 *
 * На этом свойстве стоит тест
 * `src/tests/subscriptionLifecycle.test.tsx`: он монтирует компонент, снимает
 * его и проверяет, что подписчиков не осталось. Без очистки он падает, причём
 * падает неверно — на втором тесте, где подписка уже должна была быть снята.
 *
 * Проверка ломается в обе стороны, и это главная опасность: тест на получение
 * события может проходить, потому что событие ушло компоненту из соседнего
 * теста, а не тому, кого он проверяет.
 */
afterEach(() => {
  cleanup();
});

/**
 * Ответ на любой вызов сгенерированного клиента.
 *
 * Конверт повторяет боевой: компоненты читают `response.data.data`, поэтому
 * пустой массив должен лежать именно там.
 */
const emptyResult = async () => ({
  data: { success: true, result: [], data: [] },
});

/**
 * Подмена одного клиента вместо всего модуля `@/shared/api`.
 *
 * Раньше здесь стоял сплошной `vi.mock` с одним экспортом `SoundRequest`.
 * Такой мок выбрасывает всё остальное содержимое модуля, и любой компонент,
 * импортирующий из `@/shared/api` хоть что-нибудь ещё, получал на тесте
 * «No export is defined on the mock». Из-за этого 59 тестов в четырёх файлах
 * падали до прихода сюда: smoke-покрытие OBS-компонентов, Header,
 * WelcomePage и useQueueActions.
 *
 * `importOriginal` возвращает настоящий модуль, а поверх него накладывается
 * единственная подмена. Исходная цель — не ходить в сеть из тестов —
 * сохраняется: `SoundRequest` по-прежнему заглушен.
 *
 * Сигналы и билдеры хабов из этого модуля при импорте конструируются, но
 * соединение не открывают: `HubConnectionBuilder.build()` не подключается к
 * сети, а адрес берётся из `VITE_BASE_PATH`, который задаёт корень.
 *
 * Заглушка `SoundRequest` отдаёт любой метод через `Proxy`. Раньше здесь был
 * один перечисленный метод, и это была ловушка: `useSoundRequestPlayer` зовёт
 * `soundRequestStateList`, `soundRequestQueueList` и
 * `soundRequestHistoryQueueItemsList`, которых в заглушке не было. Пока тесты
 * только импортировали компоненты, это не проявлялось, а первый же тест, который
 * смонтирует пульт, упал бы с «not a function» — и выглядело бы это как дефект
 * компонента, а не заглушки.
 */
vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();

  return {
    ...actual,
    // Цель прокси — объявление функции, а не стрелка: `new SoundRequest(...)`
    // вызывается в `useMemo` пульта, а стрелочную функцию нельзя
    // сконструировать. Раньше прокси над стрелкой ронял любой тест, который
    // монтировал пульт, сообщением «SoundRequest is not a constructor».
    SoundRequest: new Proxy(function SoundRequestStub() {}, {
      get: () => emptyResult,
    }) as unknown as typeof actual.SoundRequest,
  };
});

vi.mock("@/shared/api/api-config", () => ({
  defaultApiConfig: { baseURL: "" },
  getApiBaseUrl: () => "",
}));

/**
 * Браузерные API, которых нет в jsdom.
 *
 * antd подписывается на `matchMedia` при монтировании `Table`, `Row`/`Col` и
 * других адаптивных компонентов, а recharts — на `ResizeObserver`. Без заглушек
 * клиентский рендер падает внутри эффекта: `window.matchMedia is not a function`.
 * Это ограничение окружения, а не дефект компонента, поэтому заглушки живут в
 * общем setup, а не в каждом тесте.
 */
if (!globalThis.matchMedia) {
  Object.defineProperty(globalThis, "matchMedia", {
    writable: true,
    value: (query: string) => ({
      matches: false,
      media: query,
      onchange: undefined,
      addListener: () => {},
      removeListener: () => {},
      addEventListener: () => {},
      removeEventListener: () => {},
      dispatchEvent: () => false,
    }),
  });
}

if (!globalThis.ResizeObserver) {
  Object.defineProperty(globalThis, "ResizeObserver", {
    writable: true,
    value: class ResizeObserver {
      observe() {}
      unobserve() {}
      disconnect() {}
    },
  });
}
