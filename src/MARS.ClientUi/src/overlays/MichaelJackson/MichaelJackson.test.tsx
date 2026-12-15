/* eslint-disable unicorn/no-null -- setOverlayAdapter принимает null */
import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import { buildOverlayBusHandlers } from "@/shared/api/realtime/overlayEventBus";
import { setOverlayAdapter } from "@/shared/api/realtime/overlayHub";

vi.mock("@/shared/utils/Announce/Announce", () => ({
  default: ({ callback }: { callback: () => void }) => (
    <button type="button" onClick={callback}>
      announce-done
    </button>
  ),
}));

import MichaelJackson from "./MichaelJackson";

/**
 * У видео нет доступного имени — это фоновая поверхность оверлея. Тест
 * достаёт элемент внутри размеченного контейнера и проверяет `src`: именно
 * он показывает, какое видео встало в очередь.
 */
const video = () =>
  screen.getByTestId("obs-michael-jackson").querySelector("video");

describe("MichaelJackson", () => {
  let adapter: FakeHubAdapter;

  beforeEach(() => {
    adapter = new FakeHubAdapter();
    adapter.connect(buildOverlayBusHandlers());
    setOverlayAdapter(adapter);
  });

  afterEach(() => {
    setOverlayAdapter(null);
  });

  it("не показывает видео до события", () => {
    render(<MichaelJackson />);

    expect(video()).not.toBeInTheDocument();
  });

  it("ставит первое видео по событию", () => {
    render(<MichaelJackson />);

    act(() => adapter.emit("MichaelJackson"));

    const element = video();
    expect(element).toBeInTheDocument();
    expect(element?.getAttribute("src")).toMatch(/Michael_1\.webm/);
  });

  it("переходит ко второму видео после завершения первого", () => {
    render(<MichaelJackson />);

    act(() => adapter.emit("MichaelJackson"));
    act(() => adapter.emit("MichaelJackson"));

    // Пока играет первое видео, второе ждёт в очереди.
    expect(video()?.getAttribute("src")).toMatch(/Michael_1\.webm/);

    act(() => {
      fireEvent.ended(video()!);
    });

    expect(video()?.getAttribute("src")).toMatch(/Michael_2\.webm/);
  });

  it("очищает видео после завершения без очереди", () => {
    render(<MichaelJackson />);
    act(() => adapter.emit("MichaelJackson"));

    act(() => {
      fireEvent.ended(video()!);
    });

    expect(video()).not.toBeInTheDocument();
  });

  it("Announce скрывается по клику", () => {
    render(<MichaelJackson />);
    fireEvent.click(screen.getByText("announce-done"));
    expect(screen.queryByText("announce-done")).toBeNull();
  });
});
