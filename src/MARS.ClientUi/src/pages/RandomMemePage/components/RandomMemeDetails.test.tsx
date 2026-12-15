import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const api = vi.hoisted(() => ({
  file: vi.fn(),
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();

  return {
    ...actual,
    RandomMeme: class {
      randomMemeFileDetail = api.file;
    },
  };
});

import RandomMemeDetails, {
  RandomMemeOrderDetails,
  RandomMemeTypeDetails,
} from "./RandomMemeDetails";

const memeType = {
  id: 3,
  name: "Коты",
  folderPath: "/random_meme/cats",
};

const memeOrder = (overrides: Record<string, unknown> = {}) =>
  ({
    id: "12345678-90ab-cdef-1234-567890abcdef",
    order: 5,
    filePath: "/random_meme/cats/cat.png",
    memeTypeId: 3,
    type: memeType,
    ...overrides,
  }) as never;

function callbacks() {
  return {
    onBack: vi.fn(),
    onEdit: vi.fn(),
    onDelete: vi.fn(),
    onRefresh: vi.fn(),
  };
}

beforeEach(() => {
  api.file.mockReset();
  api.file.mockResolvedValue({ data: {} });
  vi.spyOn(console, "error").mockImplementation(() => {});
});

describe("RandomMemeTypeDetails", () => {
  it("renders type info and fires all header actions", async () => {
    const user = userEvent.setup();
    const props = callbacks();
    render(
      <Providers>
        <RandomMemeTypeDetails
          memeType={memeType as never}
          isLoading={false}
          {...props}
        />
      </Providers>
    );

    expect(screen.getByRole("heading", { name: "Тип мема" })).toBeTruthy();
    expect(screen.getByText("/random_meme/cats")).toBeTruthy();
    expect(api.file).not.toHaveBeenCalled();

    await user.click(screen.getByRole("button", { name: "Назад к списку" }));
    await user.click(screen.getByRole("button", { name: /Обновить/ }));
    await user.click(screen.getByRole("button", { name: /Изменить/ }));
    await user.click(screen.getByRole("button", { name: /Удалить/ }));

    expect(props.onBack).toHaveBeenCalledTimes(1);
    expect(props.onRefresh).toHaveBeenCalledTimes(1);
    expect(props.onEdit).toHaveBeenCalledTimes(1);
    expect(props.onDelete).toHaveBeenCalledTimes(1);
  });

  it("disables refresh while loading", () => {
    const props = callbacks();
    render(
      <Providers>
        <RandomMemeTypeDetails
          memeType={memeType as never}
          isLoading
          {...props}
        />
      </Providers>
    );

    expect(
      (screen.getByRole("button", { name: /Обновить/ }) as HTMLButtonElement)
        .disabled
    ).toBe(true);
  });
});

describe("RandomMemeOrderDetails", () => {
  it("shows the loading state", () => {
    render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={memeOrder()}
          isLoading
          {...callbacks()}
        />
      </Providers>
    );

    expect(screen.getByText("Загрузка деталей...")).toBeTruthy();
  });

  it("shows a not-found warning with a back button when order is missing", async () => {
    const user = userEvent.setup();
    const props = callbacks();
    render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={undefined as never}
          isLoading={false}
          {...props}
        />
      </Providers>
    );

    expect(screen.getByText("Элемент не найден")).toBeTruthy();
    await user.click(
      screen.getByRole("button", { name: /Вернуться к списку/ })
    );
    expect(props.onBack).toHaveBeenCalledTimes(1);
    expect(api.file).not.toHaveBeenCalled();
  });

  it("loads and renders an image, toggles visibility and fires header actions", async () => {
    const user = userEvent.setup();
    const props = callbacks();
    render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={memeOrder()}
          isLoading={false}
          {...props}
        />
      </Providers>
    );

    const image = await screen.findByAltText("Мем #5");
    expect(image).toHaveAttribute(
      "src",
      "/api/RandomMeme/file/12345678-90ab-cdef-1234-567890abcdef"
    );
    // main упростил загрузку: файл не префетчится запросом, URL строится сразу
    expect(api.file).not.toHaveBeenCalled();
    expect(screen.getByText("Коты · #3")).toBeTruthy();
    expect(screen.getByText("PNG")).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Скрыть" }));
    expect(screen.queryByAltText("Мем #5")).toBeNull();
    expect(screen.getByText("Медиа файл скрыт")).toBeTruthy();

    await user.click(
      screen.getByRole("button", { name: "Показать медиа файл" })
    );
    expect(await screen.findByAltText("Мем #5")).toBeTruthy();

    // Header actions (media refresh is the second "Обновить" button).
    await user.click(screen.getByRole("button", { name: /Изменить/ }));
    await user.click(screen.getByRole("button", { name: /Удалить/ }));
    await user.click(screen.getByRole("button", { name: "Назад к списку" }));
    await user.click(screen.getAllByRole("button", { name: /Обновить/ })[0]!);
    expect(props.onEdit).toHaveBeenCalledTimes(1);
    expect(props.onDelete).toHaveBeenCalledTimes(1);
    expect(props.onBack).toHaveBeenCalledTimes(1);
    expect(props.onRefresh).toHaveBeenCalledTimes(1);

    // Media refresh переустанавливает URL медиа (без запроса к API).
    await user.click(screen.getAllByRole("button", { name: /Обновить/ })[1]!);
    expect(screen.getByAltText("Мем #5")).toBeTruthy();
    expect(api.file).not.toHaveBeenCalled();
  });

  it("opens the file in a new tab and downloads it", async () => {
    const user = userEvent.setup();
    const open = vi.fn();
    vi.stubGlobal("open", open);
    const linkClick = vi
      .spyOn(HTMLAnchorElement.prototype, "click")
      .mockImplementation(() => {});

    render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={memeOrder()}
          isLoading={false}
          {...callbacks()}
        />
      </Providers>
    );
    await screen.findByAltText("Мем #5");

    await user.click(
      screen.getByRole("button", { name: /Открыть в новой вкладке/ })
    );
    expect(open).toHaveBeenCalledWith(
      "/api/RandomMeme/file/12345678-90ab-cdef-1234-567890abcdef",
      "_blank"
    );

    await user.click(screen.getByRole("button", { name: /Скачать/ }));
    expect(linkClick).toHaveBeenCalled();

    vi.unstubAllGlobals();
  });

  it("renders a video element for video files and an error state on broken video", async () => {
    render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={memeOrder({ filePath: "/random_meme/cats/clip.mp4" })}
          isLoading={false}
          {...callbacks()}
        />
      </Providers>
    );

    const video = await waitFor(() => {
      const element = document.querySelector("video");
      expect(element).toBeTruthy();
      return element!;
    });
    expect(video).toHaveAttribute(
      "src",
      "/api/RandomMeme/file/12345678-90ab-cdef-1234-567890abcdef"
    );

    video.dispatchEvent(new Event("error", { bubbles: true }));
    expect(await screen.findByText("Не удалось загрузить видео")).toBeTruthy();
  });

  it("renders an audio element for audio files", async () => {
    render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={memeOrder({ filePath: "/random_meme/cats/sound.mp3" })}
          isLoading={false}
          {...callbacks()}
        />
      </Providers>
    );

    await waitFor(() => {
      expect(document.querySelector("audio")).toBeTruthy();
    });
  });

  it("shows unsupported-type message and an open button for unknown extensions", async () => {
    const user = userEvent.setup();
    const open = vi.fn();
    vi.stubGlobal("open", open);

    render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={memeOrder({ filePath: "/random_meme/cats/archive.zip" })}
          isLoading={false}
          {...callbacks()}
        />
      </Providers>
    );

    expect(await screen.findByText(/Неподдерживаемый тип файла:/)).toBeTruthy();
    await user.click(screen.getByRole("button", { name: /Открыть файл/ }));
    expect(open).toHaveBeenCalledWith(
      "/api/RandomMeme/file/12345678-90ab-cdef-1234-567890abcdef",
      "_blank"
    );
    vi.unstubAllGlobals();
  });

  it("shows the load error on image error and retries via loadMemeMedia", async () => {
    const user = userEvent.setup();

    render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={memeOrder()}
          isLoading={false}
          {...callbacks()}
        />
      </Providers>
    );

    const image = await screen.findByAltText("Мем #5");
    fireEvent.error(image);
    expect(await screen.findByText("Ошибка загрузки медиа файла")).toBeTruthy();
    expect(screen.getByText("Не удалось загрузить изображение")).toBeTruthy();

    await user.click(screen.getByRole("button", { name: /Попробовать снова/ }));
    expect(await screen.findByAltText("Мем #5")).toBeTruthy();
  });

  it("ошибка видео показывает «Не удалось загрузить видео»", async () => {
    const { container } = render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={memeOrder({ filePath: "/random_meme/cats/clip.mp4" })}
          isLoading={false}
          {...callbacks()}
        />
      </Providers>
    );

    const video = await waitFor(() => {
      const element = container.querySelector("video");
      if (!element) throw new Error("video not rendered yet");
      return element;
    });
    fireEvent.error(video);
    expect(await screen.findByText("Не удалось загрузить видео")).toBeTruthy();
  });

  it("shows an image error when the rendered image fails to load", async () => {
    render(
      <Providers>
        <RandomMemeOrderDetails
          memeOrder={memeOrder()}
          isLoading={false}
          {...callbacks()}
        />
      </Providers>
    );

    const image = await screen.findByAltText("Мем #5");
    image.dispatchEvent(new Event("error", { bubbles: true }));

    expect(
      await screen.findByText("Не удалось загрузить изображение")
    ).toBeTruthy();
  });

  it("dispatches to the type details when given a memeType through the default export", () => {
    render(
      <Providers>
        <RandomMemeDetails
          memeType={memeType as never}
          isLoading={false}
          {...callbacks()}
        />
      </Providers>
    );

    expect(screen.getByRole("heading", { name: "Тип мема" })).toBeTruthy();
  });
});
