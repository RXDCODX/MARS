import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import useTwitchStore from "@/shared/stores/twitchStore";

import AlertTemplate from "./AlertTemplate";

describe("AlertTemplate", () => {
  it("вторая часть появляется после loadedMetadata при длинном аудио, ended зовёт callback", () => {
    const parser = { parse: (t: string) => t };
    useTwitchStore.setState({
      parser: parser as never,
      parseToLink: parser as never,
    });
    const callback = vi.fn();
    const { container } = render(
      <AlertTemplate
        firstPart={{ audioSrc: "/audio.mp3", durationMs: 1000 }}
        secondPart={{ message: "hello tiktok" }}
        callback={callback}
      />
    );
    const audio = container.querySelector("audio") as HTMLAudioElement;
    expect(audio).toBeTruthy();
    expect(screen.queryByText("hello tiktok")).toBeNull();

    Object.defineProperty(audio, "duration", {
      value: 5,
      configurable: true,
    });
    fireEvent.loadedMetadata(audio);
    expect(screen.getByText("hello tiktok")).toBeTruthy();
    expect(screen.getByAltText("Alert Image")).toBeTruthy();

    fireEvent.play(audio);
    expect(audio.volume).toBe(0.27);

    fireEvent.ended(audio);
    expect(callback).toHaveBeenCalledTimes(1);
  });

  it("короткое аудио не показывает вторую часть", () => {
    useTwitchStore.setState({
      parser: { parse: (t: string) => t } as never,
      parseToLink: { parse: (t: string) => t } as never,
    });
    const { container } = render(
      <AlertTemplate
        firstPart={{ audioSrc: "/audio.mp3", durationMs: 10_000 }}
        secondPart={{ message: "hidden text" }}
        callback={vi.fn()}
      />
    );
    const audio = container.querySelector("audio") as HTMLAudioElement;
    Object.defineProperty(audio, "duration", {
      value: 1,
      configurable: true,
    });
    fireEvent.loadedMetadata(audio);
    expect(screen.queryByText("hidden text")).toBeNull();
  });
});
