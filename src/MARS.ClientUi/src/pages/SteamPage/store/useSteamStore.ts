import { create, type StoreApi } from "zustand";

import {
  steamApi,
  type SteamAccountDto,
  type SteamCredentialsRequest,
  type SteamLoginStatusDto,
  type SteamSettingsDto,
  type SteamSettingsRequest,
  type SteamSnapshotDto,
  type SteamStreamerDto,
  type SteamStreamerRequest,
  type SteamTargetDto,
  type SteamTargetRequest,
  type SteamTargetStateDto,
} from "@/shared/api/steam";
import { messageOf } from "@/shared/types/OperationResult";

interface SteamStoreState {
  account: SteamAccountDto | null;
  streamers: SteamStreamerDto[];
  targetStates: Record<number, SteamTargetStateDto>;
  settings: SteamSettingsDto | null;
  isLoading: boolean;
  error: string | null;
  qrChallengeUrl: string | null;
  qrStatus: SteamLoginStatusDto | null;
  loginStatus: SteamLoginStatusDto | null;

  load: () => Promise<void>;
  applySnapshot: (snapshot: SteamSnapshotDto) => void;
  applyTargetState: (state: SteamTargetStateDto) => void;
  applyAccount: (account: SteamAccountDto) => void;

  startQr: () => Promise<string>;
  pollQr: () => Promise<SteamLoginStatusDto>;
  login: (request: SteamCredentialsRequest) => Promise<SteamLoginStatusDto>;
  disconnect: () => Promise<void>;
  resolve: (input: string) => Promise<string>;

  createStreamer: (request: SteamStreamerRequest) => Promise<SteamStreamerDto>;
  updateStreamer: (
    id: number,
    request: SteamStreamerRequest
  ) => Promise<SteamStreamerDto>;
  deleteStreamer: (id: number) => Promise<void>;

  createTarget: (
    streamerId: number,
    request: SteamTargetRequest
  ) => Promise<SteamTargetDto>;
  updateTarget: (
    id: number,
    request: SteamTargetRequest
  ) => Promise<SteamTargetDto>;
  deleteTarget: (id: number) => Promise<void>;
  inviteTarget: (id: number) => Promise<string>;

  updateSettings: (request: SteamSettingsRequest) => Promise<SteamSettingsDto>;
}

const toStateMap = (
  states: SteamTargetStateDto[]
): Record<number, SteamTargetStateDto> =>
  Object.fromEntries(states.map(state => [state.targetId, state]));

const withTargets = (streamer: SteamStreamerDto): SteamStreamerDto => ({
  ...streamer,
  targets: Array.isArray(streamer.targets) ? streamer.targets : [],
});

const mapStreamerTargets = (
  streamers: SteamStreamerDto[],
  mapper: (targets: SteamTargetDto[]) => SteamTargetDto[]
): SteamStreamerDto[] =>
  streamers.map(streamer => ({
    ...streamer,
    targets: mapper(streamer.targets),
  }));

const refreshTargetStates = async (
  set: StoreApi<SteamStoreState>["setState"]
): Promise<void> => {
  try {
    const states = await steamApi.getState();
    set({ targetStates: toStateMap(states) });
  } catch {
    // Состояния обновляются best-effort: сбой перечитывания не отменяет мутацию.
  }
};

export const useSteamStore = create<SteamStoreState>(set => ({
  account: null,
  streamers: [],
  targetStates: {},
  settings: null,
  isLoading: true,
  error: null,
  qrChallengeUrl: null,
  qrStatus: null,
  loginStatus: null,

  load: async () => {
    set({ isLoading: true, error: null });

    try {
      const [account, streamers, states, settings] = await Promise.all([
        steamApi.getAccount(),
        steamApi.listStreamers(),
        steamApi.getState(),
        // Сбой настроек не должен ломать загрузку остальных данных страницы.
        steamApi.getSettings().catch(() => null),
      ]);

      set({
        account,
        streamers: streamers.map(withTargets),
        targetStates: toStateMap(states),
        settings,
        isLoading: false,
        error: null,
      });
    } catch (error) {
      const message = messageOf(error, "Не удалось загрузить данные Steam");
      set({ isLoading: false, error: message });
      throw error instanceof Error ? error : new Error(message);
    }
  },

  applySnapshot: snapshot => {
    set({
      account: snapshot.account ?? null,
      targetStates: toStateMap(
        Array.isArray(snapshot.targets) ? snapshot.targets : []
      ),
    });
  },

  applyTargetState: state => {
    set(current => ({
      targetStates: { ...current.targetStates, [state.targetId]: state },
    }));
  },

  applyAccount: account => {
    set({ account });
  },

  startQr: async () => {
    const started = await steamApi.startQr();
    set({
      qrChallengeUrl: started.challengeUrl,
      qrStatus: null,
      loginStatus: null,
    });

    return started.challengeUrl;
  },

  pollQr: async () => {
    const status = await steamApi.pollQr();
    set({ qrStatus: status });

    if (status.status === "succeeded") {
      set({ account: await steamApi.getAccount() });
    }

    return status;
  },

  login: async request => {
    const status = await steamApi.login(request);
    set({ loginStatus: status });

    if (status.status === "succeeded") {
      set({ account: await steamApi.getAccount() });
    }

    return status;
  },

  disconnect: async () => {
    await steamApi.deleteAccount();
    set({
      account: null,
      qrChallengeUrl: null,
      qrStatus: null,
      loginStatus: null,
    });
  },

  resolve: input => steamApi.resolve(input),

  createStreamer: async request => {
    const created = withTargets(await steamApi.createStreamer(request));
    set(current => ({ streamers: [...current.streamers, created] }));

    return created;
  },

  updateStreamer: async (id, request) => {
    const updated = withTargets(await steamApi.updateStreamer(id, request));
    set(current => ({
      streamers: current.streamers.map(streamer =>
        streamer.id === id ? updated : streamer
      ),
    }));

    return updated;
  },

  deleteStreamer: async id => {
    await steamApi.deleteStreamer(id);

    set(current => {
      const removed = current.streamers.find(streamer => streamer.id === id);
      const targetStates = { ...current.targetStates };

      for (const target of removed?.targets ?? []) {
        delete targetStates[target.id];
      }

      return {
        streamers: current.streamers.filter(streamer => streamer.id !== id),
        targetStates,
      };
    });
  },

  createTarget: async (streamerId, request) => {
    const created = await steamApi.createTarget(streamerId, request);
    set(current => ({
      streamers: current.streamers.map(streamer =>
        streamer.id === streamerId
          ? { ...streamer, targets: [...streamer.targets, created] }
          : streamer
      ),
    }));
    await refreshTargetStates(set);

    return created;
  },

  updateTarget: async (id, request) => {
    const updated = await steamApi.updateTarget(id, request);
    set(current => ({
      streamers: mapStreamerTargets(current.streamers, targets =>
        targets.map(target => (target.id === id ? updated : target))
      ),
    }));
    await refreshTargetStates(set);

    return updated;
  },

  deleteTarget: async id => {
    await steamApi.deleteTarget(id);

    set(current => {
      const targetStates = { ...current.targetStates };
      delete targetStates[id];

      return {
        streamers: mapStreamerTargets(current.streamers, targets =>
          targets.filter(target => target.id !== id)
        ),
        targetStates,
      };
    });
    await refreshTargetStates(set);
  },

  inviteTarget: id => steamApi.inviteTarget(id),

  updateSettings: async request => {
    const updated = await steamApi.updateSettings(request);
    set({ settings: updated });

    return updated;
  },
}));

export const selectStreamers = (state: SteamStoreState) => state.streamers;
