import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { MediaType } from "@/shared/api";

import { createDefaultMediaInfo } from "../mediaInfoPageHelpers";
import { MediaInfoThumbnail } from "./MediaInfoThumbnail";

const makeItem = (overrides: {
  type?: MediaType;
  fileName?: string;
  filePath?: string;
  isLocalFile?: boolean;
}) => {
  const base = createDefaultMediaInfo();
  return {
    ...base,
    fileInfo: {
      ...base.fileInfo,
      type: overrides.type ?? MediaType.Image,
      fileName: overrides.fileName ?? "pic.png",
      filePath: overrides.filePath ?? "/media/pic.png",
      isLocalFile: overrides.isLocalFile ?? true,
    },
  };
};

describe("MediaInfoThumbnail", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it("рендерит ленивый img для локального изображения через endpoint хранилища", () => {
    const item = makeItem({ type: MediaType.Image });
    render(<MediaInfoThumbnail item={item} />);

    const image = screen.getByTestId(
      `media-thumbnail-image-${item.id}`
    ) as HTMLImageElement;
    expect(image.getAttribute("loading")).toBe("lazy");
    expect(image.getAttribute("src")).toBe(`/api/MediaInfoApi/${item.id}/file`);
  });

  it("для внешнего http(s)-файла использует URL напрямую", () => {
    const item = makeItem({
      type: MediaType.Gif,
      isLocalFile: false,
      filePath: "https://cdn.example.com/alerts/cat.gif",
    });
    render(<MediaInfoThumbnail item={item} />);

    const image = screen.getByTestId(`media-thumbnail-image-${item.id}`);
    expect(image.getAttribute("src")).toBe(
      "https://cdn.example.com/alerts/cat.gif"
    );
  });

  it("видео монтируется только после попадания во viewport через IntersectionObserver", () => {
    let callback: IntersectionObserverCallback | undefined;
    const unobserve = vi.fn();
    const disconnect = vi.fn();
    class FakeIntersectionObserver {
      root = undefined;
      rootMargin = "";
      thresholds = [];
      observe = vi.fn();
      unobserve = unobserve;
      disconnect = disconnect;
      takeRecords = () => [];
      constructor(onIntersect: IntersectionObserverCallback) {
        callback = onIntersect;
      }
    }
    vi.stubGlobal("IntersectionObserver", FakeIntersectionObserver);

    const item = makeItem({
      type: MediaType.Video,
      fileName: "clip.mp4",
      filePath: "Alerts/clip.mp4",
    });
    render(<MediaInfoThumbnail item={item} />);

    expect(screen.queryByTestId(`media-thumbnail-video-${item.id}`)).toBeNull();

    act(() => {
      callback?.(
        [
          {
            isIntersecting: true,
          } as IntersectionObserverEntry,
        ],
        {} as IntersectionObserver
      );
    });

    const video = screen.getByTestId(
      `media-thumbnail-video-${item.id}`
    ) as HTMLVideoElement;
    expect(video.getAttribute("src")).toBe(
      `/api/MediaInfoApi/${item.id}/file#t=0.1`
    );
    expect(video.muted).toBe(true);
    expect(video.getAttribute("playsinline")).not.toBeNull();
    expect(video.getAttribute("preload")).toBe("metadata");
    expect(unobserve).toHaveBeenCalled();
    expect(disconnect).toHaveBeenCalled();
  });

  it("без IntersectionObserver видео рендерится сразу", () => {
    vi.stubGlobal("IntersectionObserver", undefined);

    const item = makeItem({ type: MediaType.Video });
    render(<MediaInfoThumbnail item={item} />);

    expect(screen.getByTestId(`media-thumbnail-video-${item.id}`)).toBeTruthy();
  });

  it.each([MediaType.Audio, MediaType.Voice])(
    "для типа %s показывает иконку звука без загрузки медиа",
    type => {
      const item = makeItem({ type });
      render(<MediaInfoThumbnail item={item} />);

      const icon = screen.getByTestId(`media-thumbnail-icon-${item.id}`);
      expect(icon.querySelector(".anticon-sound")).not.toBeNull();
      expect(
        screen.queryByTestId(`media-thumbnail-image-${item.id}`)
      ).toBeNull();
      expect(
        screen.queryByTestId(`media-thumbnail-video-${item.id}`)
      ).toBeNull();
    }
  );

  it("при ошибке загрузки изображения показывает иконку-заглушку", () => {
    const item = makeItem({ type: MediaType.Image });
    render(<MediaInfoThumbnail item={item} />);

    fireEvent.error(screen.getByTestId(`media-thumbnail-image-${item.id}`));

    expect(screen.queryByTestId(`media-thumbnail-image-${item.id}`)).toBeNull();
    const icon = screen.getByTestId(`media-thumbnail-icon-${item.id}`);
    expect(icon.querySelector(".anticon-file-image")).not.toBeNull();
  });

  it("повторяет загрузку изображения после смены пути к файлу", () => {
    const item = makeItem({
      type: MediaType.Image,
      filePath: "/media/broken.png",
    });
    const { rerender } = render(<MediaInfoThumbnail item={item} />);

    fireEvent.error(screen.getByTestId(`media-thumbnail-image-${item.id}`));
    expect(screen.queryByTestId(`media-thumbnail-image-${item.id}`)).toBeNull();
    expect(screen.getByTestId(`media-thumbnail-icon-${item.id}`)).toBeTruthy();

    rerender(
      <MediaInfoThumbnail
        item={{
          ...item,
          fileInfo: { ...item.fileInfo, filePath: "/media/fixed.png" },
        }}
      />
    );

    expect(screen.getByTestId(`media-thumbnail-image-${item.id}`)).toBeTruthy();
  });

  it("при ошибке загрузки видео показывает иконку видео", () => {
    vi.stubGlobal("IntersectionObserver", undefined);
    const item = makeItem({ type: MediaType.Video });
    render(<MediaInfoThumbnail item={item} />);

    fireEvent.error(screen.getByTestId(`media-thumbnail-video-${item.id}`));

    const icon = screen.getByTestId(`media-thumbnail-icon-${item.id}`);
    expect(icon.querySelector(".anticon-video-camera")).not.toBeNull();
  });

  it("неизвестный тип показывает общую иконку", () => {
    const item = makeItem({ type: MediaType.TelegramSticker });
    render(<MediaInfoThumbnail item={item} />);

    const icon = screen.getByTestId(`media-thumbnail-icon-${item.id}`);
    expect(icon.querySelector(".anticon-file")).not.toBeNull();
  });
});
