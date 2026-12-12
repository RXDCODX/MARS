import { beforeEach, describe, expect, it, vi } from "vitest";

import type { MediaDto } from "@/shared/api";
import { useOverlayHubStore } from "@/shared/stores/overlayHubStore";

import {
  claimIncoming,
  replayAlertResult,
  reportAlertFailed,
  reportAlertPlayed,
  reportAlertStarted,
  resetAlertAckTracking,
} from "./alertAck";

const media = (correlationId?: string): MediaDto =>
  ({ correlationId }) as unknown as MediaDto;

describe("alertAck", () => {
  const invoke = vi.fn().mockResolvedValue(undefined);

  beforeEach(() => {
    resetAlertAckTracking();
    invoke.mockClear();
    useOverlayHubStore.setState({ invoke: invoke as never });
  });

  it("играет событие без корреляции как раньше", () => {
    expect(claimIncoming(undefined)).toEqual({ kind: "play" });
    expect(invoke).not.toHaveBeenCalled();
  });

  it("игнорирует повтор, пока показ идёт", () => {
    expect(claimIncoming("c1")).toEqual({ kind: "play" });

    reportAlertStarted(media("c1"));

    expect(claimIncoming("c1")).toEqual({ kind: "ignore" });
  });

  it("переотправляет терминальный результат вместо повторного показа", () => {
    claimIncoming("c1");
    reportAlertStarted(media("c1"));
    reportAlertPlayed(media("c1"));

    expect(claimIncoming("c1")).toEqual({ kind: "replay", stage: "played" });

    replayAlertResult("c1", "played");

    expect(invoke).toHaveBeenLastCalledWith(
      "ReportAlertPlayback",
      "c1",
      "Alert",
      "played",
      undefined
    );
  });

  it("не переводит провал в успех", () => {
    claimIncoming("c1");
    reportAlertStarted(media("c1"));
    reportAlertFailed(media("c1"), "video-error");
    invoke.mockClear();

    reportAlertPlayed(media("c1"));

    expect(invoke).not.toHaveBeenCalled();
    expect(claimIncoming("c1")).toEqual({
      kind: "replay",
      stage: "failed",
      error: "video-error",
    });
  });

  it("отправляет стадии в хаб", () => {
    claimIncoming("c1");

    reportAlertStarted(media("c1"));
    reportAlertPlayed(media("c1"));

    expect(invoke).toHaveBeenNthCalledWith(
      1,
      "ReportAlertPlayback",
      "c1",
      "Alert",
      "started",
      undefined
    );
    expect(invoke).toHaveBeenNthCalledWith(
      2,
      "ReportAlertPlayback",
      "c1",
      "Alert",
      "played",
      undefined
    );
  });

  it("не роняет показ, если хаба ещё нет", () => {
    useOverlayHubStore.setState({
      invoke: (() => {
        throw new Error("нет соединения");
      }) as never,
    });

    expect(() => {
      claimIncoming("c1");
      reportAlertStarted(media("c1"));
    }).not.toThrow();
  });
});
