/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import {
  type VoiceClipHistoryEntryDto,
  type VoiceClipsApi,
  VoiceClipsApiError,
} from "@/shared/api/manual/voiceClips";
import { messageOf } from "@/shared/types/OperationResult";

export const VOICE_CLIPS_HISTORY_LIMIT = 50;
export const VOICE_CLIPS_POLL_INTERVAL_MS = 3000;
export const VOICE_CLIPS_POLL_TIMEOUT_MS = 120_000;

export interface UseVoiceClipsHistoryResult {
  entries: VoiceClipHistoryEntryDto[];
  loading: boolean;
  refreshing: boolean;
  error: Error | undefined;
  pollError: string | undefined;
  pollTimedOut: boolean;
  refresh: () => void;
  addEntry: (entry: VoiceClipHistoryEntryDto) => void;
}

function asError(error: unknown): Error {
  return error instanceof Error ? error : new Error(String(error));
}

export function useVoiceClipsHistory(
  api: Pick<VoiceClipsApi, "getHistory" | "getHistoryEntry">
): UseVoiceClipsHistoryResult {
  const [entries, setEntries] = useState<VoiceClipHistoryEntryDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState<Error | undefined>();
  const [pollError, setPollError] = useState<string | undefined>();
  const [timedOutIds, setTimedOutIds] = useState<ReadonlySet<string>>(
    () => new Set()
  );
  const [reloadKey, setReloadKey] = useState(0);
  const hasLoadedReference = useRef(false);
  const mountedReference = useRef(true);
  const pollMetaReference = useRef(new Map<string, { startedAt: number }>());
  const inFlightReference = useRef(new Set<string>());
  const timedOutReference = useRef(new Set<string>());

  useEffect(() => {
    mountedReference.current = true;

    return () => {
      mountedReference.current = false;
    };
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    let isActive = true;

    if (hasLoadedReference.current) {
      setRefreshing(true);
    } else {
      setLoading(true);
    }
    setError(undefined);

    const load = async () => {
      try {
        const result = await api.getHistory(VOICE_CLIPS_HISTORY_LIMIT, {
          signal: controller.signal,
        });

        if (!isActive || controller.signal.aborted) return;
        if (!Array.isArray(result)) {
          throw new TypeError("Сервис вернул некорректную историю клипов.");
        }

        pollMetaReference.current.clear();
        timedOutReference.current.clear();
        setTimedOutIds(new Set());
        setEntries(result);
        hasLoadedReference.current = true;
        setError(undefined);
      } catch (error_) {
        if (!isActive || controller.signal.aborted) return;
        setError(asError(error_));
      } finally {
        if (isActive && !controller.signal.aborted) {
          setLoading(false);
          setRefreshing(false);
        }
      }
    };

    void load();

    return () => {
      isActive = false;
      controller.abort();
    };
  }, [api, reloadKey]);

  const refresh = useCallback(() => {
    pollMetaReference.current.clear();
    timedOutReference.current.clear();
    inFlightReference.current.clear();
    setTimedOutIds(new Set());
    setPollError(undefined);
    setReloadKey(value => value + 1);
  }, []);

  const addEntry = useCallback((entry: VoiceClipHistoryEntryDto) => {
    setEntries(previous => {
      const exists = previous.some(item => item.id === entry.id);
      if (exists) {
        return previous.map(item => (item.id === entry.id ? entry : item));
      }

      return [entry, ...previous];
    });
  }, []);

  const creatingKey = useMemo(
    () =>
      entries
        .filter(entry => entry.status === "creating")
        .map(entry => entry.id)
        .join("|"),
    [entries]
  );

  useEffect(() => {
    const ids = creatingKey ? creatingKey.split("|") : [];
    if (ids.length === 0) return;

    let isCancelled = false;
    let interval: ReturnType<typeof setInterval> | undefined;
    const pollController = new AbortController();

    const pollOne = async (id: string) => {
      if (
        inFlightReference.current.has(id) ||
        timedOutReference.current.has(id)
      ) {
        return;
      }

      const now = Date.now();
      const meta = pollMetaReference.current.get(id);
      if (!meta) {
        pollMetaReference.current.set(id, { startedAt: now });
      } else if (now - meta.startedAt >= VOICE_CLIPS_POLL_TIMEOUT_MS) {
        timedOutReference.current.add(id);
        setTimedOutIds(previous => new Set(previous).add(id));
        return;
      }

      inFlightReference.current.add(id);
      try {
        const updated = await api.getHistoryEntry(id, {
          signal: pollController.signal,
        });
        if (isCancelled || !mountedReference.current) return;

        setEntries(previous =>
          previous.map(entry => (entry.id === id ? updated : entry))
        );
        setPollError(undefined);
      } catch (error_) {
        if (isCancelled || !mountedReference.current) return;

        if (error_ instanceof VoiceClipsApiError && error_.status === 404) {
          timedOutReference.current.add(id);
          setEntries(previous =>
            previous.map(entry =>
              entry.id === id && entry.status === "creating"
                ? { ...entry, status: "failed", error: error_.message }
                : entry
            )
          );
          setPollError(undefined);
          return;
        }

        setPollError(
          messageOf(error_, "Не удалось обновить статус голосового клипа.")
        );
      } finally {
        inFlightReference.current.delete(id);
      }
    };

    const tick = () => {
      for (const id of ids) {
        void pollOne(id);
      }

      if (
        ids.length > 0 &&
        ids.every(id => timedOutReference.current.has(id)) &&
        interval !== undefined
      ) {
        clearInterval(interval);
        interval = undefined;
      }
    };

    tick();
    interval = setInterval(tick, VOICE_CLIPS_POLL_INTERVAL_MS);

    return () => {
      isCancelled = true;
      pollController.abort();
      if (interval !== undefined) clearInterval(interval);
    };
  }, [api, creatingKey, reloadKey]);

  const pollTimedOut = useMemo(
    () =>
      entries.some(
        entry => entry.status === "creating" && timedOutIds.has(entry.id)
      ),
    [entries, timedOutIds]
  );

  return {
    entries,
    loading,
    refreshing,
    error,
    pollError,
    pollTimedOut,
    refresh,
    addEntry,
  };
}
