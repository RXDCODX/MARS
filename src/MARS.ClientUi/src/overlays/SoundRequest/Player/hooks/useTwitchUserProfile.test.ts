import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  detail: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/TwitchUsers", () => ({
  TwitchUsers: class {
    twitchUsersDetail = mocks.detail;
  },
}));

import {
  clearTwitchUserProfileCache,
  resolveTwitchDisplayName,
  useTwitchUserProfile,
} from "./useTwitchUserProfile";

describe("useTwitchUserProfile", () => {
  beforeEach(() => {
    clearTwitchUserProfileCache();
    mocks.detail.mockReset();
  });

  it("загружает профиль и переиспользует кэш", async () => {
    mocks.detail.mockResolvedValue({
      data: {
        success: true,
        data: {
          twitchId: "42",
          profileImageUrl: "https://example.test/avatar.png",
          chatColor: "#ff00aa",
        },
      },
    });
    const first = renderHook(() => useTwitchUserProfile("42"));

    await waitFor(() =>
      expect(first.result.current?.profileImageUrl).toBe(
        "https://example.test/avatar.png"
      )
    );
    first.unmount();

    const second = renderHook(() => useTwitchUserProfile("42"));
    expect(second.result.current?.chatColor).toBe("#ff00aa");
    expect(mocks.detail).toHaveBeenCalledTimes(1);
  });

  it("при отсутствии профиля возвращает null и не падает", async () => {
    mocks.detail.mockResolvedValue({ data: { success: false } });
    const { result } = renderHook(() => useTwitchUserProfile("43"));

    await waitFor(() => expect(mocks.detail).toHaveBeenCalledWith("43"));
    await act(async () => {
      await Promise.resolve();
    });
    expect(result.current).toBeNull();
  });

  it("для пустого twitchId не ходит в сеть", () => {
    const { result } = renderHook(() => useTwitchUserProfile("  "));
    expect(result.current).toBeNull();
    expect(mocks.detail).not.toHaveBeenCalled();
  });

  it("сетевая ошибка не кэшируется навсегда: после восстановления API ник вернётся", async () => {
    mocks.detail.mockRejectedValueOnce(new Error("502"));
    const first = renderHook(() => useTwitchUserProfile("44"));
    await waitFor(() => expect(mocks.detail).toHaveBeenCalledTimes(1));
    await act(async () => {
      await Promise.resolve();
    });
    expect(first.result.current).toBeNull();
    first.unmount();

    mocks.detail.mockResolvedValueOnce({
      data: {
        success: true,
        data: {
          twitchId: "44",
          displayName: "Ник",
          userLogin: "nick",
        },
      },
    });
    const second = renderHook(() => useTwitchUserProfile("44"));
    await waitFor(() => expect(second.result.current?.displayName).toBe("Ник"));
    expect(mocks.detail).toHaveBeenCalledTimes(2);
  });

  it("resolveTwitchDisplayName предпочитает сохранённое имя, затем профиль, затем id", () => {
    const profile = {
      twitchId: "785975641",
      userLogin: "rxdcodx",
      displayName: "RXDCODX",
    };

    expect(
      resolveTwitchDisplayName("Мирный Житель", profile as never, "785975641")
    ).toBe("Мирный Житель");
    expect(resolveTwitchDisplayName("", profile as never, "785975641")).toBe(
      "RXDCODX"
    );
    expect(
      resolveTwitchDisplayName(
        "",
        { ...profile, displayName: "" } as never,
        "785975641"
      )
    ).toBe("rxdcodx");
    expect(resolveTwitchDisplayName("", null, "785975641")).toBe("785975641");
    expect(resolveTwitchDisplayName("", null, undefined)).toBe(
      "Неизвестный пользователь"
    );
  });
});
