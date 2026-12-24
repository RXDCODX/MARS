import { useCallback, useEffect, useRef, useState } from "react";

import type {
  MediaCookiesHealthDto,
  YouTubeCookiesApi,
} from "@/shared/api/manual/youtubeCookies";

export const HEALTH_REFRESH_INTERVAL_MS = 15_000;

export interface MediaCookiesHealthState {
  health?: MediaCookiesHealthDto;
  loading: boolean;
  error?: Error;
}

interface UseMediaCookiesHealthOptions {
  api: YouTubeCookiesApi;
  reloadKey?: string | number;
}

export function useMediaCookiesHealth({
  api,
  reloadKey = 0,
}: UseMediaCookiesHealthOptions): MediaCookiesHealthState {
  const [health, setHealth] = useState<MediaCookiesHealthDto>();
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<Error>();
  const [visible, setVisible] = useState(
    () =>
      typeof document === "undefined" || document.visibilityState !== "hidden"
  );
  const abortReference = useRef<AbortController>();
  const requestIdReference = useRef(0);

  useEffect(() => {
    const handleVisibilityChange = () => {
      setVisible(document.visibilityState !== "hidden");
    };

    handleVisibilityChange();
    document.addEventListener("visibilitychange", handleVisibilityChange);

    return () => {
      document.removeEventListener("visibilitychange", handleVisibilityChange);
    };
  }, []);

  const loadHealth = useCallback(
    async (options: { background?: boolean } = {}) => {
      abortReference.current?.abort();
      const controller = new AbortController();
      abortReference.current = controller;
      const requestId = ++requestIdReference.current;

      if (!options.background) {
        setLoading(true);
      }

      try {
        const envelope = await api.getHealth({ signal: controller.signal });

        if (
          controller.signal.aborted ||
          requestId !== requestIdReference.current
        ) {
          return;
        }

        if (
          !envelope.success ||
          !envelope.result ||
          !Array.isArray(envelope.result.providers)
        ) {
          throw new Error(
            envelope.errorMessage?.trim() ||
              "Сервис не вернул состояние связки cookies."
          );
        }

        setHealth(envelope.result);
        setError(undefined);
      } catch (error_) {
        if (
          controller.signal.aborted ||
          requestId !== requestIdReference.current
        ) {
          return;
        }

        setError(error_ instanceof Error ? error_ : new Error(String(error_)));
      } finally {
        if (
          requestId === requestIdReference.current &&
          !controller.signal.aborted
        ) {
          setLoading(false);
        }
      }
    },
    [api]
  );

  useEffect(() => {
    void loadHealth();

    return () => {
      requestIdReference.current += 1;
      abortReference.current?.abort();
    };
  }, [loadHealth, reloadKey]);

  useEffect(() => {
    if (!visible) {
      return;
    }

    const timer = setInterval(() => {
      void loadHealth({ background: true });
    }, HEALTH_REFRESH_INTERVAL_MS);

    return () => clearInterval(timer);
  }, [loadHealth, visible]);

  return { health, loading, error };
}
