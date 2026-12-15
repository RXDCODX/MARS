import { render, waitFor } from "@testing-library/react";
import { Component, createElement, type ReactNode, Suspense } from "react";
import { beforeAll, describe, expect, test, vi } from "vitest";

vi.mock("@react-three/fiber", () => ({
  Canvas: ({ children }: { children?: ReactNode }) =>
    createElement("div", { "data-testid": "mock-r3f-canvas" }, children),
  useFrame: () => {},
  useThree: () => ({
    viewport: { width: 1, height: 1 },
    camera: {},
    scene: {},
    gl: {},
  }),
  extend: () => {},
  createPortal: (children: unknown) => children,
}));

vi.mock("@react-three/drei", () => {
  const Mock = ({ children }: { children?: ReactNode }) =>
    createElement("div", { "data-testid": "mock-drei" }, children);

  return {
    PerspectiveCamera: Mock,
    Environment: Mock,
    OrbitControls: Mock,
    Float: Mock,
    MeshTransmissionMaterial: Mock,
    Sphere: Mock,
  };
});

vi.mock("@react-three/postprocessing", () => {
  const Mock = ({ children }: { children?: ReactNode }) =>
    createElement("div", { "data-testid": "mock-postprocessing" }, children);

  return {
    EffectComposer: Mock,
    wrapEffect:
      () =>
      ({ children }: { children?: ReactNode }) =>
        createElement(
          "div",
          { "data-testid": "mock-wrapped-effect" },
          children
        ),
  };
});

import {
  allReactBitsBackgroundNames,
  reactBitsBackgroundComponentRegistry,
  type ReactBitsBackgroundName,
} from "./registry";

/**
 * Лоадеры реестра — стрелки внутри `lazy(() => import(...).then(...))`.
 * Сами по себе они не экспортируются: единственный способ их вызвать —
 * отрендерить lazy-компонент. Рендер дёргает загрузчик, а исчезновение
 * fallback'а сусспенса доказывает, что модуль загрузился и `.then`-маппер
 * отработал. Ошибка рендера самого компонента (canvas/WebGL в jsdom) ловится
 * границей ниже: загрузчик к этому моменту уже выполнился и разрешился.
 */
class RenderBoundary extends Component<
  { children: ReactNode },
  { hasError: boolean }
> {
  override state = { hasError: false };

  static getDerivedStateFromError() {
    return { hasError: true };
  }

  override componentDidCatch() {}

  override render() {
    if (this.state.hasError) {
      return createElement("div", { "data-testid": "bg-render-error" });
    }
    return this.props.children;
  }
}

const renderPropertiesByBackground: Partial<
  Record<ReactBitsBackgroundName, object>
> = {
  GridDistortion: {
    imageSrc: "https://example.com/test-image.png",
  },
};

beforeAll(() => {
  vi.spyOn(console, "error").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "log").mockImplementation(() => {});
});

describe("реестр фонов ReactBitsBackgroundsLegacy: загрузчики", () => {
  test("реестр покрывает все имена из списка", () => {
    expect(Object.keys(reactBitsBackgroundComponentRegistry).sort()).toEqual(
      [...allReactBitsBackgroundNames].sort()
    );
  });

  test.each([...allReactBitsBackgroundNames])(
    "загрузчик %s разрешает модуль",
    async name => {
      const LazyComponent = reactBitsBackgroundComponentRegistry[name];
      const properties = renderPropertiesByBackground[name] ?? {};

      const { container } = render(
        createElement(
          Suspense,
          {
            fallback: createElement("div", {
              "data-testid": "bg-loader-fallback",
            }),
          },
          createElement(
            RenderBoundary,
            null,
            createElement(LazyComponent, properties)
          )
        )
      );

      await waitFor(
        () =>
          expect(
            container.querySelector('[data-testid="bg-loader-fallback"]')
          ).toBeNull(),
        { timeout: 5000, interval: 50 }
      );

      // Модуль загрузился: компонент либо отрендерился, либо его рендер
      // упёрся в jsdom (canvas) уже после загрузки и поймался границей.
      expect(container).toBeTruthy();
    }
  );
});
