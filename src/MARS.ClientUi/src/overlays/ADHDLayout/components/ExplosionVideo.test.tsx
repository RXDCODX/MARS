import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { ExplosionVideo } from "./ExplosionVideo";

describe("ExplosionVideo", () => {
  it("не рендерит видео до сигнала", () => {
    render(<ExplosionVideo trigger={0} />);
    expect(screen.queryByTestId("adhd-explosion")).toBeNull();
  });

  it("запускает немое автовоспроизводимое webm-видео по сигналу", () => {
    const { rerender } = render(<ExplosionVideo trigger={0} />);
    rerender(<ExplosionVideo trigger={1} />);

    const video = screen.getByTestId("adhd-explosion") as HTMLVideoElement;
    expect(video.tagName).toBe("VIDEO");
    expect(video.getAttribute("src")).toMatch(/\.webm$/);
    expect(video.muted).toBe(true);
    expect(video.autoplay).toBe(true);
  });

  it("игнорирует повторный сигнал во время воспроизведения", () => {
    const { rerender } = render(<ExplosionVideo trigger={0} />);
    rerender(<ExplosionVideo trigger={1} />);
    const video = screen.getByTestId("adhd-explosion");

    rerender(<ExplosionVideo trigger={2} />);
    expect(screen.getByTestId("adhd-explosion")).toBe(video);
  });

  it("скрывается по окончании или ошибке и запускается по новому сигналу", () => {
    const { rerender } = render(<ExplosionVideo trigger={0} />);
    rerender(<ExplosionVideo trigger={1} />);
    fireEvent.ended(screen.getByTestId("adhd-explosion"));
    expect(screen.queryByTestId("adhd-explosion")).toBeNull();

    // тот же сигнал повторно не запускает ролик
    rerender(<ExplosionVideo trigger={1} />);
    expect(screen.queryByTestId("adhd-explosion")).toBeNull();

    rerender(<ExplosionVideo trigger={2} />);
    fireEvent.error(screen.getByTestId("adhd-explosion"));
    expect(screen.queryByTestId("adhd-explosion")).toBeNull();
  });
});
