import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { createElement } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/shared/api", () => ({
  MediaType: {
    Image: "Image",
    Gif: "Gif",
    Video: "Video",
    Audio: "Audio",
    Voice: "Voice",
    TelegramSticker: "TelegramSticker",
  },
  MediaAlertPriority: { High: "High", Normal: "Normal", Low: "Low" },
}));

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: () => createElement("div", { "data-testid": "announce" }),
}));

function primitiveStub(name: string) {
  return (properties: Record<string, unknown>) => {
    const message = (properties.mediaInfo ?? properties.MediaInfo) as
      | { mediaInfo?: { fileInfo?: { filePath?: string } } }
      | undefined;
    const finish = (properties.callback ?? properties.callBack) as
      | (() => void)
      | undefined;
    return createElement(
      "div",
      {
        "data-testid": `primitive-${name}`,
        "data-path": message?.mediaInfo?.fileInfo?.filePath ?? "",
        "data-highprior": String(Boolean(properties.isHighPrior)),
      },
      createElement(
        "button",
        { type: "button", onClick: () => finish?.() },
        `finish-${name}`
      )
    );
  };
}

vi.mock("./Primitive", () => ({
  Image: primitiveStub("image"),
  Video: primitiveStub("video"),
  Audio: primitiveStub("audio"),
  Voice: primitiveStub("voice"),
}));

vi.mock("./Primitive/TelegramSticker", () => ({
  default: primitiveStub("sticker"),
}));

import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import { buildOverlayBusHandlers } from "@/shared/api/realtime/overlayEventBus";
import { setOverlayAdapter } from "@/shared/api/realtime/overlayHub";
import useOverlayHubStore from "@/shared/stores/overlayHubStore";

import { resetAlertAckTracking } from "./ack/alertAck";
import PyroAlerts from "./PyroAlerts";
import fixture from "./__fixtures__/reward-alert.wire.json";

function makeMedia(
  overrides: {
    type?: string;
    priority?: string;
    duration?: number;
    filePath?: string;
    isLocalFile?: boolean;
  } = {}
) {
  const media = JSON.parse(JSON.stringify(fixture.media)) as {
    mediaInfo: {
      fileInfo: Record<string, unknown>;
      metaInfo: Record<string, unknown>;
    };
  };
  if (overrides.type !== undefined)
    media.mediaInfo.fileInfo.type = overrides.type;
  if (overrides.priority !== undefined)
    media.mediaInfo.metaInfo.priority = overrides.priority;
  if (overrides.duration !== undefined)
    media.mediaInfo.metaInfo.duration = overrides.duration;
  if (overrides.filePath !== undefined)
    media.mediaInfo.fileInfo.filePath = overrides.filePath;
  if (overrides.isLocalFile !== undefined)
    media.mediaInfo.fileInfo.isLocalFile = overrides.isLocalFile;
  return media;
}

let adapter: FakeHubAdapter;
let invoke: ReturnType<typeof vi.fn>;

function emitAlert(media: unknown, correlationId?: string) {
  act(() =>
    adapter.emit(
      "Alert",
      correlationId === undefined ? { media } : { media, correlationId }
    )
  );
}

beforeEach(() => {
  resetAlertAckTracking();
  invoke = vi.fn(async () => undefined);
  useOverlayHubStore.setState({ invoke } as never);
  adapter = new FakeHubAdapter();
  adapter.connect(buildOverlayBusHandlers());
  setOverlayAdapter(adapter);
});

afterEach(() => {
  vi.useRealTimers();
  setOverlayAdapter(null);
});

