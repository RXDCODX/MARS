import { useEffect } from "react";

import type { HubConnection } from "@/shared/api/realtime/hubConnection";
import { steamConnection } from "@/shared/api/realtime/hubConnections";
import { STEAM_HUB_EVENTS } from "@/shared/api/realtime/steamHub";
import type {
  SteamAccountDto,
  SteamSnapshotDto,
  SteamTargetStateDto,
} from "@/shared/api/steam";

import { useSteamStore } from "./useSteamStore";

/**
 * Подключение страницы к хабу Steam.
 *
 * Соединение открывает компонент, а не тело стора: иначе импорт стора в тесте
 * запускал бы настоящее согласование SignalR. Владение забирается через
 * `acquire`, поэтому отписка снимает и обработчики, и сокет, когда со страницы
 * уходят.
 */
export function useSteamHub(connection: HubConnection = steamConnection): void {
  useEffect(() => {
    let disposed = false;

    const release = connection.acquire({
      [STEAM_HUB_EVENTS.snapshot]: (payload: never) => {
        useSteamStore
          .getState()
          .applySnapshot(payload as unknown as SteamSnapshotDto);
      },
      [STEAM_HUB_EVENTS.targetStateChanged]: (payload: never) => {
        useSteamStore
          .getState()
          .applyTargetState(payload as unknown as SteamTargetStateDto);
      },
      [STEAM_HUB_EVENTS.accountStatusChanged]: (payload: never) => {
        useSteamStore
          .getState()
          .applyAccount(payload as unknown as SteamAccountDto);
      },
    });

    void connection.start().catch((error: unknown) => {
      if (!disposed) {
        console.error("Не удалось подключиться к хабу Steam:", error);
      }
    });

    return () => {
      disposed = true;
      release();
    };
  }, [connection]);
}
