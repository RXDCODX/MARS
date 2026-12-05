import { useCallback, useEffect, useRef, useState } from "react";

export interface UseAsyncResourceResult<T> {
  data: T | undefined;
  loading: boolean;
  error: Error | null;
  retry: () => void;
  abort: () => void;
}

/**
 * Универсальный хук для паттерна «загрузка при монтировании».
 *
 * Выполняет `fetcher` при монтировании и при изменении `deps`, отменяет
 * предыдущий запрос через `AbortController` и корректно обрабатывает гонки
 * (устаревший результат не перезаписывает актуальный). Повторный запуск
 * доступен через `retry()`, ручная отмена — через `abort()`.
 */
export const useAsyncResource = <T>(
  fetcher: (signal: AbortSignal) => Promise<T>,
  deps: unknown[] = []
): UseAsyncResourceResult<T> => {
  const [data, setData] = useState<T | undefined>(undefined);
  const [loading, setLoading] = useState<boolean>(true);
  const [error, setError] = useState<Error | null>(null);
  const [attempt, setAttempt] = useState<number>(0);

  const fetcherRef = useRef(fetcher);
  fetcherRef.current = fetcher;

  const controllerRef = useRef<AbortController | null>(null);
  const mountedRef = useRef<boolean>(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    controllerRef.current = controller;
    let cancelled = false;

    setLoading(true);
    setError(null);

    const run = async () => {
      try {
        const result = await fetcherRef.current(controller.signal);
        if (cancelled || controller.signal.aborted || !mountedRef.current) {
          return;
        }
        setData(result);
        setError(null);
      } catch (e) {
        if (cancelled || controller.signal.aborted || !mountedRef.current) {
          return;
        }
        setError(e instanceof Error ? e : new Error(String(e)));
      } finally {
        if (!cancelled && !controller.signal.aborted && mountedRef.current) {
          setLoading(false);
        }
      }
    };

    void run();

    return () => {
      cancelled = true;
      controller.abort();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [attempt, ...deps]);

  const retry = useCallback(() => {
    setAttempt((value) => value + 1);
  }, []);

  const abort = useCallback(() => {
    controllerRef.current?.abort();
    if (mountedRef.current) {
      setLoading(false);
    }
  }, []);

  return { data, loading, error, retry, abort };
};