import "@testing-library/jest-dom/vitest";

import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { TrackPlatformBadge } from "./TrackPlatformBadge";

describe("TrackPlatformBadge", () => {
  it("показывает брендовую иконку и полную подпись платформы", () => {
    const { rerender } = render(
      <TrackPlatformBadge track={{ videoId: "MV_3Dpw-BRY" }} />
    );

    const youtube = screen.getByTestId("track-platform");
    expect(youtube).toHaveAttribute("data-platform", "youtube");
    expect(youtube).toHaveTextContent("YouTube");
    const icon = youtube.querySelector("img");
    expect(icon).toHaveAttribute("alt", "");
    expect(icon).toHaveAttribute("aria-hidden", "true");
    expect(icon).toHaveAttribute("width", "24");
    expect(icon).toHaveAttribute("height", "24");
    expect(icon?.getAttribute("src")).toContain("youtube.svg");

    rerender(<TrackPlatformBadge track={{ videoId: "soundcloud:293" }} />);
    expect(screen.getByTestId("track-platform")).toHaveAttribute(
      "data-platform",
      "soundcloud"
    );
    expect(screen.getByTestId("track-platform")).toHaveTextContent(
      "SoundCloud"
    );
    expect(
      screen.getByTestId("track-platform").querySelector("img")
    ).toHaveAttribute("src", expect.stringContaining("soundcloud.svg"));

    rerender(<TrackPlatformBadge track={{ videoId: "yandexmusic:456" }} />);
    expect(screen.getByTestId("track-platform")).toHaveAttribute(
      "data-platform",
      "yandexmusic"
    );
    expect(screen.getByTestId("track-platform")).toHaveTextContent(
      "Яндекс.Музыка"
    );
    expect(
      screen.getByTestId("track-platform").querySelector("img")
    ).toHaveAttribute("src", expect.stringContaining("yandex-music.svg"));

    rerender(
      <TrackPlatformBadge track={{ videoId: "spotify:4uLU6hMCjMI75M1A2tKUQC" }} />
    );
    expect(screen.getByTestId("track-platform")).toHaveAttribute(
      "data-platform",
      "spotify"
    );
    expect(screen.getByTestId("track-platform")).toHaveTextContent("Spotify");
    expect(
      screen.getByTestId("track-platform").querySelector("img")
    ).toHaveAttribute("src", expect.stringContaining("spotify.svg"));
  });

  it("для неизвестного источника не рендерится", () => {
    const { container } = render(
      <TrackPlatformBadge track={{ url: "https://example.test/track" }} />
    );

    expect(container).toBeEmptyDOMElement();
    expect(screen.queryByTestId("track-platform")).not.toBeInTheDocument();
  });

  it("принимает вычисленную платформу и размер", () => {
    render(
      <TrackPlatformBadge platform="soundcloud" size={16} className="custom" />
    );

    const badge = screen.getByTestId("track-platform");
    expect(badge).toHaveClass("custom");
    expect(badge.querySelector("img")).toHaveAttribute("width", "16");
    expect(badge.querySelector("img")).toHaveAttribute("height", "16");
  });
});
