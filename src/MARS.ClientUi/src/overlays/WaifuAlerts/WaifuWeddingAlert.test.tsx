import { fireEvent, render, screen } from "@testing-library/react";
import { createElement } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: unknown }) =>
    createElement("div", { "data-testid": "textfit" }, children as never),
}));

vi.mock("react-canvas-confetti/dist/presets/pride", () => ({
  default: () => createElement("canvas", { "data-testid": "pride-confetti" }),
}));

vi.mock("@/assets/alerts/svadba.mp3", () => ({ default: "svadba.mp3" }));

import WaifuWeddingAlert from "./WaifuWeddingAlert";

function makeMessage(
  overrides: {
    husbandName?: string;
    husbandColor?: string;
    husbandImage?: string;
    waifuName?: string;
    waifuImage?: string;
    anime?: string;
  } = {}
) {
  return {
    waifu: {
      shikiId: "shiki-1",
      name: overrides.waifuName ?? "Аяка",
      imageUrl: overrides.waifuImage ?? "https://example.test/waifu.png",
      anime: overrides.anime ?? "Моя школа",
      manga: "",
      isAdded: false,
      isMerged: true,
    },
    displayName: "Viewer",
    color: "white",
    isReminder: false,
    waifuHusband: {
      twitchUser: {
        displayName: overrides.husbandName ?? "Жених",
        chatColor: overrides.husbandColor,
        profileImageUrl:
          overrides.husbandImage ?? "https://example.test/husband.png",
      },
    },
  } as never;
}

function renderAlert(message = makeMessage()) {
  const callbacks = {
    onRemove: vi.fn(),
    onMuteAll: vi.fn(),
    onUnmuteAll: vi.fn(),
    onSendMessage: vi.fn(),
  };
  const view = render(<WaifuWeddingAlert message={message} {...callbacks} />);
  return { ...callbacks, ...view };
}

beforeEach(() => {
  vi.spyOn(HTMLMediaElement.prototype, "play").mockResolvedValue(undefined);
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe("WaifuWeddingAlert", () => {
  it("renders both partners, confetti and sends the congratulation once", () => {
    const { onSendMessage, rerender } = renderAlert();

    expect(screen.getByTestId("waifu-wedding-container")).toBeTruthy();
    expect(screen.getAllByTestId("pride-confetti")).toHaveLength(2);
    const text = screen.getByTestId("textfit").textContent ?? "";
    expect(text).toContain("Поздравляем");
    expect(text).toContain("Жених");
    expect(text).toContain("Аяка");
    expect(text).toContain("с свадьбой!");

    const images = document.querySelectorAll<HTMLImageElement>("img");
    expect(images[0]?.getAttribute("src")).toBe(
      "https://example.test/husband.png"
    );
    expect(images[1]?.getAttribute("src")).toBe(
      "https://example.test/waifu.png"
    );

    expect(onSendMessage).toHaveBeenCalledTimes(1);
    expect(onSendMessage).toHaveBeenCalledWith(
      expect.stringContaining("Жених")
    );
    expect(onSendMessage.mock.calls[0]?.[0]).toContain("поженился с Аяка");

    rerender(
      <WaifuWeddingAlert
        message={makeMessage()}
        onRemove={vi.fn()}
        onMuteAll={vi.fn()}
        onUnmuteAll={vi.fn()}
        onSendMessage={onSendMessage}
      />
    );
    expect(onSendMessage).toHaveBeenCalledTimes(1);
  });

  it("falls back to white husband color and hides broken images", () => {
    renderAlert(makeMessage({ husbandColor: undefined }));

    const husbandName = screen.getByText("Жених");
    expect(husbandName.getAttribute("style")).toContain("color: white");

    const [husbandImage] = document.querySelectorAll<HTMLImageElement>("img");
    fireEvent.error(husbandImage!);
    expect(husbandImage?.style.display).toBe("none");
  });

  it("uses the husband chat color when provided", () => {
    renderAlert(makeMessage({ husbandColor: "#123456" }));

    expect(screen.getByText("Жених").getAttribute("style")).toContain(
      "color: rgb(18, 52, 86)"
    );
  });

  it("mutes all on canPlayThrough and unmutes+removes on ended", () => {
    const { onMuteAll, onUnmuteAll, onRemove } = renderAlert();
    const audio = document.querySelector("audio")!;

    fireEvent.canPlay(audio);
    expect(HTMLMediaElement.prototype.play).toHaveBeenCalled();

    fireEvent.canPlayThrough(audio);
    expect(onMuteAll).toHaveBeenCalledTimes(1);

    fireEvent.ended(audio);
    expect(onUnmuteAll).toHaveBeenCalledTimes(1);
    expect(onRemove).toHaveBeenCalledTimes(1);
  });

  it("retries muted when play() throws on canPlay", () => {
    const play = vi
      .spyOn(HTMLMediaElement.prototype, "play")
      .mockImplementationOnce(() => {
        throw new Error("autoplay blocked");
      })
      .mockResolvedValue(undefined);

    renderAlert();
    const audio = document.querySelector("audio")!;
    fireEvent.canPlay(audio);

    expect(play).toHaveBeenCalledTimes(2);
    expect(audio.muted).toBe(true);
  });

  it("unmutes and removes when the audio errors (handler throws, React logs it)", () => {
    const { onUnmuteAll, onRemove } = renderAlert();
    vi.spyOn(console, "error").mockImplementation(() => {});
    const swallow = (event: ErrorEvent) => event.preventDefault();
    window.addEventListener("error", swallow);
    const audio = document.querySelector("audio")!;

    try {
      fireEvent.error(audio);
    } finally {
      window.removeEventListener("error", swallow);
    }

    expect(onUnmuteAll).toHaveBeenCalledTimes(1);
    expect(onRemove).toHaveBeenCalledTimes(1);
  });
});
