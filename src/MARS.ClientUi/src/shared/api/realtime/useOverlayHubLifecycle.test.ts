import { renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";

import { useOverlayHubLifecycle } from "./useOverlayHubLifecycle";

describe("useOverlayHubLifecycle", () => {
  beforeEach(() => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    vi.spyOn(console, "info").mockImplementation(() => {});
    vi.spyOn(console, "debug").mockImplementation(() => {});
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("стартует при монтировании и останавливает при размонтировании", async () => {
    const start = vi.fn().mockResolvedValue(undefined);
    const stop = vi.fn().mockResolvedValue(undefined);
    useOverlayHubStore.setState({ start: start as never, stop: stop as never });
    const { unmount } = renderHook(() => useOverlayHubLifecycle());
    expect(start).toHaveBeenCalledTimes(1);
    unmount();
    expect(stop).toHaveBeenCalledTimes(1);
  });

  it("проглатывает отказ рукопожатия, если статус стора не error", async () => {
    const start = vi.fn().mockRejectedValue(new Error("aborted"));
    useOverlayHubStore.setState({
      start: start as never,
      stop: vi.fn().mockResolvedValue(undefined) as never,
      status: "connecting" as never,
    });
    renderHook(() => useOverlayHubLifecycle());
    await vi.waitFor(() => expect(start).toHaveBeenCalled());
    await Promise.resolve();
    expect(console.error).not.toHaveBeenCalledWith(
      "[OverlayHub] failed to connect",
      expect.anything()
    );
  });

  it("логирует отказ, когда статус стора error", async () => {
    const start = vi.fn().mockRejectedValue(new Error("boom"));
    useOverlayHubStore.setState({
      start: start as never,
      stop: vi.fn().mockResolvedValue(undefined) as never,
      status: "error" as never,
    });
    renderHook(() => useOverlayHubLifecycle());
    await vi.waitFor(() =>
      expect(console.error).toHaveBeenCalledWith(
        "[OverlayHub] failed to connect",
        expect.anything()
      )
    );
  });

  it("проглатывает отказ stop при размонтировании", async () => {
    useOverlayHubStore.setState({
      start: vi.fn().mockResolvedValue(undefined) as never,
      stop: vi.fn().mockRejectedValue(new Error("stop fail")) as never,
    });
    const { unmount } = renderHook(() => useOverlayHubLifecycle());
    unmount();
    await Promise.resolve();
  });
});
