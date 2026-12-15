import { beforeEach, describe, expect, it, vi } from "vitest";

import { useOverlayHubStore } from "./overlayHubStore";
import useTwitchStore from "./twitchStore";

describe("twitchStore", () => {
  beforeEach(() => {
    vi.restoreAllMocks();
    useTwitchStore.setState({
      badges: [],
      twitchMessages: [],
      parser: undefined,
      parseToLink: undefined,
      twitchApiClient: undefined,
    });
  });

  it("setBadges сохраняет бейджи", () => {
    const badges = [{ id: "b1" }] as never;
    useTwitchStore.getState().setBadges(badges);
    expect(useTwitchStore.getState().badges).toBe(badges);
  });

  it("parse без парсера возвращает текст как есть", () => {
    expect(useTwitchStore.getState().parse("hello", 2)).toBe("hello");
  });

  it("parse использует parser, а без него — parseToLink", () => {
    const parser = { parse: vi.fn((t: string) => `P:${t}`) };
    const fallback = { parse: vi.fn((t: string) => `L:${t}`) };
    useTwitchStore.setState({
      parser: parser as never,
      parseToLink: fallback as never,
    });
    expect(useTwitchStore.getState().parse("hi", 3)).toBe("P:hi");
    expect(parser.parse).toHaveBeenCalledWith("hi", 3);

    useTwitchStore.setState({ parser: undefined });
    expect(useTwitchStore.getState().parse("hi")).toBe("L:hi");
  });

  it("sendMsgToPyrokxnezxz без соединения ничего не шлёт", async () => {
    const invoke = vi.fn().mockResolvedValue(undefined);
    useOverlayHubStore.setState({ status: "idle", invoke: invoke as never });
    await useTwitchStore.getState().sendMsgToPyrokxnezxz("привет");
    expect(invoke).not.toHaveBeenCalled();
  });

  it("sendMsgToPyrokxnezxz при connected шлёт TwitchMsg", async () => {
    const invoke = vi.fn().mockResolvedValue(undefined);
    useOverlayHubStore.setState({
      status: "connected",
      invoke: invoke as never,
    });
    await useTwitchStore.getState().sendMsgToPyrokxnezxz("привет");
    expect(invoke).toHaveBeenCalledWith("TwitchMsg", "привет");
  });

  it("getStreamerInfo без клиента — null; с клиентом — пользователь; при ошибке — null", async () => {
    await expect(
      useTwitchStore.getState().getStreamerInfo("1")
    ).resolves.toBeNull();

    const user = { id: "1", displayName: "Pyro" };
    useTwitchStore.setState({
      twitchApiClient: {
        users: { getUserById: vi.fn().mockResolvedValue(user) },
      } as never,
    });
    await expect(useTwitchStore.getState().getStreamerInfo("1")).resolves.toBe(
      user
    );

    vi.spyOn(console, "error").mockImplementation(() => {});
    useTwitchStore.setState({
      twitchApiClient: {
        users: {
          getUserById: vi.fn().mockRejectedValue(new Error("api down")),
        },
      } as never,
    });
    await expect(
      useTwitchStore.getState().getStreamerInfo("1")
    ).resolves.toBeNull();
  });

  it("getStreamerChatColor: цвет, пустой цвет в null, ошибка в null", async () => {
    await expect(
      useTwitchStore.getState().getStreamerChatColor("1")
    ).resolves.toBeNull();

    useTwitchStore.setState({
      twitchApiClient: {
        chat: { getColorForUser: vi.fn().mockResolvedValue("#ff0000") },
      } as never,
    });
    await expect(
      useTwitchStore.getState().getStreamerChatColor("1")
    ).resolves.toBe("#ff0000");

    useTwitchStore.setState({
      twitchApiClient: {
        chat: { getColorForUser: vi.fn().mockResolvedValue(null) },
      } as never,
    });
    await expect(
      useTwitchStore.getState().getStreamerChatColor("1")
    ).resolves.toBeNull();

    vi.spyOn(console, "error").mockImplementation(() => {});
    useTwitchStore.setState({
      twitchApiClient: {
        chat: {
          getColorForUser: vi.fn().mockRejectedValue(new Error("down")),
        },
      } as never,
    });
    await expect(
      useTwitchStore.getState().getStreamerChatColor("1")
    ).resolves.toBeNull();
  });
});
