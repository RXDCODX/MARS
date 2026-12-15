import { fireEvent, render, screen } from "@testing-library/react";
import type { ReactNode } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("react-textfit", () => ({
  Textfit: ({ children }: { children?: ReactNode }) => <div>{children}</div>,
}));

import useTwitchStore from "@/shared/stores/twitchStore";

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
});

describe("BigTextBlockForAudio", () => {
  beforeEach(() => {
    const parser = { parse: (text: string) => text };
    useTwitchStore.setState({
      parser: parser as never,
      parseToLink: parser as never,
    });
  });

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

  it("без парсеров рендерит пустоту", () => {
    useTwitchStore.setState({
      parser: null as never,
      parseToLink: null as never,
    });
    const { container } = render(<BigTextBlockForAudio content="hi" />);
    expect(container.innerHTML).toBe("");
  });
});
