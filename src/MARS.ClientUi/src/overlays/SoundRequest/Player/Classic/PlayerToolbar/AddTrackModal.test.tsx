import "@testing-library/jest-dom/vitest";

import { act, fireEvent, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const hookMocks = vi.hoisted(() => ({
  search: vi.fn(),
  addTrack: vi.fn(),
}));

vi.mock("./hooks", () => ({
  useAddTrackModal: () => hookMocks,
}));

import { renderWithProviders } from "@/tests/renderWithProviders";

import { AddTrackModal } from "./AddTrackModal";
import { formatResultDuration, isDirectTrackInput } from "./addTrackSearch";
import { useAddTrackModalStore } from "./stores/useAddTrackModalStore";

const searchResult = {
  videoId: "dQw4w9WgXcQ",
  title: "Never Gonna Give You Up",
  author: "Rick Astley",
  durationSeconds: 213,
  thumbnailUrl: "https://example.test/thumb.jpg",
  url: "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
};

function renderModal() {
  return renderWithProviders(<AddTrackModal />);
}

describe("AddTrackModal: поиск и выбор трека", () => {
  beforeEach(() => {
    hookMocks.search.mockReset();
    hookMocks.addTrack.mockReset();
    useAddTrackModalStore.setState({ isOpen: true });
  });

  afterEach(() => {
    useAddTrackModalStore.setState({ isOpen: false });
  });

  it("ищет по Enter, показывает результат и добавляет его videoId", async () => {
    const user = userEvent.setup();
    hookMocks.search.mockResolvedValue({
      results: [searchResult],
    });
    hookMocks.addTrack.mockResolvedValue(true);

    renderModal();

    const input = screen.getByTestId("input-add-track-query");
    await user.type(input, "never gonna{Enter}");

    await waitFor(() =>
      expect(hookMocks.search).toHaveBeenCalledWith("never gonna", {
        signal: expect.any(AbortSignal),
      })
    );

    const result = await screen.findByTestId("add-track-search-result");
    expect(result).toHaveTextContent("Never Gonna Give You Up");
    expect(result).toHaveTextContent("Rick Astley");
    expect(result).toHaveTextContent("3:33");

    await user.click(result);

    await waitFor(() =>
      expect(hookMocks.addTrack).toHaveBeenCalledWith("dQw4w9WgXcQ")
    );
    await waitFor(() =>
      expect(useAddTrackModalStore.getState().isOpen).toBe(false)
    );
  });

  it("показывает пустое состояние с текстом запроса", async () => {
    const user = userEvent.setup();
    hookMocks.search.mockResolvedValue({ results: [] });

    renderModal();

    await user.type(
      screen.getByTestId("input-add-track-query"),
      "очень редкий трек"
    );
    await user.click(screen.getByTestId("button-add-track-submit"));

    const empty = await screen.findByTestId("add-track-search-empty");
    expect(empty).toHaveTextContent("«очень редкий трек»");
    expect(empty).toHaveTextContent("ничего не найдено");
  });

  it("показывает состояние загрузки, пока идёт поиск", async () => {
    const user = userEvent.setup();
    let resolveSearch: (value: {
      results: (typeof searchResult)[];
    }) => void = () => {};
    hookMocks.search.mockReturnValue(
      new Promise(resolve => {
        resolveSearch = resolve;
      })
    );

    renderModal();

    await user.type(screen.getByTestId("input-add-track-query"), "nightcall");
    await user.click(screen.getByTestId("button-add-track-submit"));

    expect(
      await screen.findByTestId("add-track-search-loading")
    ).toBeInTheDocument();

    resolveSearch({ results: [] });

    await waitFor(() =>
      expect(
        screen.queryByTestId("add-track-search-loading")
      ).not.toBeInTheDocument()
    );
  });

  it("показывает ошибку поиска и не закрывает модалку", async () => {
    const user = userEvent.setup();
    hookMocks.search.mockResolvedValue({
      results: [],
      error: "Поиск временно недоступен",
    });

    renderModal();

    await user.type(screen.getByTestId("input-add-track-query"), "nightcall");
    await user.click(screen.getByTestId("button-add-track-submit"));

    const error = await screen.findByTestId("add-track-search-error");
    expect(error).toHaveTextContent("Поиск временно недоступен");
    expect(useAddTrackModalStore.getState().isOpen).toBe(true);
  });

  it("показывает ошибку добавления и оставляет выбор открытым", async () => {
    const user = userEvent.setup();
    hookMocks.search.mockResolvedValue({
      results: [searchResult],
    });
    hookMocks.addTrack.mockResolvedValue(false);

    renderModal();

    await user.type(screen.getByTestId("input-add-track-query"), "nightcall");
    await user.click(screen.getByTestId("button-add-track-submit"));
    await user.click(await screen.findByTestId("add-track-search-result"));

    const error = await screen.findByTestId("add-track-add-error");
    expect(error).toHaveTextContent("Не удалось добавить трек");
    expect(useAddTrackModalStore.getState().isOpen).toBe(true);
  });

  it("автоматически ищет по названию после паузы ввода", async () => {
    const user = userEvent.setup();
    hookMocks.search.mockResolvedValue({
      results: [searchResult],
    });

    renderModal();

    await user.type(screen.getByTestId("input-add-track-query"), "nightcall");

    await waitFor(
      () =>
        expect(hookMocks.search).toHaveBeenCalledWith("nightcall", {
          signal: expect.any(AbortSignal),
        }),
      { timeout: 1500 }
    );
    expect(
      await screen.findByTestId("add-track-search-result")
    ).toHaveTextContent("Never Gonna Give You Up");
    expect(hookMocks.addTrack).not.toHaveBeenCalled();
  });

  it("запускает автопоиск через 700 мс после ввода", () => {
    vi.useFakeTimers();
    try {
      hookMocks.search.mockResolvedValue({ results: [searchResult] });
      renderModal();

      fireEvent.change(screen.getByTestId("input-add-track-query"), {
        target: { value: "nightcall" },
      });

      act(() => {
        vi.advanceTimersByTime(699);
      });
      expect(hookMocks.search).not.toHaveBeenCalled();

      act(() => {
        vi.advanceTimersByTime(1);
      });
      expect(hookMocks.search).toHaveBeenCalledWith("nightcall", {
        signal: expect.any(AbortSignal),
      });
    } finally {
      vi.useRealTimers();
    }
  });

  it("не запускает автопоиск для одного символа", () => {
    vi.useFakeTimers();
    try {
      renderModal();

      fireEvent.change(screen.getByTestId("input-add-track-query"), {
        target: { value: "n" },
      });
      act(() => {
        vi.advanceTimersByTime(800);
      });

      expect(hookMocks.search).not.toHaveBeenCalled();
    } finally {
      vi.useRealTimers();
    }
  });

  it("явный поиск работает для одного символа", async () => {
    const user = userEvent.setup();
    hookMocks.search.mockResolvedValue({ results: [searchResult] });

    renderModal();

    await user.type(screen.getByTestId("input-add-track-query"), "n");
    await user.click(screen.getByTestId("button-add-track-submit"));

    await waitFor(() =>
      expect(hookMocks.search).toHaveBeenCalledWith("n", {
        signal: expect.any(AbortSignal),
      })
    );
  });

  it("оставляет старые результаты кликабельными и показывает лоадер во время нового поиска", async () => {
    const user = userEvent.setup();
    hookMocks.search
      .mockResolvedValueOnce({ results: [searchResult] })
      .mockReturnValueOnce(new Promise(() => {}));
    hookMocks.addTrack.mockResolvedValue(true);

    renderModal();

    const input = screen.getByTestId("input-add-track-query");
    fireEvent.change(input, { target: { value: "nightcall" } });
    fireEvent.click(screen.getByTestId("button-add-track-submit"));
    await screen.findByTestId("add-track-search-result");

    fireEvent.change(input, { target: { value: "nightcall remix" } });
    fireEvent.click(screen.getByTestId("button-add-track-submit"));

    expect(
      await screen.findByTestId("add-track-search-loading")
    ).toHaveTextContent("Поиск…");
    const oldResult = screen.getByTestId("add-track-search-result");
    expect(oldResult).toBeInTheDocument();
    expect(oldResult).toBeEnabled();

    await user.click(oldResult);

    await waitFor(() =>
      expect(hookMocks.addTrack).toHaveBeenCalledWith("dQw4w9WgXcQ")
    );
  });

  it("отменяет прошлый запрос при вводе и не показывает его ошибку поверх нового", async () => {
    const first = Promise.withResolvers<{ results: []; error: string }>();
    const second = Promise.withResolvers<{
      results: (typeof searchResult)[];
    }>();
    const firstSignal = { current: undefined as AbortSignal | undefined };
    const secondSignal = { current: undefined as AbortSignal | undefined };

    hookMocks.search
      .mockImplementationOnce(
        (
          _query: string,
          options: { signal?: AbortSignal }
        ): Promise<{ results: []; error: string }> => {
          firstSignal.current = options.signal;
          return first.promise;
        }
      )
      .mockImplementationOnce(
        (
          _query: string,
          options: { signal?: AbortSignal }
        ): Promise<{ results: (typeof searchResult)[] }> => {
          secondSignal.current = options.signal;
          return second.promise;
        }
      );

    renderModal();

    const input = screen.getByTestId("input-add-track-query");
    fireEvent.change(input, { target: { value: "nightcall" } });
    fireEvent.click(screen.getByTestId("button-add-track-submit"));
    expect(firstSignal.current).toBeDefined();

    fireEvent.change(input, { target: { value: "other track" } });
    expect(firstSignal.current?.aborted).toBe(true);

    fireEvent.click(screen.getByTestId("button-add-track-submit"));
    expect(secondSignal.current).toBeDefined();
    expect(secondSignal.current?.aborted).toBe(false);

    act(() => {
      first.resolve({ results: [], error: "старая ошибка" });
    });
    expect(screen.queryByTestId("add-track-search-error")).toBeNull();
    expect(screen.getByTestId("add-track-search-loading")).toBeInTheDocument();

    act(() => {
      second.resolve({ results: [searchResult] });
    });
    expect(
      await screen.findByTestId("add-track-search-result")
    ).toHaveTextContent("Never Gonna Give You Up");
    expect(screen.queryByTestId("add-track-search-error")).toBeNull();
  });

  it("отменяет активный поиск при закрытии", async () => {
    const signals: AbortSignal[] = [];
    hookMocks.search.mockImplementation(
      (_query: string, options: { signal?: AbortSignal }) => {
        if (options.signal) {
          signals.push(options.signal);
        }
        return new Promise(() => {});
      }
    );

    renderModal();
    const input = screen.getByTestId("input-add-track-query");

    fireEvent.change(input, { target: { value: "nightcall" } });
    fireEvent.click(screen.getByTestId("button-add-track-submit"));
    expect(signals[0]?.aborted).toBe(false);

    fireEvent.click(screen.getByTestId("button-add-track-cancel"));
    expect(signals[0]?.aborted).toBe(true);
  });

  it("отменяет активный поиск при размонтировании", async () => {
    const signals: AbortSignal[] = [];
    hookMocks.search.mockImplementation(
      (_query: string, options: { signal?: AbortSignal }) => {
        if (options.signal) {
          signals.push(options.signal);
        }
        return new Promise(() => {});
      }
    );

    const { unmount } = renderModal();
    const input = screen.getByTestId("input-add-track-query");

    fireEvent.change(input, { target: { value: "nightcall" } });
    fireEvent.click(screen.getByTestId("button-add-track-submit"));
    expect(signals[0]?.aborted).toBe(false);

    unmount();
    expect(signals[0]?.aborted).toBe(true);
  });

  it("очищает результаты при пустом поле", async () => {
    const user = userEvent.setup();
    hookMocks.search.mockResolvedValue({ results: [searchResult] });

    renderModal();

    const input = screen.getByTestId("input-add-track-query");
    await user.type(input, "nightcall");
    await user.click(screen.getByTestId("button-add-track-submit"));
    await screen.findByTestId("add-track-search-result");

    fireEvent.change(input, { target: { value: "" } });

    expect(screen.queryByTestId("add-track-search-result")).toBeNull();
  });

  it("не запускает автопоиск для прямой ссылки", () => {
    vi.useFakeTimers();
    try {
      const url = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";
      hookMocks.addTrack.mockResolvedValue(true);

      renderModal();

      fireEvent.change(screen.getByTestId("input-add-track-query"), {
        target: { value: url },
      });
      act(() => {
        vi.advanceTimersByTime(800);
      });

      expect(hookMocks.search).not.toHaveBeenCalled();
    } finally {
      vi.useRealTimers();
    }
  });

  it("не показывает пустое состояние старого запроса после смены ввода", async () => {
    hookMocks.search
      .mockResolvedValueOnce({ results: [] })
      .mockReturnValueOnce(new Promise(() => {}));

    renderModal();

    const input = screen.getByTestId("input-add-track-query");
    fireEvent.change(input, { target: { value: "old query" } });
    fireEvent.click(screen.getByTestId("button-add-track-submit"));
    expect(
      await screen.findByTestId("add-track-search-empty")
    ).toHaveTextContent("«old query»");

    fireEvent.change(input, { target: { value: "new query" } });
    expect(screen.queryByTestId("add-track-search-empty")).toBeNull();

    fireEvent.click(screen.getByTestId("button-add-track-submit"));
    expect(
      await screen.findByTestId("add-track-search-loading")
    ).toBeInTheDocument();
    expect(screen.queryByTestId("add-track-search-empty")).toBeNull();
  });

  it("добавляет прямую ссылку без поиска", async () => {
    const user = userEvent.setup();
    const url = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";
    hookMocks.addTrack.mockResolvedValue(true);

    renderModal();

    await user.type(screen.getByTestId("input-add-track-query"), url);
    expect(screen.getByTestId("button-add-track-submit")).toHaveTextContent(
      "Добавить"
    );

    await user.click(screen.getByTestId("button-add-track-submit"));

    await waitFor(() => expect(hookMocks.addTrack).toHaveBeenCalledWith(url));
    expect(hookMocks.search).not.toHaveBeenCalled();
  });

  it("добавляет видео-ID без поиска", async () => {
    const user = userEvent.setup();
    hookMocks.addTrack.mockResolvedValue(true);

    renderModal();

    await user.type(screen.getByTestId("input-add-track-query"), "dQw4w9WgXcQ");
    await user.click(screen.getByTestId("button-add-track-submit"));

    await waitFor(() =>
      expect(hookMocks.addTrack).toHaveBeenCalledWith("dQw4w9WgXcQ")
    );
    expect(hookMocks.search).not.toHaveBeenCalled();
  });
});

describe("AddTrackModal: закрытие и submit формы", () => {
  beforeEach(() => {
    hookMocks.search.mockReset();
    hookMocks.addTrack.mockReset();
    useAddTrackModalStore.setState({ isOpen: true });
  });

  afterEach(() => {
    useAddTrackModalStore.setState({ isOpen: false });
  });

  it("кнопка «Отмена» закрывает модалку и отменяет отложенный поиск", () => {
    vi.useFakeTimers();
    try {
      renderModal();

      fireEvent.change(screen.getByTestId("input-add-track-query"), {
        target: { value: "nightcall" },
      });
      fireEvent.click(screen.getByTestId("button-add-track-cancel"));

      act(() => {
        vi.advanceTimersByTime(800);
      });

      expect(useAddTrackModalStore.getState().isOpen).toBe(false);
      expect(hookMocks.search).not.toHaveBeenCalled();
      expect(hookMocks.addTrack).not.toHaveBeenCalled();
    } finally {
      vi.useRealTimers();
    }
  });

  it("submit формы не перезагружает страницу (onSubmitCapture)", async () => {
    const user = userEvent.setup();
    renderModal();

    const input = screen.getByTestId("input-add-track-query");
    await user.type(input, "nightcall");
    const form = input.closest("form");
    expect(form).toBeTruthy();
    fireEvent.submit(form!);
    // Поиск submit-формы не запускает: его запускает только кнопка/Enter.
    expect(hookMocks.search).not.toHaveBeenCalled();
  });
});

describe("AddTrackModal: вспомогательные функции", () => {
  it("распознаёт ссылки и видео-ID как прямой ввод", () => {
    expect(isDirectTrackInput("dQw4w9WgXcQ")).toBe(true);
    expect(isDirectTrackInput("https://youtu.be/dQw4w9WgXcQ")).toBe(true);
    expect(isDirectTrackInput("never gonna give you up")).toBe(false);
    expect(isDirectTrackInput(" ".repeat(3))).toBe(false);
  });

  it("форматирует длительность результата", () => {
    expect(formatResultDuration(213)).toBe("3:33");
    expect(formatResultDuration(3675)).toBe("1:01:15");
    expect(formatResultDuration(0)).toBe("0:00");
    expect(formatResultDuration(NaN)).toBe("0:00");
  });
});
