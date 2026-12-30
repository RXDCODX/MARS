import { render, renderHook, screen, waitFor } from "@testing-library/react";
import { isValidElement } from "react";
import { MemoryRouter, Route, Routes, useLocation } from "react-router-dom";
import { describe, expect, it } from "vitest";

import { OBSComponentWrapperNoHub } from "@/overlays/wrapper";

import { usePrefetchRoutes } from "../hooks/usePrefetchRoutes";
import { prefetchComponents } from "../utils/prefetchRoutes";
import { allRoutes } from "./allRoutes";
import { externalRoutes } from "./externalRoutes";
import { LegacyVoiceClipsOverlayRedirect } from "./legacy-voice-clips-overlay-redirect";
import { obsComponentRoutes } from "./obsComponentRoutes";

const LocationProbe = () => {
  const location = useLocation();

  return (
    <div data-testid="location">
      {location.pathname}
      {location.search}
      {location.hash}
    </div>
  );
};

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

  it("все маршруты имеют уникальные непустые названия", () => {
    const names = allRoutes.map(route => route.name ?? "");

    expect(names.filter(name => name.trim().length === 0)).toEqual([]);
    expect(new Set(names).size).toBe(names.length);
    expect(names).not.toContain("PYRO REACT");
    expect(names).not.toContain("MARS");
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

  it("содержит OBS-оверлей распознавания речи в NoHub-обёртке", () => {
    const route = obsComponentRoutes.find(
      item => item.path === "/speech-recognition"
    );
    if (!route) throw new Error("Маршрут /speech-recognition не найден");

    expect(route).toMatchObject({
      path: "/speech-recognition",
      name: "Распознавание речи (OBS)",
      type: "obs",
    });
    expect(isValidElement(route.element) && route.element.type).toBe(
      OBSComponentWrapperNoHub
    );
    expect(
      obsComponentRoutes.some(item => item.path === "/voice-clips-overlay")
    ).toBe(false);
  });

  it("сохраняет /voice-clips-overlay как алиас с переносом query string", async () => {
    expect(allRoutes).toContainEqual(
      expect.objectContaining({
        path: "/voice-clips-overlay",
        type: "obs",
      })
    );

    render(
      <MemoryRouter initialEntries={["/voice-clips-overlay?debug=1"]}>
        <Routes>
          <Route
            path="/voice-clips-overlay"
            element={<LegacyVoiceClipsOverlayRedirect />}
          />
          <Route path="/speech-recognition" element={<LocationProbe />} />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByTestId("location")).toHaveTextContent(
      "/speech-recognition?debug=1"
    );
  });

  it("содержит страницу голосовой активации медиа", () => {
    expect(allRoutes).toContainEqual(
      expect.objectContaining({
        path: "/media-info/voice",
        name: "Голосовая активация медиа",
        type: "site",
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
