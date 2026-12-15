import { fireEvent, render, screen } from "@testing-library/react";
import { createRef, createElement } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const stub = vi.hoisted(() => ({
  calls: [] as Array<Record<string, unknown>>,
}));

vi.mock("@/shared/utils/reactRoulettePro", () => ({
  RoulettePro: (properties: Record<string, unknown>) => {
    stub.calls.push(properties);
    const onPrizeDefined = properties.onPrizeDefined as
      | (() => void)
      | undefined;
    const prizeItemRenderFunction = properties.prizeItemRenderFunction as
      | ((prize: { id: string; text: string }) => unknown)
      | undefined;
    return (
      <div data-testid="roulette-pro" onClick={() => onPrizeDefined?.()}>
        {prizeItemRenderFunction
          ? (prizeItemRenderFunction({ id: "p1", text: "Приз" }) as never)
          : null}
      </div>
    );
  },
}));

import RouletteGroupList from "./RouletteGroupList";

const group = (overrides: Record<string, unknown> = {}) =>
  ({
    prizes: [{ id: "p1", text: "Приз" }],
    prizeIndex: 0,
    hasWinner: false,
    isReversed: false,
    ...overrides,
  }) as never;

function renderList(
  groups: unknown[],
  opacities: number[],
  extra: Record<string, unknown> = {}
) {
  const callbacks = {
    onPrizeDefined: vi.fn(),
    onOthersFaded: vi.fn(),
    onWinnerFaded: vi.fn(),
    ...extra,
  };
  const reference = createRef<HTMLDivElement>();
  const view = render(
    <RouletteGroupList
      ref={reference}
      groups={groups as never}
      rouletteStart
      rouletteOpacities={opacities}
      pointer={<div data-testid="pointer" />}
      renderPrizeItem={prize =>
        createElement("span", { key: prize.id }, prize.text)
      }
      {...callbacks}
    />
  );
  return { ...callbacks, reference, ...view };
}

beforeEach(() => {
  stub.calls.length = 0;
  vi.spyOn(console, "log").mockImplementation(() => {});
});

describe("RouletteGroupList", () => {
  it("renders one RoulettePro per group with the prize renderer and forwarded ref", () => {
    const { reference, container } = renderList(
      [group({ hasWinner: true, isReversed: true }), group()],
      [1, 1]
    );

    expect(screen.getByTestId("pointer")).toBeTruthy();
    expect(screen.getAllByTestId("roulette-pro")).toHaveLength(2);
    expect(screen.getAllByText("Приз")).toHaveLength(2);
    expect(reference.current).toBe(container.firstElementChild);
    expect(stub.calls[0]).toMatchObject({
      start: true,
      prizeIndex: 0,
      spinningTime: 20,
      type: "horizontal",
    });
  });

  it("calls onPrizeDefined when a roulette defines a prize", () => {
    const { onPrizeDefined } = renderList([group()], [1]);

    fireEvent.click(screen.getByTestId("roulette-pro"));
    expect(onPrizeDefined).toHaveBeenCalledTimes(1);
  });

  it("calls onWinnerFaded when the winner wrapper transitions out at opacity 0", () => {
    const { onWinnerFaded, onOthersFaded } = renderList(
      [group({ hasWinner: true }), group()],
      [0, 1]
    );

    fireEvent.transitionEnd(
      screen.getAllByTestId("roulette-pro")[0]!.parentElement!
    );

    expect(onWinnerFaded).toHaveBeenCalledTimes(1);
    expect(onOthersFaded).not.toHaveBeenCalled();
  });

  it("calls onOthersFaded when the last loser transitions out", () => {
    const { onOthersFaded } = renderList(
      [group({ hasWinner: true }), group()],
      [1, 0]
    );

    fireEvent.transitionEnd(
      screen.getAllByTestId("roulette-pro")[1]!.parentElement!
    );
    expect(onOthersFaded).toHaveBeenCalledTimes(1);
  });

  it("does not call fade callbacks while a loser is still visible", () => {
    const { onOthersFaded, onWinnerFaded } = renderList(
      [group({ hasWinner: true }), group(), group()],
      [1, 0, 1]
    );

    const wrappers = screen.getAllByTestId("roulette-pro");
    fireEvent.transitionEnd(wrappers[1]!.parentElement!);
    fireEvent.transitionEnd(wrappers[0]!.parentElement!);

    expect(onOthersFaded).not.toHaveBeenCalled();
    expect(onWinnerFaded).not.toHaveBeenCalled();
  });

  it("defaults missing opacities to 1", () => {
    renderList([group()], []);

    const wrapper = screen.getByTestId("roulette-pro").parentElement!;
    expect(wrapper.style.opacity).toBe("1");
  });

  it("works without the optional fade callbacks", () => {
    renderList([group({ hasWinner: true })], [0], {
      onOthersFaded: undefined,
      onWinnerFaded: undefined,
    });

    const wrapper = screen.getByTestId("roulette-pro").parentElement!;
    expect(() => fireEvent.transitionEnd(wrapper)).not.toThrow();
  });
});
