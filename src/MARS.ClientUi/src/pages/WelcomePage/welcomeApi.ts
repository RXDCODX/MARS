import type { ServerStats } from "./WelcomePage.types";

interface ServerStatsEnvelope {
  success?: boolean;
  result?: ServerStats;
  errorMessage?: string;
}

/**
 * Загружает статистику сервера. Конверт сервиса — `{ success, result }`;
 * сетевые и парсинг-ошибки сводятся к понятному сообщению, а отмена запроса
 * пробрасывается как есть, чтобы вызывающий код мог её проигнорировать.
 */
export const loadServerStats = async (
  signal?: AbortSignal
): Promise<ServerStats> => {
  let response: Response;
  try {
    response = await fetch("/api/ServerStats", { signal });
  } catch (error) {
    if (signal?.aborted) throw error;
    throw new Error("Сервер недоступен");
  }

  let data: ServerStatsEnvelope;
  try {
    data = (await response.json()) as ServerStatsEnvelope;
  } catch (error) {
    if (signal?.aborted) throw error;
    throw new Error("Сервер недоступен");
  }

  if (data.success && data.result) {
    return data.result;
  }

  throw new Error(data.errorMessage ?? "Ошибка получения данных");
};
