import { fireEvent, render, screen } from "@testing-library/react";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: ReactNode }) => <div>{children}</div>,
}));

import { BigTextBlockForAudio } from "./BigTextBlockForAudio";
import { BigTextBlockForVoice } from "./BigTextBlockForVoice";

describe("BigTextBlockForVoice", () => {
  it("после звонка играет голосовое аудио и зовёт callback по ended", () => {
    const callback = vi.fn();
    const mediaInfo = {
      mediaInfo: {
        fileInfo: { filePath: "voice.mp3" },
        textInfo: { text: "https://example.com/emote.png" },
        metaInfo: { displayName: "Viewer" },
      },
    } as never;
    const { container } = render(
      <BigTextBlockForVoice mediaInfo={mediaInfo} callback={callback} />
    );
    expect(screen.getByText("Стример, заткнись")).toBeTruthy();
    const audios = container.querySelectorAll("audio");
    expect(audios).toHaveLength(1);
    fireEvent.ended(audios[0]);
    const second = container.querySelectorAll("audio");
    expect(second).toHaveLength(1);
    fireEvent.ended(second[0]);
    expect(callback).toHaveBeenCalledTimes(1);
  });

  // error() throws before callback() (dead code after throw in the source),
  // so the callback is intentionally never reached on audio errors.
  const swallowWindowError = (event: Event) => event.preventDefault();
  const fireAudioError = (element: Element) => {
    addEventListener("error", swallowWindowError);
    try {
      fireEvent.error(element);
    } catch {
      // expected: handler throws "Failed to play audio"
    } finally {
      removeEventListener("error", swallowWindowError);
    }
  };

  it("bell audio error throws instead of calling back", () => {
    const callback = vi.fn();
    const mediaInfo = {
      mediaInfo: {
        fileInfo: { filePath: "voice.mp3" },
        textInfo: { text: "https://example.com/emote.png" },
        metaInfo: { displayName: "Viewer" },
      },
    } as never;
    const { container } = render(
      <BigTextBlockForVoice mediaInfo={mediaInfo} callback={callback} />
    );
    fireAudioError(container.querySelectorAll("audio")[0]);
    expect(callback).not.toHaveBeenCalled();
  });

  it("voice audio error throws instead of calling back", () => {
    const callback = vi.fn();
    const mediaInfo = {
      mediaInfo: {
        fileInfo: { filePath: "voice.mp3" },
        textInfo: { text: "https://example.com/emote.png" },
        metaInfo: { displayName: "Viewer" },
      },
    } as never;
    const { container } = render(
      <BigTextBlockForVoice mediaInfo={mediaInfo} callback={callback} />
    );
    fireEvent.ended(container.querySelectorAll("audio")[0]);
    fireAudioError(container.querySelectorAll("audio")[0]);
    expect(callback).not.toHaveBeenCalled();
  });
});

describe("BigTextBlockForAudio", () => {
  it("рендерит текст с разделителем", () => {
    const { container } = render(
      <BigTextBlockForAudio content="hello=world" />
    );
    expect(container.textContent).toContain("hello");
    expect(container.textContent).toContain("world");
  });

  it("возвращает null при лишних разделителях", () => {
    const error = vi.spyOn(console, "error").mockImplementation(() => {});
    const { container } = render(<BigTextBlockForAudio content="a=b=c" />);
    expect(container.innerHTML).toBe("");
    expect(error).toHaveBeenCalled();
    error.mockRestore();
  });

  it("пустой текст ничего не рендерит", () => {
    const { container } = render(<BigTextBlockForAudio content="" />);
    expect(container.innerHTML).toBe("");
  });
});
