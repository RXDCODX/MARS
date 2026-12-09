/**
 * Конверт ответа MARS: `{ success, result, errorMessage }` (Admin) или
 * `{ success, data, message }` (часть сервисов). Возвращает полезную нагрузку
 * либо бросает ошибку с сообщением сервера.
 */
export const unwrapEnvelope = <T>(body: unknown): T => {
  if (typeof body !== "object" || body === null) {
    throw new Error("Некорректный ответ сервера");
  }

  const envelope = body as {
    success?: boolean;
    result?: T;
    data?: T;
    message?: string | null;
    errorMessage?: string | null;
  };

  if (typeof envelope.success === "boolean" && !envelope.success) {
    throw new Error(
      envelope.errorMessage ?? envelope.message ?? "Запрос завершился ошибкой"
    );
  }

  const payload = envelope.data !== undefined ? envelope.data : envelope.result;
  if (payload === undefined) {
    throw new Error("Сервер не вернул данные");
  }

  return payload as T;
};
