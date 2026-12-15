import { renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  list: vi.fn(),
}));

vi.mock("@/shared/api", async importOriginal => {
  const actual = await importOriginal<typeof import("@/shared/api")>();
  class CommandsStub {
    commandsUserPlatformInfoList = mocks.list;
  }
  return { ...actual, Commands: CommandsStub };
});

import { useSoundRequestCommands } from "./useSoundRequestCommands";

describe("useSoundRequestCommands", () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it("оставляет только команды SoundRequest и добавляет префикс !", async () => {
    mocks.list.mockResolvedValue({
      data: {
        data: [
          { commandName: "sr", description: "Заказать трек" },
          { commandName: "skip", description: "Пропустить" },
          { commandName: "song", description: "Текущий трек" },
          { commandName: "queue", description: "Очередь" },
          { commandName: "srwrong", description: "Неверный заказ" },
        ],
      },
    });

    const { result } = renderHook(() => useSoundRequestCommands());

    await waitFor(() => expect(result.current).toHaveLength(4));
    expect(result.current).toEqual([
      { command: "!sr", description: "Заказать трек" },
      { command: "!song", description: "Текущий трек" },
      { command: "!queue", description: "Очередь" },
      { command: "!srwrong", description: "Неверный заказ" },
    ]);
  });

  it("пустой ответ даёт пустой список", async () => {
    mocks.list.mockResolvedValue({ data: { data: undefined } });
    const { result } = renderHook(() => useSoundRequestCommands());
    await waitFor(() => expect(mocks.list).toHaveBeenCalled());
    expect(result.current).toEqual([]);
  });

  it("ошибка API даёт пустой список без падения", async () => {
    mocks.list.mockRejectedValue(new Error("api down"));
    const { result } = renderHook(() => useSoundRequestCommands());
    await waitFor(() => expect(mocks.list).toHaveBeenCalled());
    expect(result.current).toEqual([]);
  });
});