describe("PyroAlerts routing and callbacks", () => {
  it("routes a normal Image alert to the Image primitive and removes it on finish", async () => {
    render(createElement(PyroAlerts));
    emitAlert(makeMedia({ type: "Image" }), "corr-image");

    const primitive = await screen.findByTestId("primitive-image");
    expect(primitive.dataset.path).toBe("https://example.com/alert.png");
    expect(invoke).toHaveBeenCalledWith(
      "ReportAlertPlayback",
      "corr-image",
      "Alert",
      "started",
      undefined
    );

    fireEvent.click(screen.getByRole("button", { name: "finish-image" }));

    await waitFor(() => {
      expect(screen.queryByTestId("primitive-image")).toBeNull();
    });
    expect(invoke).toHaveBeenCalledWith(
      "ReportAlertPlayback",
      "corr-image",
      "Alert",
      "played",
      undefined
    );
  });

  it.each([
    ["Video", "primitive-video"],
    ["Audio", "primitive-audio"],
    ["Voice", "primitive-voice"],
    ["TelegramSticker", "primitive-sticker"],
    ["Gif", "primitive-image"],
  ] as const)("routes %s alerts to %s", async (type, testId) => {
    render(createElement(PyroAlerts));
    emitAlert(makeMedia({ type }));

    expect(await screen.findByTestId(testId)).toBeTruthy();

    fireEvent.click(
      screen.getByRole("button", {
        name: testId.replace("primitive-", "finish-"),
      })
    );
    await waitFor(() => {
      expect(screen.queryByTestId(testId)).toBeNull();
    });
  });

  it("routes Low priority alerts like Normal ones", async () => {
    render(createElement(PyroAlerts));
    emitAlert(makeMedia({ priority: "Low" }));

    expect(await screen.findByTestId("primitive-image")).toBeTruthy();
  });

  it("renders nothing for an unknown media type", async () => {
    render(createElement(PyroAlerts));
    emitAlert(makeMedia({ type: "Unknown" }));

    expect(await screen.findByTestId("pyro-alerts-ready")).toBeTruthy();
    expect(screen.queryByTestId(/^primitive-/)).toBeNull();
  });

  it("queues high-priority alerts one at a time and advances on finish", async () => {
    render(createElement(PyroAlerts));
    emitAlert(
      makeMedia({ priority: "High", filePath: "https://example.com/first.png" })
    );
    emitAlert(
      makeMedia({
        priority: "High",
        filePath: "https://example.com/second.png",
      })
    );

    const first = await screen.findByTestId("primitive-image");
    expect(first.dataset.path).toBe("https://example.com/first.png");

    fireEvent.click(screen.getByRole("button", { name: "finish-image" }));

    await waitFor(() => {
      expect(screen.getByTestId("primitive-image").dataset.path).toBe(
        "https://example.com/second.png"
      );
    });

    fireEvent.click(screen.getByRole("button", { name: "finish-image" }));
    await waitFor(() => {
      expect(screen.queryByTestId("primitive-image")).toBeNull();
    });
  });

  it("clears normal alerts when a high-priority alert arrives", async () => {
    render(createElement(PyroAlerts));
    emitAlert(makeMedia({ filePath: "https://example.com/normal.png" }));
    expect(await screen.findByTestId("primitive-image")).toBeTruthy();

    emitAlert(
      makeMedia({
        priority: "High",
        type: "Video",
        filePath: "https://example.com/high.mp4",
      })
    );

    const high = await screen.findByTestId("primitive-video");
    expect(high.dataset.highprior).toBe("true");
    expect(screen.queryByTestId("primitive-image")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "finish-video" }));
    await waitFor(() => {
      expect(screen.queryByTestId("primitive-video")).toBeNull();
    });
    // The cleared normal alert does not come back.
    expect(screen.queryByTestId("primitive-image")).toBeNull();
  });

  it("renders every media item from an Alerts batch", async () => {
    render(createElement(PyroAlerts));

    act(() =>
      adapter.emit("Alerts", {
        media: [
          makeMedia({ filePath: "https://example.com/a.png" }),
          makeMedia({ type: "Audio", filePath: "https://example.com/b.mp3" }),
        ],
      })
    );

    expect(await screen.findAllByTestId("primitive-image")).toHaveLength(1);
    expect(screen.getByTestId("primitive-audio")).toBeTruthy();
  });

  it("ignores malformed Alert/Alerts payloads", async () => {
    render(createElement(PyroAlerts));

    act(() => adapter.emit("Alert", {}));
    act(() => adapter.emit("Alerts", { media: "not-a-list" }));
    act(() => adapter.emit("Alerts", {}));

    expect(await screen.findByTestId("pyro-alerts-ready")).toBeTruthy();
    expect(screen.queryByTestId(/^primitive-/)).toBeNull();
  });

  it("ignores a duplicate correlationId while showing and replays the result after it played", async () => {
    render(createElement(PyroAlerts));
    emitAlert(makeMedia(), "corr-dup");
    expect(await screen.findByTestId("primitive-image")).toBeTruthy();

    emitAlert(makeMedia(), "corr-dup");
    expect(screen.getAllByTestId("primitive-image")).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "finish-image" }));
    await waitFor(() => {
      expect(screen.queryByTestId("primitive-image")).toBeNull();
    });

    const playedCalls = () =>
      invoke.mock.calls.filter(
        call => call[0] === "ReportAlertPlayback" && call[3] === "played"
      ).length;
    expect(playedCalls()).toBe(1);

    // Retry with the same correlationId after playback: replayed, not re-shown.
    emitAlert(makeMedia(), "corr-dup");
    expect(screen.queryByTestId("primitive-image")).toBeNull();
    expect(playedCalls()).toBe(2);
  });

  it("resolves local file paths against the base URL", async () => {
    render(createElement(PyroAlerts));
    emitAlert(
      makeMedia({
        filePath: "/Alerts/uploaded_mems/local.png",
        isLocalFile: true,
      })
    );

    const primitive = await screen.findByTestId("primitive-image");
    expect(primitive.dataset.path).toBe("/Alerts/uploaded_mems/local.png");
  });

  it("drops a high-priority alert via the safety timeout and reports failure", async () => {
    vi.useFakeTimers();
    render(createElement(PyroAlerts));
    emitAlert(makeMedia({ priority: "High", duration: 2 }), "corr-safety");

    expect(screen.getByTestId("primitive-image")).toBeTruthy();

    // lifetime = max(2, duration) * 1000 + 5000
    act(() => vi.advanceTimersByTime(7000));

    expect(screen.queryByTestId("primitive-image")).toBeNull();
    expect(invoke).toHaveBeenCalledWith(
      "ReportAlertPlayback",
      "corr-safety",
      "Alert",
      "failed",
      "safety-timeout"
    );
  });
});
