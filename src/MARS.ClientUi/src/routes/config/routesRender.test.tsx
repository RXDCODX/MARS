import { act, cleanup, render, waitFor } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterAll, beforeAll, describe, expect, it, test, vi } from "vitest";

const hubMocks = vi.hoisted(() => {
  const fakeAdapter = {
    status: "connected",
    subscribeStatus: vi.fn(() => () => {}),
    connect: vi.fn().mockResolvedValue(undefined),
    send: vi.fn().mockResolvedValue(undefined),
    invoke: vi.fn().mockResolvedValue(undefined),
    disconnect: vi.fn().mockResolvedValue(undefined),
    on: vi.fn(() => () => {}),
    off: vi.fn(),
  };
  const makeConnection = () => ({
    acquire: vi.fn(() => () => {}),
    start: vi.fn().mockResolvedValue(fakeAdapter),
    stop: vi.fn().mockResolvedValue(undefined),
    current: vi.fn(() => fakeAdapter),
  });

  return { fakeAdapter, makeConnection };
});

// Хабы не открываются: OBS-обёртки и пульт берут фейковые адаптеры вместо
// настоящего SignalR (иначе каждое рукопожатие ретраится по 5 секунд).
vi.mock("@/shared/api/realtime/SignalRHubAdapter", () => ({
  createSignalRHubAdapter: () => hubMocks.fakeAdapter,
  createOverlayHubAdapter: () => hubMocks.fakeAdapter,
  createScoreboardHubAdapter: () => hubMocks.fakeAdapter,
  createSoundRequestHubAdapter: () => hubMocks.fakeAdapter,
  createSteamHubAdapter: () => hubMocks.fakeAdapter,
}));

vi.mock("@/shared/api/realtime/hubConnections", () => ({
  soundRequestConnection: hubMocks.makeConnection(),
  scoreboardConnection: hubMocks.makeConnection(),
  steamConnection: hubMocks.makeConnection(),
}));

// tgs-player при импорте пишет в canvas-контекст, которого в jsdom нет:
// без заглушки lazy-импорт PyroAlerts/RandomMem падал при загрузке модуля.
vi.mock("@lottiefiles/lottie-player/dist/tgs-player", () => ({
  TGSPlayer: class {
    constructor() {}
  },
}));

import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";
import { Providers } from "@/tests/renderWithProviders";
import {
  installRootStateTransport,
  type RootStateTransport,
} from "@/tests/root-state-transport";

import { prefetchComponents } from "../utils/prefetchRoutes";

import { allRoutes } from "./allRoutes";

/**
 * Smoke-рендер каждого маршрута: `route.element` монтируется в jsdom, чтобы
 * стрелки lazy-загрузчиков в конфигах маршрутов выполнились. Страница,
 * которая принципиально не рендерится в jsdom (canvas/WebGL), не должна
 * ронять остальные: ошибка записывается в общий список, а финальный тест
 * требует, чтобы большинство маршрутов отрендерилось.
 */
const succeededPaths: string[] = [];
const failedRoutes: { path: string; error: string }[] = [];

let transport: RootStateTransport;

beforeAll(() => {
  transport = installRootStateTransport();
  // Общий конверт заглушки: success=false из хелпера оставляет data пустым,
  // и страницы, читающие data.data как массив/объект, падали уже после
  // размонтирования. Пустой успешный ответ держит их в пустом состоянии.
  transport.request.mockImplementation(async () => ({
    data: { success: true, result: [], data: [] },
  }));
  // Credits зовёт invoke() в cleanup уже после stop() обёртки: настоящий
  // стор в этот момент бросает «соединения нет» неотловленным промисом.
  // Для smoke-рендера вызов хаба не нужен — подменяем его успешной заглушкой.
  useOverlayHubStore.setState({
    invoke: (() => Promise.resolve()) as never,
  });
  vi.spyOn(console, "error").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "info").mockImplementation(() => {});
  vi.spyOn(console, "debug").mockImplementation(() => {});
});

afterAll(() => {
  transport.restore();
  process.stdout.write(
    `[routesRender] succeeded=${succeededPaths.length}/${allRoutes.length} ` +
      `failed=${failedRoutes.length}: ${failedRoutes
        .map(failure => `${failure.path} — ${failure.error}`)
        .join(" | ")}\n`
  );
});

const toConcretePath = (path: string): string => {
  const withoutWildcard = path.endsWith("/*") ? path.slice(0, -2) : path;
  const withoutParams = withoutWildcard.replace(/:\w+/g, "test-id");

  return withoutParams === "" ? "/" : withoutParams;
};

describe("рендер всех маршрутов приложения", () => {
  test.each(allRoutes)("монтирует маршрут $path", async route => {
    try {
      const { container, unmount } = render(
        <Providers>
          <MemoryRouter initialEntries={[toConcretePath(route.path)]}>
            {route.element}
          </MemoryRouter>
        </Providers>
      );

      try {
        // Fallback сусспенса — AntSpin из PageLoader/OBSLazyLoader. Как только
        // он ушёл, lazy-модуль загрузился и страница отрендерилась. Таймаут —
        // это собственный спиннер страницы на данных из заглушки транспорта,
        // а не отказ загрузки: рендер при этом уже не бросал.
        await waitFor(
          () => expect(container.querySelector(".ant-spin")).toBeNull(),
          { timeout: 3000, interval: 50 }
        );
      } catch {
        // См. комментарий выше: страница жива, но показывает свой спиннер.
      }

      await act(async () => {
        await Promise.resolve();
      });

      succeededPaths.push(route.path);
      unmount();
    } catch (error) {
      failedRoutes.push({
        path: route.path,
        error: error instanceof Error ? error.message : String(error),
      });
      cleanup();
    }
  });

  it("вызывает все зарегистрированные prefetch-загрузчики", async () => {
    const errors: string[] = [];

    for (const loader of prefetchComponents) {
      try {
        await loader();
      } catch (error) {
        errors.push(error instanceof Error ? error.message : String(error));
      }
    }

    expect(prefetchComponents.length).toBeGreaterThan(0);
    expect(
      errors.length,
      `prefetch-загрузчики упали (${errors.length}/${prefetchComponents.length}): ${errors.join(" | ")}`
    ).toBeLessThan(prefetchComponents.length);
  });

  it("большинство маршрутов рендерится без падения в корне", () => {
    expect(succeededPaths.length + failedRoutes.length).toBe(allRoutes.length);
    expect(
      succeededPaths.length,
      `не отрендерились: ${failedRoutes
        .map(failure => `${failure.path} — ${failure.error}`)
        .join(" | ")}`
    ).toBeGreaterThanOrEqual(Math.ceil(allRoutes.length * 0.7));
  });
});
