import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { MediaType } from "@/shared/api";

import RandomMemDetails from "./RandomMemDetails";

const makeItem = (type: string, overrides: Record<string, unknown> = {}) =>
  ({
    mediaInfo: {
      fileInfo: {
        type,
        filePath: "/memes/pic.png",
        fileName: "pic.png",
        extension: ".png",
        isLocalFile: false,
      },
      metaInfo: { displayName: "Viewer" },
      textInfo: { text: "подпись" },
      ...overrides,
    },
  }) as never;

describe("RandomMemDetails (overlay)", () => {
  it.each([MediaType.Image, MediaType.Gif])("%s показывает картинку", type => {
    render(<RandomMemDetails item={makeItem(type)} onClose={vi.fn()} />);
    expect(screen.getByAltText("pic.png")).toBeTruthy();
  });

  it("Video показывает video, Audio/Voice — audio", () => {
    const { rerender } = render(
      <RandomMemDetails item={makeItem(MediaType.Video)} onClose={vi.fn()} />
    );
    expect(document.querySelector("video")).toBeTruthy();

    rerender(
      <RandomMemDetails item={makeItem(MediaType.Audio)} onClose={vi.fn()} />
    );
    expect(document.querySelector("audio")).toBeTruthy();

    rerender(
      <RandomMemDetails item={makeItem(MediaType.Voice)} onClose={vi.fn()} />
    );
    expect(document.querySelector("audio")).toBeTruthy();
  });

  it("неизвестный тип показывает fallback со ссылкой", () => {
    render(
      <RandomMemDetails item={makeItem("UnknownType")} onClose={vi.fn()} />
    );
    expect(screen.getByText(/Тип: UnknownType/)).toBeTruthy();
    expect(screen.getByText("Открыть файл")).toBeTruthy();
  });

  it("Закрыть зовёт onClose, клик по контейнеру не всплывает", () => {
    const onClose = vi.fn();
    const onParent = vi.fn();
    render(
      // eslint-disable-next-line jsx-a11y/click-events-have-key-events
      <div onClick={onParent}>
        <RandomMemDetails item={makeItem(MediaType.Image)} onClose={onClose} />
      </div>
    );
    fireEvent.click(screen.getByText("Viewer"));
    expect(onParent).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Закрыть" }));
    expect(onClose).toHaveBeenCalledTimes(1);
  });
});
