import { fireEvent, render, screen } from "@testing-library/react";
import { createRef } from "react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const stub = vi.hoisted(() => ({
  calls: [] as Array<Record<string, unknown>>,
}));

vi.mock("../CustomRoulette/CustomRoulette", () => ({
  default: (properties: Record<string, unknown>) => {
    stub.calls.push(properties);
    const onComplete = properties.onComplete as (() => void) | undefined;
    return (
      <div data-testid="custom-roulette" onClick={() => onComplete?.()}>
        {String(properties.prizeIndex)}
      </div>
    );
  },
}));

import CustomRouletteGroupList from "./CustomRouletteGroupList";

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
    <CustomRouletteGroupList
      ref={reference}
      groups={groups as never}
      rouletteStart
      rouletteOpacities={opacities}
      pointer={<div data-testid="pointer" />}
      {...callbacks}
    />
  );
  return { ...callbacks, reference, ...view };
}

beforeEach(() => {
  stub.calls.length = 0;
  vi.spyOn(console, "log").mockImplementation(() => {});
});

describe("CustomRouletteGroupList", () => {
  it("renders the pointer and one roulette per group with forwarded ref", () => {
    const { reference, container } = renderList(
      [group({ hasWinner: true }), group()],
      [1, 1]
    );

    expect(screen.getByTestId("pointer")).toBeTruthy();
    expect(screen.getAllByTestId("custom-roulette")).toHaveLength(2);
    expect(reference.current).toBe(container.firstElementChild);
    expect(stub.calls[0]).toMatchObject({
      prizeIndex: 0,
      start: true,
      spinningTime: 20,
    });
  });

  it("calls onPrizeDefined when a roulette completes", () => {
    const { onPrizeDefined } = renderList([group()], [1]);

    fireEvent.click(screen.getByTestId("custom-roulette"));
    expect(onPrizeDefined).toHaveBeenCalledTimes(1);
  });

  it("reverses non-winner direction on even indexes and keeps winner direction", () => {
    renderList(
      [
        group({ hasWinner: true, isReversed: true }),
        group({ isReversed: false }),
        group({ isReversed: false }),
      ],
      [1, 1, 1]
    );

    expect(stub.calls.map(call => call.isReversed)).toEqual([
      true,
      false,
      true,
    ]);
  });

  it("calls onWinnerFaded when the winning wrapper finishes transitioning at opacity 0", () => {
    const { onWinnerFaded, onOthersFaded } = renderList(
      [group({ hasWinner: true }), group()],
      [0, 1]
    );

    const wrappers = screen.getAllByTestId("custom-roulette");
    fireEvent.transitionEnd(wrappers[0]!.parentElement!);

    expect(onWinnerFaded).toHaveBeenCalledTimes(1);
    expect(onOthersFaded).not.toHaveBeenCalled();
  });

  it("calls onOthersFaded only after every loser faded", () => {
    const { onOthersFaded } = renderList(
      [group({ hasWinner: true }), group(), group()],
      [1, 0, 0]
    );

    const wrappers = screen.getAllByTestId("custom-roulette");

    // First loser fades while the second is still visible in the *current*
    // opacities array it is already 0, so use a fresh render for the
    // not-all-faded case below.
    fireEvent.transitionEnd(wrappers[1]!.parentElement!);
    expect(onOthersFaded).toHaveBeenCalledTimes(1);
  });

  it("does not call fade callbacks while opacity is not 0 or losers remain", () => {
    const { onOthersFaded, onWinnerFaded } = renderList(
      [group({ hasWinner: true }), group(), group()],
      [1, 0, 1]
    );

    const wrappers = screen.getAllByTestId("custom-roulette");
    fireEvent.transitionEnd(wrappers[1]!.parentElement!);
    fireEvent.transitionEnd(wrappers[0]!.parentElement!);

    expect(onOthersFaded).not.toHaveBeenCalled();
    expect(onWinnerFaded).not.toHaveBeenCalled();
  });

  it("defaults missing opacities to 1 in the wrapper style", () => {
    renderList([group()], []);

    const wrapper = screen.getByTestId("custom-roulette").parentElement!;
    expect(wrapper.style.opacity).toBe("1");
  });

  it("works without the optional fade callbacks", () => {
    renderList([group({ hasWinner: true })], [0], {
      onOthersFaded: undefined,
      onWinnerFaded: undefined,
    });

    const wrapper = screen.getByTestId("custom-roulette").parentElement!;
    expect(() => fireEvent.transitionEnd(wrapper)).not.toThrow();
  });
});
