/**
 * Фолбэк-разбор текста подсвеченного сообщения.
 *
 * Актуальный провод — `{ id, message: ChatMessageEvent, color }`, и его читает
 * `readHighlitePayload` через `normalizeChatMessage`. Этот модуль нужен только
 * для старого формата, где в `message` лежала строка текста: тогда ник и цвет
 * взять неоткуда, но плашку с текстом показать можно.
 *
 * Пустая строка и мусор отбрасываются: плашка без текста — это то же
 * «залипшее» сообщение, от которого экран уже страдал.
 */
export const readHighliteText = (decoded: unknown): string | null => {
  if (typeof decoded === "string") {
    return decoded.length > 0 ? decoded : null;
  }

  // Форма объекта тоже принимается: если сервер когда-нибудь начнёт класть
  // сообщение чата вместо строки, экран не превратится в пустую плашку, а
  // покажет текст.
  if (
    decoded !== null &&
    typeof decoded === "object" &&
    !Array.isArray(decoded)
  ) {
    const text = (decoded as { message?: unknown }).message;

    if (typeof text === "string" && text.length > 0) {
      return text;
    }
  }

  return null;
};
