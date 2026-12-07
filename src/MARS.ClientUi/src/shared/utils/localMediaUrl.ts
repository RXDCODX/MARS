/**
 * Склеивает корень приложения и локальный путь к файлу из MARS.MediaStorage.
 *
 * Маршруты MediaStorage возвращают путь с ведущим «/» (например
 * `/Alerts/uploaded_mems/a.png`), а `import.meta.env.BASE_URL` тоже задаётся со
 * слешем (`/`). Прямая конкатенация давала `//Alerts/...` —
 * протокол-относительный URL, который браузер резолвил в хост «Alerts», и файл
 * не грузился. Эта функция схлопывает двойной слеш на стыке и не трогает
 * внешние URL.
 *
 * Живёт в `shared`, потому что нужна и оверлеям, и общим текстовым блокам;
 * отдельный модуль в `PyroAlerts` тянул бы оверлей в `shared`.
 */
export function resolveLocalMediaUrl(
  basePath: string | undefined,
  filePath: string
): string {
  if (/^https?:\/\//i.test(filePath) || filePath.startsWith("//")) {
    return filePath;
  }

  const base = (basePath ?? "").replace(/\/+$/, "");
  const path = filePath.startsWith("/") ? filePath : `/${filePath}`;

  return `${base}${path}`;
}
