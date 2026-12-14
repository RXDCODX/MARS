import { renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { FakeHubAdapter } from "@/shared/api/realtime/FakeHubAdapter";
import { createHubConnection } from "@/shared/api/realtime/hubConnection";
import { steamConnection } from "@/shared/api/realtime/hubConnections";

import { useSteamHub } from "./useSteamHub";
import { useSteamStore } from "./useSteamStore";

describe("подключение страницы Steam к хабу", () => {
  beforeEach(() => {
    useSteamStore.setState({
      account: null,
      targetStates: {},
      streamers: [],
    });
  });

  it("на импорте стора соединение не поднимается", () => {
    expect(steamConnection.current()).toBeNull();
  });

  it("применяет снимок и дельты из хаба", async () => {
    const adapter = new FakeHubAdapter();
    const connection = createHubConnection(() => adapter);

    renderHook(() => useSteamHub(connection));

    await vi.waitFor(() => {
      expect(adapter.connectCalls).toBe(1);
    });

    adapter.emitEvent("Snapshot", {
      account: null,
      targets: [
        {
          targetId: 10,
          steamId64: "76561198000000001",
          streamerTwitchLogin: "pyro",
          appId: 730,
          lobbyId: null,
          status: "не в лобби",
          updatedAtUtc: "2026-01-01T00:00:00Z",
        },
      ],
    });

    expect(useSteamStore.getState().targetStates[10].status).toBe("не в лобби");

    adapter.emitEvent("TargetStateChanged", {
      targetId: 10,
      steamId64: "76561198000000001",
      streamerTwitchLogin: "pyro",
      appId: 730,
      lobbyId: "123",
      status: "в лобби",
      updatedAtUtc: "2026-01-01T00:00:00Z",
    });

    expect(useSteamStore.getState().targetStates[10].status).toBe("в лобби");

    adapter.emitEvent("AccountStatusChanged", {
      id: 1,
      steamId64: "76561198000000000",
      accountName: "pyro",
      createdAtUtc: "2026-01-01T00:00:00Z",
      lastLogonAtUtc: null,
      lastError: "Steam недоступен",
      hasRefreshToken: true,
    });

    expect(useSteamStore.getState().account?.lastError).toBe(
      "Steam недоступен"
    );
  });

  it("снимает подписку при размонтировании", async () => {
    const adapter = new FakeHubAdapter();
    const connection = createHubConnection(() => adapter);

    const { unmount } = renderHook(() => useSteamHub(connection));

    await vi.waitFor(() => {
      expect(adapter.connectCalls).toBe(1);
    });

    unmount();

    await vi.waitFor(() => {
      expect(adapter.disconnectCalls).toBe(1);
    });
  });
});
