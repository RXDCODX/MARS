import { useEffect, useState } from "react";

import {
  getServiceApiKey,
  subscribeServiceApiKey,
} from "@/shared/api/serviceApiKey";

/**
 * Ключ доступа как состояние React.
 *
 * Чтение идёт только при первом рендере; дальше подписка на события модуля
 * обновляет значение при сохранении и удалении, в том числе из соседней вкладки.
 * Так шапка и модалка показывают одно и то же без ручного опроса `localStorage`.
 */
export function useServiceApiKey(): string | null {
  const [key, setKey] = useState<string | null>(() => getServiceApiKey());

  useEffect(() => subscribeServiceApiKey(setKey), []);

  return key;
}
