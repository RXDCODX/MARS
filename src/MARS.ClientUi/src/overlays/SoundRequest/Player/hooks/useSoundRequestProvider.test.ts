import { act, renderHook, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({
  showToast: vi.fn(),
  detail: vi.fn(),
  create: vi.fn(),
  spotifyStatus: vi.fn(),
}));

vi.mock("@/shared/utils/ToastModal", () => ({
  useToastModal: () => ({ showToast: mocks.showToast }),
}));

vi.mock("@/shared/api/http-clients/RootState", () => ({
  RootState: vi.fn(function () {
    return {
      rootStateDetail: mocks.detail,
      rootStateCreate: mocks.create,
    };
  }),
}));

vi.mock("@/shared/api/http-clients/SpotifyAuth", () => ({
  SpotifyAuth: vi.fn(function () {
    return { spotifyAuthStatusList: mocks.spotifyStatus };
  }),
}));

import {
  PROVIDER_SPOTIFY,
  PROVIDER_YOUTUBE,
  useSoundRequestProvider,
} from "./useSoundRequestProvider";

const ok = (data: unknown) => ({ data: { success: true, data } });

describe("useSoundRequestProvider", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    mocks.detail.mockResolvedValue(ok({ value: "YouTube" }));
    mocks.create.mockResolvedValue(ok(null));
    mocks.spotifyStatus.mockResolvedValue(ok({ isLinked: true }));
  });

  it("читает Spotify из RootState без учёта регистра и пробелов", async () => {
    mocks.detail.mockResolvedValue(ok({ value: " spotify " }));
    const { result } = renderHook(() => useSoundRequestProvider());
    await waitFor(() => expect(result.current.isLoading).toBe(false));
    expect(result.current.provider).toBe(PROVIDER_SPOTIFY);
  });

  it("при неуспехе/ошибке чтения остаётся YouTube", async () => {
    mocks.detail.mockResolvedValue({
      data: { success: false, message: "no" },
    });
    const first = renderHook(() => useSoundRequestProvider());
    await waitFor(() => expect(first.result.current.isLoading).toBe(false));
    expect(first.result.current.provider).toBe(PROVIDER_YOUTUBE);

    mocks.detail.mockRejectedValue(new Error("down"));
    const second = renderHook(() => useSoundRequestProvider());
    await waitFor(() => expect(second.result.current.isLoading).toBe(false));
    expect(second.result.current.provider).toBe(PROVIDER_YOUTUBE);
  });

  it("toggle в Spotify без привязанного аккаунта показывает ошибку и не пишет", async () => {
    mocks.spotifyStatus.mockResolvedValue(ok({ isLinked: false }));
    const { result } = renderHook(() => useSoundRequestProvider());
    await waitFor(() => expect(result.current.isLoading).toBe(false));

    await act(async () => {
      await result.current.toggle();
    });
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false })
    );
    expect(mocks.create).not.toHaveBeenCalled();
    expect(result.current.provider).toBe(PROVIDER_YOUTUBE);
    expect(result.current.isSaving).toBe(false);
  });

  it("toggle в Spotify при привязанном аккаунте переключает и тостит успех", async () => {
    const { result } = renderHook(() => useSoundRequestProvider());
    await waitFor(() => expect(result.current.isLoading).toBe(false));

    await act(async () => {
      await result.current.toggle();
    });
    expect(mocks.create).toHaveBeenCalledWith(
      expect.objectContaining({ value: PROVIDER_SPOTIFY })
    );
    expect(result.current.provider).toBe(PROVIDER_SPOTIFY);
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: true })
    );
  });

  it("обратный toggle в YouTube не проверяет Spotify-статус", async () => {
    mocks.detail.mockResolvedValue(ok({ value: "Spotify" }));
    const { result } = renderHook(() => useSoundRequestProvider());
    await waitFor(() => expect(result.current.provider).toBe(PROVIDER_SPOTIFY));

    await act(async () => {
      await result.current.toggle();
    });
    expect(mocks.spotifyStatus).not.toHaveBeenCalled();
    expect(result.current.provider).toBe(PROVIDER_YOUTUBE);
  });

  it("неуспех записи и исключение показывают ошибку", async () => {
    mocks.create.mockResolvedValue({
      data: { success: false, message: "db down" },
    });
    const { result } = renderHook(() => useSoundRequestProvider());
    await waitFor(() => expect(result.current.isLoading).toBe(false));

    await act(async () => {
      await result.current.toggle();
    });
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false, message: "db down" })
    );
    expect(result.current.provider).toBe(PROVIDER_YOUTUBE);

    mocks.create.mockRejectedValue(new Error("net fail"));
    await act(async () => {
      await result.current.toggle();
    });
    expect(mocks.showToast).toHaveBeenCalledWith(
      expect.objectContaining({ success: false, message: "net fail" })
    );
  });

  it("reload после размонтирования не обновляет состояние", async () => {
    let resolveDetail: (value: unknown) => void = () => undefined;
    mocks.detail.mockReturnValue(
      new Promise(resolve => {
        resolveDetail = resolve as (value: unknown) => void;
      })
    );
    const { unmount } = renderHook(() => useSoundRequestProvider());
    unmount();
    await act(async () => {
      resolveDetail(ok({ value: "Spotify" }));
      await Promise.resolve();
    });
  });
});
