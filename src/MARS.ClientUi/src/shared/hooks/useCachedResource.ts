import { useCallback, useEffect, useRef, useState } from "react";

const STORAGE_PREFIX = "mars:cache:";

interface CachedEntry<T> {
  data: T;
  savedAt: number;
}

const readCache = <T>(key: string): CachedEntry<T> | null => {
  try {
    const raw = globalThis.localStorage?.getItem(STORAGE_PREFIX + key);
    if (!raw) return null;

    const parsed = JSON.parse(raw) as Partial<CachedEntry<T>>;
    if (typeof parsed.savedAt !== "number" || !("data" in parsed)) {
      return null;
    }

    return { data: parsed.data as T, savedAt: parsed.savedAt };
  } catch {
    return null;
  }
};

const writeCache = <T>(key: string, data: T): void => {
  try {
    globalThis.localStorage?.setItem(
      STORAGE_PREFIX + key,
      JSON.stringify({ data, savedAt: Date.now() })
    );
  } catch {
    // Приватный режим или переполнение: кеш не критичен для работы страницы.
  }
};

export interface UseCachedResourceOptions {
  /** Интервал фонового обновления; без него данные обновляются только вручную. */
  pollMs?: number;
}

export interface UseCachedResourceResult<T> {
  data: T | undefined;
  loading: boolean;
  error: Error | null;
  /** Данные показаны из localStorage и ещё не подтверждены сервером. */
  stale: boolean;
  savedAt: Date | null;
  refresh: () => void;
}

/**
 * Ресурс с кешем последнего снимка в localStorage: страница рисует прошлые
 * данные сразу, затем тихо обновляет их. Ошибка не стирает снимок — оператор
 * видит, что данные устарели, но не пустой экран.
 */
export const useCachedResource = <T>(
  key: string,
  fetcher: (signal: AbortSignal) => Promise<T>,
  options: UseCachedResourceOptions = {}
): UseCachedResourceResult<T> => {
  const { pollMs } = options;

  const [data, setData] = useState<T | undefined>(() => readCache<T>(key)?.data);
  const [savedAt, setSavedAt] = useState<Date | null>(() => {
    const cached = readCache<T>(key);
    return cached ? new Date(cached.savedAt) : null;
  });
  const [stale, setStale] = useState(() => readCache<T>(key) !== null);
  const [error, setError] = useState<Error | null>(null);
  const [loaded, setLoaded] = useState(false);
  const [attempt, setAttempt] = useState(0);

  const fetcherRef = useRef(fetcher);
  fetcherRef.current = fetcher;

  useEffect(() => {
    const cached = readCache<T>(key);
    setData(cached?.data);
    setSavedAt(cached ? new Date(cached.savedAt) : null);
    setStale(cached !== null);
    setError(null);
    setLoaded(false);
  }, [key]);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    fetcherRef
      .current(controller.signal)
      .then(result => {
        if (cancelled) return;
        setData(result);
        setSavedAt(new Date());
        setStale(false);
        setError(null);
        setLoaded(true);
        writeCache(key, result);
      })
      .catch((reason: unknown) => {
        if (cancelled || controller.signal.aborted) return;
        setError(
          reason instanceof Error ? reason : new Error(String(reason))
        );
        setLoaded(true);
      });

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [key, attempt]);

  useEffect(() => {
    if (!pollMs || pollMs <= 0) return;

    const timer = globalThis.setInterval(() => {
      if (globalThis.document?.visibilityState === "hidden") return;
      setAttempt(value => value + 1);
    }, pollMs);

    return () => globalThis.clearInterval(timer);
  }, [key, pollMs]);

  const refresh = useCallback(() => {
    setAttempt(value => value + 1);
  }, []);

  return {
    data,
    loading: !loaded && data === undefined,
    error,
    stale,
    savedAt,
    refresh,
  };
};
