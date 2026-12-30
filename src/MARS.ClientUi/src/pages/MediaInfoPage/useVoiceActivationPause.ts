/* eslint-disable unicorn/filename-case -- каталог страницы назван по компоненту, как остальные страницы */
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import {
  VoiceActivationApi,
  type VoiceActivationSettingsDto,
} from "@/shared/api/manual/voiceActivation";
import { messageOf } from "@/shared/types/OperationResult";

export const VOICE_ACTIVATION_STATUS_POLL_MS = 3000;

export interface UseVoiceActivationPauseResult {
  settings: VoiceActivationSettingsDto | undefined;
  isPaused: boolean;
  loading: boolean;
  pending: boolean;
  error: string | undefined;
  setPaused: (shouldPause: boolean) => Promise<void>;
  applySettings: (settings: VoiceActivationSettingsDto) => void;
}

export function useVoiceActivationPause(): UseVoiceActivationPauseResult {
  const api = useMemo(() => new VoiceActivationApi(), []);
  const [settings, setSettings] = useState<VoiceActivationSettingsDto>();
  const [loading, setLoading] = useState(true);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string>();

  const mountedReference = useRef(true);
  const pendingReference = useRef(false);
  const revisionReference = useRef(0);

  const applySettings = useCallback((next: VoiceActivationSettingsDto) => {
    revisionReference.current += 1;
    if (!mountedReference.current) return;
    setSettings(next);
    setError(undefined);
    setLoading(false);
  }, []);

  useEffect(() => {
    mountedReference.current = true;
    return () => {
      mountedReference.current = false;
    };
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    let isActive = true;
    let sequence = 0;

    const load = async () => {
      const requestId = ++sequence;
      const requestRevision = revisionReference.current;
      try {
        const next = await api.getSettings({
          signal: controller.signal,
        });
        if (
          !isActive ||
          controller.signal.aborted ||
          requestId !== sequence ||
          requestRevision !== revisionReference.current
        ) {
          return;
        }
        setSettings(next);
        setError(undefined);
        setLoading(false);
      } catch (loadError) {
        if (!isActive || controller.signal.aborted || requestId !== sequence) {
          return;
        }
        setError(
          messageOf(
            loadError,
            "Не удалось получить статус голосовой активации."
          )
        );
        setLoading(false);
      }
    };

    void load();
    const interval = setInterval(() => {
      void load();
    }, VOICE_ACTIVATION_STATUS_POLL_MS);

    return () => {
      isActive = false;
      controller.abort();
      clearInterval(interval);
    };
  }, [api]);

  const setPaused = useCallback(
    async (shouldPause: boolean) => {
      if (pendingReference.current) return;

      pendingReference.current = true;
      setPending(true);
      try {
        const next = await api.setPaused({ paused: shouldPause });
        applySettings(next);
      } catch (pauseError) {
        if (!mountedReference.current) return;
        setError(
          messageOf(
            pauseError,
            shouldPause
              ? "Не удалось приостановить распознавание."
              : "Не удалось возобновить распознавание."
          )
        );
      } finally {
        pendingReference.current = false;
        if (mountedReference.current) setPending(false);
      }
    },
    [api, applySettings]
  );

  return {
    settings,
    isPaused: settings?.isPaused ?? false,
    loading,
    pending,
    error,
    setPaused,
    applySettings,
  };
}
