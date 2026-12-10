import "@testing-library/jest-dom/vitest";

import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it } from "vitest";

import {
  installRootStateTransport,
  type RootStateTransport,
} from "@/tests/root-state-transport";

import {
  LAYOUT_QUERY_KEY,
  LAYOUT_STORAGE_KEY,
  useSelectedLayout,
} from "./useSelectedLayout";

const resetLocation = () => {
  window.history.replaceState(null, "", "/");
  window.localStorage.clear();
};

describe("useSelectedLayout", () => {
  let transport: RootStateTransport;

  beforeEach(() => {
    transport = installRootStateTransport();
    resetLocation();
  });

  afterEach(() => {
    transport.restore();
    resetLocation();
  });

  it("по умолчанию отдаёт классическую раскладку", () => {
    const { result } = renderHook(() => useSelectedLayout());

    expect(result.current.layout).toBe("classic");
  });

  it("берёт раскладку из localStorage", () => {
    window.localStorage.setItem(LAYOUT_STORAGE_KEY, "fanzine");

    const { result } = renderHook(() => useSelectedLayout());

    expect(result.current.layout).toBe("fanzine");
  });

  it("адрес важнее хранилища", () => {
    window.localStorage.setItem(LAYOUT_STORAGE_KEY, "fanzine");
    window.history.replaceState(null, "", `/?${LAYOUT_QUERY_KEY}=hud`);

    const { result } = renderHook(() => useSelectedLayout());

    expect(result.current.layout).toBe("hud");
  });

  it("игнорирует мусор в адресе и хранилище", () => {
    window.localStorage.setItem(LAYOUT_STORAGE_KEY, "rainbow");
    window.history.replaceState(null, "", `/?${LAYOUT_QUERY_KEY}=42`);

    const { result } = renderHook(() => useSelectedLayout());

    expect(result.current.layout).toBe("classic");
  });

  it("сохраняет выбор в хранилище и в адрес", () => {
    const { result } = renderHook(() => useSelectedLayout());

    act(() => result.current.setLayout("bento"));

    expect(result.current.layout).toBe("bento");
    expect(window.localStorage.getItem(LAYOUT_STORAGE_KEY)).toBe("bento");
    expect(
      new URL(window.location.href).searchParams.get(LAYOUT_QUERY_KEY)
    ).toBe("bento");

    act(() => result.current.setLayout("classic"));

    // Классическая раскладка — дефолт, поэтому параметр из адреса убирается.
    expect(
      new URL(window.location.href).searchParams.has(LAYOUT_QUERY_KEY)
    ).toBe(false);
  });
});
