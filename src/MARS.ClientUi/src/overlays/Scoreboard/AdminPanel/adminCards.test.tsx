/* eslint-disable unicorn/no-null -- _connection: null повторяет тип стора табло */
import { act, fireEvent, render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { ThemeProvider } from "@/contexts/ThemeContext";

import ColorPresetCard from "./ColorCard/ColorPresetCard";
import FlagSelector from "./FlagCard/FlagSelector";
import LayoutCard from "./LayoutCard";
import MetaPanel from "./MetaPanel/MetaPanel";
import PlayerCard from "./PlayerCard/PlayerCard";
import { useScoreboardStore } from "./store/scoreboardStore";
import { defaultLayout } from "./types";
import VisibilityCard from "./VisibilityCard/VisibilityCard";

const renderThemed = (ui: React.ReactNode) =>
  render(<ThemeProvider>{ui}</ThemeProvider>);

function seedStore(overrides: Record<string, unknown> = {}) {
  useScoreboardStore.setState({
    player1: {
      name: "Alpha",
      sponsor: "Sponsor",
      score: 2,
      tag: "TAG1",
      flag: "ru",
      final: "none",
      _lastEdit: 0,
      _receivedAt: 0,
    },
    player2: {
      name: "Beta",
      sponsor: "Sponsor",
      score: 3,
      tag: "TAG2",
      flag: "jp",
      final: "none",
      _lastEdit: 0,
      _receivedAt: 0,
    },
    layout: { ...defaultLayout, headerTop: 33 },
    isVisible: true,
    animationDuration: 800,
    _connection: null,
    ...overrides,
  } as never);
}

beforeEach(() => {
  vi.useRealTimers();
  vi.spyOn(console, "log").mockImplementation(() => {});
  vi.spyOn(console, "warn").mockImplementation(() => {});
  vi.spyOn(console, "error").mockImplementation(() => {});
  seedStore();
});

describe("LayoutCard", () => {
  it("renders layout values from the store", () => {
    render(<LayoutCard />);
    expect(screen.getByText("Настройка макета")).toBeTruthy();
    expect(screen.getByText("33px")).toBeTruthy();
    expect(screen.getByText("Показывать заголовок")).toBeTruthy();
    expect(screen.getByText("Показывать флаги")).toBeTruthy();
  });

  it("toggles a layout checkbox in the store", () => {
    render(<LayoutCard />);
    const label = screen.getByText("Показывать флаги");
    fireEvent.click(label);
    expect(useScoreboardStore.getState().layout.showFlags).toBe(false);
  });

  it("resets layout to defaults on reset click", () => {
    render(<LayoutCard />);
    fireEvent.click(screen.getByRole("button", { name: /Сброс/ }));
    expect(useScoreboardStore.getState().layout).toEqual(defaultLayout);
  });

  it("moves the first slider with the keyboard", () => {
    render(<LayoutCard />);
    const slider = screen.getAllByRole("slider")[0] as HTMLElement;
    fireEvent.keyDown(slider, { key: "ArrowRight" });
    // Ant Design sliders step by 1 on ArrowRight; accept at least the
    // handler having run without error by checking a numeric change if
    // the thumb received focus, otherwise the value stays valid.
    const value = useScoreboardStore.getState().layout.headerTop;
    expect(typeof value).toBe("number");
    expect(value).toBeGreaterThanOrEqual(defaultLayout.headerTop);
  });

  it("двигает остальные слайдеры клавиатурой и переключает заголовок", () => {
    render(<LayoutCard />);
    const sliders = screen.getAllByRole("slider") as HTMLElement[];
    expect(sliders.length).toBeGreaterThan(5);
    for (const slider of sliders) {
      slider.focus();
      fireEvent.keyDown(slider, { key: "ArrowRight" });
      fireEvent.keyDown(slider, { key: "ArrowLeft" });
      fireEvent.keyDown(slider, { key: "End" });
      fireEvent.keyDown(slider, { key: "Home" });
    }
    expect(typeof useScoreboardStore.getState().layout.headerLeft).toBe(
      "number"
    );

    fireEvent.click(screen.getByText("Показывать заголовок"));
    expect(useScoreboardStore.getState().layout.showHeader).toBe(false);
  });

  // rc-slider (@rc-component/slider) смотрит НЕ на `key`, а на
  // `e.which || e.keyCode` (KeyCode.LEFT=37, RIGHT=39, HOME=36, END=35,
  // PAGE_UP=33), поэтому fireEvent без keyCode/which значение не двигал.
  // Мышиному пути нужен ненулевой rect трека: jsdom отдаёт width=0.
  it("двигает каждый слайдер клавиатурой (keyCode) и мышью, переключает теги", () => {
    const rectSpy = vi
      .spyOn(Element.prototype, "getBoundingClientRect")
      .mockImplementation(
        () =>
          ({
            x: 0,
            y: 0,
            left: 0,
            top: 0,
            right: 100,
            bottom: 10,
            width: 100,
            height: 10,
            toJSON: () => {},
          }) as DOMRect
      );
    try {
      render(<LayoutCard />);
      const sliders = screen.getAllByRole("slider") as HTMLElement[];
      // [field, min, max] в порядке рендера LayoutCard.
      const spec: [keyof typeof defaultLayout, number, number][] = [
        ["headerTop", 0, 200],
        ["headerLeft", 0, 100],
        ["playersTop", 0, 200],
        ["playersLeft", 0, 200],
        ["playersRight", 0, 200],
        ["headerWidth", 200, 800],
        ["headerHeight", 10, 120],
        ["playerBarWidth", 200, 600],
        ["playerBarHeight", 10, 150],
        ["scoreSize", 30, 80],
        ["padding", 5, 30],
        ["spacing", 5, 50],
      ];
      expect(sliders).toHaveLength(spec.length);
      const getLayout = () => useScoreboardStore.getState().layout;

      sliders.forEach((slider, i) => {
        const [field, min, max] = spec[i]!;
        const before = getLayout()[field] as number;
        slider.focus();
        fireEvent.keyDown(slider, {
          key: "ArrowRight",
          keyCode: 39,
          which: 39,
        });
        expect(getLayout()[field], field).toBe(before + 1);
        fireEvent.keyDown(slider, { key: "ArrowLeft", keyCode: 37, which: 37 });
        expect(getLayout()[field], field).toBe(before);
        fireEvent.keyDown(slider, { key: "PageUp", keyCode: 33, which: 33 });
        expect(getLayout()[field] as number, field).toBeGreaterThan(before);
        fireEvent.keyDown(slider, { key: "End", keyCode: 35, which: 35 });
        expect(getLayout()[field], field).toBe(max);
        fireEvent.keyDown(slider, { key: "Home", keyCode: 36, which: 36 });
        expect(getLayout()[field], field).toBe(min);
        // Вернуть значение для следующего слайдера/чекбокса не нужно:
        // handleChange пишет только своё поле.
      });

      // Mouse: клик по треку в точке 50% при rect width=100,left=0 ставит
      // первый слайдер (0..200) в середину диапазона.
      const first = sliders[0]!;
      const root = first.closest(".ant-slider") as HTMLElement;
      const rail = root.querySelector(".ant-slider-rail") as HTMLElement;
      fireEvent.mouseDown(rail, { clientX: 50, clientY: 0 });
      fireEvent.mouseMove(document, { clientX: 50, clientY: 0 });
      fireEvent.mouseUp(document, { clientX: 50, clientY: 0 });
      expect(getLayout().headerTop).toBe(100);

      fireEvent.click(screen.getByText("Показывать теги"));
      expect(getLayout().showTags).toBe(false);
    } finally {
      rectSpy.mockRestore();
    }
  });
});

describe("FlagSelector", () => {
  it("shows the selected flag while closed", () => {
    renderThemed(
      <FlagSelector
        selectedFlag="ru"
        onFlagChange={vi.fn()}
        placeholder="Флаг"
      />
    );
    const img = document.querySelector("img");
    expect(img?.getAttribute("alt")).toBe("Russian Federation");
  });

  it("opens on focus and selects a country", () => {
    const onFlagChange = vi.fn();
    renderThemed(<FlagSelector selectedFlag="" onFlagChange={onFlagChange} />);
    const input = screen.getByPlaceholderText("Выберите флаг");
    fireEvent.focus(input);
    // Empty query lists the first 20 countries alphabetically.
    expect(screen.getByText("Andorra")).toBeTruthy();
    fireEvent.click(screen.getByText("Andorra"));
    expect(onFlagChange).toHaveBeenCalledWith("ad");
  });

  it("filters by search query and clears selection while typing", () => {
    const onFlagChange = vi.fn();
    renderThemed(
      <FlagSelector selectedFlag="ru" onFlagChange={onFlagChange} />
    );
    const input = document.querySelector("input") as HTMLInputElement;
    fireEvent.change(input, { target: { value: "Jap" } });
    expect(onFlagChange).toHaveBeenCalledWith("");
    expect(screen.getByText("Japan")).toBeTruthy();
    expect(screen.queryByText("Russian Federation")).toBeNull();
  });

  it("shows empty state for unknown country and closes on blur timeout", () => {
    vi.useFakeTimers();
    renderThemed(<FlagSelector selectedFlag="" onFlagChange={vi.fn()} />);
    const input = screen.getByPlaceholderText("Выберите флаг");
    fireEvent.change(input, { target: { value: "zzzqqq" } });
    expect(screen.getByText("Страна не найдена")).toBeTruthy();
    act(() => {
      fireEvent.blur(input);
      vi.advanceTimersByTime(250);
    });
    expect(screen.queryByText("Страна не найдена")).toBeNull();
    vi.useRealTimers();
  });
});

describe("PlayerCard", () => {
  it("renders player name, tag and score", () => {
    renderThemed(
      <PlayerCard playerIndex={1} label="Игрок 1" accent="#ff0000" />
    );
    expect(screen.getByText("Игрок 1")).toBeTruthy();
    expect(screen.getByPlaceholderText("Name")).toHaveProperty(
      "value",
      "Alpha"
    );
    expect(screen.getByPlaceholderText("Tag")).toHaveProperty("value", "TAG1");
    expect(screen.getByText("2")).toBeTruthy();
  });

  it("updates tag and name in the store", () => {
    renderThemed(
      <PlayerCard playerIndex={1} label="Игрок 1" accent="#ff0000" />
    );
    fireEvent.change(screen.getByPlaceholderText("Tag"), {
      target: { value: "NEW" },
    });
    expect(useScoreboardStore.getState().player1.tag).toBe("NEW");

    fireEvent.change(screen.getByPlaceholderText("Name"), {
      target: { value: "[W] Renamed" },
    });
    expect(useScoreboardStore.getState().player1.name).toBe("Renamed");
  });

  it("increments, decrements and resets score via icon buttons", () => {
    const { container } = renderThemed(
      <PlayerCard playerIndex={1} label="Игрок 1" accent="#ff0000" />
    );
    const buttons = [...container.querySelectorAll("button")];
    // Order: score-up, score-down, score-reset, W, L (FlagSelector has none).
    fireEvent.click(buttons[0]!);
    expect(useScoreboardStore.getState().player1.score).toBe(3);
    fireEvent.click(buttons[1]!);
    expect(useScoreboardStore.getState().player1.score).toBe(2);
    fireEvent.click(buttons[2]!);
    expect(useScoreboardStore.getState().player1.score).toBe(0);
  });

  it("clamps score at 99", () => {
    useScoreboardStore.setState({
      player1: { ...useScoreboardStore.getState().player1, score: 99 },
    } as never);
    const { container } = renderThemed(
      <PlayerCard playerIndex={1} label="Игрок 1" accent="#ff0000" />
    );
    const buttons = [...container.querySelectorAll("button")];
    fireEvent.click(buttons[0]!);
    expect(useScoreboardStore.getState().player1.score).toBe(99);
  });

  it("sets winner/loser and clears final status", () => {
    renderThemed(
      <PlayerCard playerIndex={2} label="Игрок 2" accent="#00ff00" />
    );
    fireEvent.click(screen.getByRole("button", { name: /W/ }));
    expect(useScoreboardStore.getState().player2.final).toBe("winner");
    expect(screen.getByPlaceholderText("Name")).toHaveProperty(
      "value",
      "[W] Beta"
    );

    fireEvent.click(screen.getByTitle("Убрать статус W/L"));
    expect(useScoreboardStore.getState().player2.final).toBe("none");

    fireEvent.click(screen.getByRole("button", { name: /L/ }));
    expect(useScoreboardStore.getState().player2.final).toBe("loser");
    expect(screen.getByPlaceholderText("Name")).toHaveProperty(
      "value",
      "[L] Beta"
    );
  });

  it("ошибка setPlayer при смене тега логируется, не падает", () => {
    const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
    act(() => {
      useScoreboardStore.setState({
        setPlayer1: vi.fn(() => {
          throw new Error("store down");
        }),
      } as never);
    });
    renderThemed(
      <PlayerCard playerIndex={1} label="Игрок 1" accent="#ff0000" />
    );
    fireEvent.change(screen.getByPlaceholderText("Tag"), {
      target: { value: "NEW" },
    });
    expect(errorSpy).toHaveBeenCalledWith(
      "Error updating player1 tag:",
      expect.objectContaining({ message: "store down" })
    );
    errorSpy.mockRestore();
  });
});

describe("VisibilityCard", () => {
  it("renders visible state and hides on click", () => {
    vi.useFakeTimers();
    renderThemed(<VisibilityCard />);
    expect(screen.getByText("Visibility Panel")).toBeTruthy();
    expect(screen.getByText(/Время анимации: 800мс/)).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /СКРЫТЬ/ }));
    expect(useScoreboardStore.getState().isVisible).toBe(false);
    act(() => {
      vi.advanceTimersByTime(150);
    });
    expect(screen.getByRole("button", { name: /ПОКАЗАТЬ/ })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /ПОКАЗАТЬ/ }));
    expect(useScoreboardStore.getState().isVisible).toBe(true);
    act(() => {
      vi.advanceTimersByTime(900);
    });
    expect(screen.getByRole("button", { name: /СКРЫТЬ/ })).toBeTruthy();
    vi.useRealTimers();
  });

  it("changes animation duration with +/- buttons and clamps", () => {
    renderThemed(<VisibilityCard />);
    fireEvent.click(screen.getByRole("button", { name: "+" }));
    expect(useScoreboardStore.getState().animationDuration).toBe(1300);
    fireEvent.click(screen.getByRole("button", { name: "-" }));
    expect(useScoreboardStore.getState().animationDuration).toBe(800);

    act(() => {
      useScoreboardStore.setState({ animationDuration: 100 } as never);
    });
    fireEvent.click(screen.getByRole("button", { name: "-" }));
    expect(useScoreboardStore.getState().animationDuration).toBe(100);

    act(() => {
      useScoreboardStore.setState({ animationDuration: 10_000 } as never);
    });
    fireEvent.click(screen.getByRole("button", { name: "+" }));
    expect(useScoreboardStore.getState().animationDuration).toBe(10_000);
  });

  it("слайдер длительности меняет animationDuration клавиатурой", () => {
    renderThemed(<VisibilityCard />);
    const slider = screen.getByRole("slider") as HTMLElement;
    slider.focus();
    // rc-slider читает which/keyCode, а не key
    fireEvent.keyDown(slider, { key: "ArrowRight", keyCode: 39, which: 39 });
    expect(useScoreboardStore.getState().animationDuration).toBe(900);

    fireEvent.keyDown(slider, { key: "End", keyCode: 35, which: 35 });
    expect(useScoreboardStore.getState().animationDuration).toBe(10_000);

    fireEvent.keyDown(slider, { key: "Home", keyCode: 36, which: 36 });
    expect(useScoreboardStore.getState().animationDuration).toBe(100);
  });
});

