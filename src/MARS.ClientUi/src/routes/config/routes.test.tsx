import { renderHook, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { usePrefetchRoutes } from "../hooks/usePrefetchRoutes";
import { prefetchComponents } from "../utils/prefetchRoutes";
import { allRoutes } from "./allRoutes";
import { externalRoutes } from "./externalRoutes";

describe("routes config", () => {
  it("все маршруты имеют уникальные пути и допустимые типы", () => {
    const paths = allRoutes.map(r => r.path);
    expect(new Set(paths).size).toBe(paths.length);
    for (const route of allRoutes) {
      expect(route.path.startsWith("/")).toBe(true);
      expect(["site", "obs", "control panel", "special"]).toContain(route.type);
      expect(route.element).toBeTruthy();
    }
    expect(allRoutes.length).toBeGreaterThan(40);
  });

  it("содержит страницу Discord в панели управления", () => {
    expect(allRoutes).toContainEqual(
      expect.objectContaining({
        path: "/discord",
        name: "Discord",
        type: "control panel",
      })
    );
  });

  it("внешние маршруты отделены от react-router", () => {
    expect(externalRoutes.length).toBeGreaterThan(0);
    for (const route of externalRoutes) {
      expect(route.type).toBe("external");
      expect(route.href).toBeTruthy();
      expect(allRoutes.map(r => r.path)).not.toContain(route.path);
    }
  });

  it("usePrefetchRoutes завершается на пустом списке", async () => {
    prefetchComponents.length = 0;
    const { result } = renderHook(() => usePrefetchRoutes());
    await waitFor(() => expect(result.current.isLoading).toBe(false));
    expect(result.current.loaded).toBe(0);
    expect(result.current.total).toBe(0);
  });
});
