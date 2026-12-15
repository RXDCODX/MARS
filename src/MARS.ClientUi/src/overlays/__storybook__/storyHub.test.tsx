import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useOverlayEvent } from "@/shared/api/realtime/useOverlayEvent";
import useFrogPrizesStore from "@/shared/stores/frogPrizesStore";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";

import { OverlayStoryStage } from "./OverlayStoryStage";
import { createStoryHub, resetStoryState } from "./storyHub";

function Probe() {
  useOverlayEvent("Credits", (payload?: unknown) => {
    (window as unknown as { __storyPayload?: unknown }).__storyPayload =
      payload;
  });
  return <div data-testid="probe">probe</div>;
}

describe("storyHub", () => {
  afterEach(() => {
    resetStoryState();
  });

  it("createStoryHub поднимает стор и emit доходит до адаптера", async () => {
    const hub = createStoryHub();
    await waitFor(() =>
      expect(useOverlayHubStore.getState().isConnected).toBe(true)
    );
    const emitSpy = vi.spyOn(hub.adapter, "emit");
    hub.emit("Credits", [{ id: "c1" }]);
    expect(emitSpy).toHaveBeenCalledWith("Credits", { id: "c1" });
  });

  it("resetStoryState очищает сторы призов", () => {
    useFrogPrizesStore.setState({
      prizes: [{ id: "f1", image: "x", text: "" }] as never,
    });
    resetStoryState();
    expect(useFrogPrizesStore.getState().prizes).toEqual([]);
  });
});

describe("OverlayStoryStage", () => {
  beforeEach(() => {
    (window as unknown as { __storyPayload?: unknown }).__storyPayload =
      undefined;
  });

  afterEach(() => {
    resetStoryState();
  });

  it("Активировать выдаёт выбранный вариант, Далее — следующий, Очистить сбрасывает", async () => {
    const setup = vi.fn();
    const teardown = vi.fn();
    render(
      <OverlayStoryStage
        event="Credits"
        variants={[[{ id: "v1" }], [{ id: "v2" }]]}
        label="Сцена"
        setup={setup}
        teardown={teardown}
      >
        <Probe />
      </OverlayStoryStage>
    );
    expect(screen.getByTestId("story-controls")).toBeTruthy();
    expect(screen.getByText("Сцена")).toBeTruthy();
    await waitFor(() => expect(setup).toHaveBeenCalled());

    fireEvent.click(screen.getByTestId("story-activate"));
    await waitFor(() =>
      expect(
        (window as unknown as { __storyPayload?: unknown }).__storyPayload
      ).toEqual({ id: "v1" })
    );

    fireEvent.click(screen.getByTestId("story-next"));
    await waitFor(() =>
      expect(
        (window as unknown as { __storyPayload?: unknown }).__storyPayload
      ).toEqual({ id: "v2" })
    );

    fireEvent.click(screen.getByTestId("story-clear"));
    expect(screen.getByTestId("probe")).toBeTruthy();
  });

  it("teardown зовётся при размонтировании", () => {
    const teardown = vi.fn();
    const { unmount } = render(
      <OverlayStoryStage
        event="Credits"
        variants={[[{ id: "v1" }]]}
        teardown={teardown}
      >
        <Probe />
      </OverlayStoryStage>
    );
    unmount();
    expect(teardown).toHaveBeenCalledTimes(1);
    expect(screen.queryByTestId("probe")).toBeNull();
  });
});