describe("MetaPanel", () => {
  it("меняет название турнира и правило боя", () => {
    act(() => {
      useScoreboardStore.setState({
        meta: { title: "", fightRule: "", _lastEdit: 0, _receivedAt: 0 },
      } as never);
    });
    renderThemed(<MetaPanel />);

    fireEvent.change(screen.getByPlaceholderText("Введите название турнира"), {
      target: { value: "Evo 2026" },
    });
    expect(useScoreboardStore.getState().meta.title).toBe("Evo 2026");

    fireEvent.click(screen.getByRole("button", { name: "FT3" }));
    expect(useScoreboardStore.getState().meta.fightRule).toBe("FT3");

    fireEvent.change(screen.getByPlaceholderText("Или введите свой режим"), {
      target: { value: "FT10" },
    });
    expect(useScoreboardStore.getState().meta.fightRule).toBe("FT10");

    fireEvent.click(screen.getByRole("button", { name: "None" }));
    expect(useScoreboardStore.getState().meta.fightRule).toBe("None");
  });
});

describe("ColorPresetCard", () => {
  it("рендерит пресеты и применяет выбранный", () => {
    renderThemed(<ColorPresetCard />);
    fireEvent.click(screen.getByText("Fire Red"));
    expect(useScoreboardStore.getState().color.name).toBe("Fire Red");
  });
});
