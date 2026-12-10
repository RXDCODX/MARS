import "@testing-library/jest-dom/vitest";

import { act, renderHook, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  findRootStateWrite,
  installRootStateTransport,
  type RootStateTransport,
} from "@/tests/root-state-transport";

import {
  LAYOUT_QUERY_KEY,
  LAYOUT_STORAGE_KEY,
  useSelectedLayout,
} from "../Player/layouts/useSelectedLayout";
import {
  OVERLAY_QUERY_KEY,
  OVERLAY_STORAGE_KEY,
  useSelectedOverlay,
} from "../StreamOverlay/variants/useSelectedOverlay";

let transport: RootStateTransport;

const resetEnvironment = () => {
  history.replaceState(null, "", "/");
  localStorage.clear();
  transport.reset();
};

describe("тема пульта", () => {
  beforeEach(() => {
    transport = installRootStateTransport();
    resetEnvironment();
  });

  afterEach(() => {
    transport.restore();
    resetEnvironment();
  });

  it("бэкенд важнее localStorage и обновляет кэш", async () => {
    localStorage.setItem(LAYOUT_STORAGE_KEY, "fanzine");
    transport.setDetail("hud");

    const { result } = renderHook(() => useSelectedLayout());

    expect(result.current.layout).toBe("fanzine");

    await waitFor(() => expect(result.current.layout).toBe("hud"));

    expect(localStorage.getItem(LAYOUT_STORAGE_KEY)).toBe("hud");
  });

  it("адрес важнее бэкенда и localStorage", async () => {
    history.replaceState(null, "", `/?${LAYOUT_QUERY_KEY}=bento`);
    localStorage.setItem(LAYOUT_STORAGE_KEY, "fanzine");
    transport.setDetail("hud");

    const { result } = renderHook(() => useSelectedLayout());

    expect(result.current.layout).toBe("bento");

    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
    });

    expect(result.current.layout).toBe("bento");
    expect(transport.request).not.toHaveBeenCalled();
  });

  it("если бэкенд недоступен, работает на localStorage", async () => {
    const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
    localStorage.setItem(LAYOUT_STORAGE_KEY, "rail");
    transport.request.mockRejectedValue(new Error("offline"));

    const { result } = renderHook(() => useSelectedLayout());

    await waitFor(() =>
      expect(transport.request).toHaveBeenCalledWith(
        expect.objectContaining({ url: "/api/RootState/SoundRequestLayout" })
      )
    );

    expect(result.current.layout).toBe("rail");
    expect(localStorage.getItem(LAYOUT_STORAGE_KEY)).toBe("rail");
    errorSpy.mockRestore();
  });

  it("выбор пишется в бэкенд, localStorage и адрес", async () => {
    const { result } = renderHook(() => useSelectedLayout());

    act(() => result.current.setLayout("deck"));

    expect(result.current.layout).toBe("deck");
    expect(localStorage.getItem(LAYOUT_STORAGE_KEY)).toBe("deck");
    expect(new URL(location.href).searchParams.get(LAYOUT_QUERY_KEY)).toBe(
      "deck"
    );

    await waitFor(() =>
      expect(findRootStateWrite(transport, "SoundRequestLayout")).toEqual(
        expect.objectContaining({ name: "SoundRequestLayout", value: "deck" })
      )
    );
  });
});

describe("тема оверлея", () => {
  beforeEach(() => {
    transport = installRootStateTransport();
    resetEnvironment();
  });

  afterEach(() => {
    transport.restore();
    resetEnvironment();
  });

  it("бэкенд важнее localStorage", async () => {
    localStorage.setItem(OVERLAY_STORAGE_KEY, "classic");
    transport.setDetail("split-panel");

    const { result } = renderHook(() => useSelectedOverlay());

    await waitFor(() => expect(result.current.variant).toBe("split-panel"));
  });

  it("адрес важнее бэкенда", async () => {
    history.replaceState(null, "", `/?${OVERLAY_QUERY_KEY}=ticker`);
    transport.setDetail("split-panel");

    const { result } = renderHook(() => useSelectedOverlay());

    expect(result.current.variant).toBe("ticker");

    await act(async () => {
      await Promise.resolve();
      await Promise.resolve();
    });

    expect(result.current.variant).toBe("ticker");
  });

  it("выбор пишется в бэкенд", async () => {
    const { result } = renderHook(() => useSelectedOverlay());

    act(() => result.current.setVariant("minimal-chip"));

    await waitFor(() =>
      expect(
        findRootStateWrite(transport, "SoundRequestOverlayVariant")
      ).toEqual(
        expect.objectContaining({
          name: "SoundRequestOverlayVariant",
          value: "minimal-chip",
        })
      )
    );
  });
});
