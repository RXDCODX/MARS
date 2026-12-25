import { useEffect, useState } from "react";

import { tekkenApi, type TekkenOverlayDto } from "@/shared/api/tekken";
import { messageOf } from "@/shared/types/OperationResult";

export const TEKKEN_OVERLAY_POLL_INTERVAL_MS = 10_000;

/** Данные оверлея видимы, если идёт слежение с данными или есть ошибка. */
export function isTekkenOverlayVisible(data: TekkenOverlayDto): boolean {
  return (
    (data.isTracking && data.target !== null && data.stats !== null) ||
    Boolean(data.errorMessage)
  );
}

/**
 * Опрос `/api/Tekken/overlay` раз в 10 секунд и объединение ошибки запроса с
 * последними известными данными. Возвращает `null`, пока нет ни данных, ни
 * ошибки, чтобы оверлей оставался прозрачным.
 */
export function useTekkenOverlayData(): TekkenOverlayDto | null {
  const [data, setData] = useState<TekkenOverlayDto | null>(null);
  const [requestError, setRequestError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    let inFlight = false;

    const poll = async () => {
      if (inFlight) {
        return;
      }

      inFlight = true;

      try {
        const next = await tekkenApi.getOverlay();

        if (!active) {
          return;
        }

        setData(next);
        setRequestError(null);
      } catch (error) {
        if (!active) {
          return;
        }

        setRequestError(
          messageOf(error, "Не удалось получить статистику Tekken")
        );
      } finally {
        inFlight = false;
      }
    };

    void poll();
    const timer = window.setInterval(() => {
      void poll();
    }, TEKKEN_OVERLAY_POLL_INTERVAL_MS);

    return () => {
      active = false;
      window.clearInterval(timer);
    };
  }, []);

  if (!data && !requestError) {
    return null;
  }

  return data
    ? { ...data, errorMessage: data.errorMessage ?? requestError }
    : {
        isTracking: false,
        target: null,
        stats: null,
        errorMessage: requestError,
        lastSuccessAtUtc: null,
      };
}
