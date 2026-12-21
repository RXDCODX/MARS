import type { MediaCookieProvider } from "@/shared/api/manual/youtubeCookies";

export interface MediaCookieConsoleScript {
  siteUrl: string;
  fileName: string;
  code: string;
}

/**
 * Скрипты для вставки в консоль браузера на сайте провайдера.
 *
 * Собирают доступные `document.cookie` в Netscape-формат, который принимает
 * `NetscapeCookieJar` на сервере, скачивают файл и пробуют скопировать текст в
 * буфер. HttpOnly-cookies консоли страницы не видны — это предупреждение есть
 * в интерфейсе рядом со скриптом.
 */
export const MEDIA_COOKIE_CONSOLE_SCRIPTS: Record<
  MediaCookieProvider,
  MediaCookieConsoleScript
> = {
  youtube: {
    siteUrl: "https://www.youtube.com",
    fileName: "cookies-youtube.txt",
    code: String.raw`(() => {
  const ROOTS = ["youtube.com", "google.com", "googlevideo.com"];
  const SITE_HINT = "https://www.youtube.com";
  const FILE_NAME = "cookies-youtube.txt";
  const host = location.hostname.toLowerCase();
  const root = ROOTS.find(item => host === item || host.endsWith("." + item));
  if (!root) {
    console.error("Откройте " + SITE_HINT + " и запустите скрипт на этой странице.");
    return;
  }
  const secure = location.protocol === "https:" ? "TRUE" : "FALSE";
  const cookies = new Map();
  const pairs = document.cookie ? document.cookie.split(";") : [];
  for (const pair of pairs) {
    const trimmed = pair.trim();
    const index = trimmed.indexOf("=");
    if (index <= 0) continue;
    const name = trimmed.slice(0, index).trim();
    const value = trimmed.slice(index + 1);
    if (!name || /[\s\u0000-\u001f\u007f]/.test(name) || /[\u0000-\u001f\u007f]/.test(value)) continue;
    cookies.set(name, value);
  }
  if (cookies.size === 0) {
    console.error("В document.cookie нет доступных cookies. Войдите в аккаунт и повторите.");
    return;
  }
  const lines = [];
  for (const [name, value] of cookies) {
    lines.push(["." + root, "TRUE", "/", secure, "0", name, value].join("\t"));
  }
  const text = "# Netscape HTTP Cookie File\n" + lines.join("\n") + "\n";
  const blob = new Blob([text], { type: "text/plain;charset=utf-8" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = FILE_NAME;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
  if (navigator.clipboard && navigator.clipboard.writeText) {
    navigator.clipboard.writeText(text).then(
      () => console.log("Готово: " + cookies.size + " cookies, файл " + FILE_NAME + " скачан, текст скопирован в буфер."),
      () => console.log("Готово: " + cookies.size + " cookies, файл " + FILE_NAME + " скачан.")
    );
  } else {
    console.log("Готово: " + cookies.size + " cookies, файл " + FILE_NAME + " скачан.");
  }
})();
`,
  },
  "yandex-music": {
    siteUrl: "https://music.yandex.ru",
    fileName: "cookies-yandex-music.txt",
    code: String.raw`(() => {
  const ROOTS = ["yandex.ru", "yandex.com", "yandex.net", "yandex.kz", "yandex.by", "yandex.ua"];
  const SITE_HINT = "https://music.yandex.ru";
  const FILE_NAME = "cookies-yandex-music.txt";
  const host = location.hostname.toLowerCase();
  const root = ROOTS.find(item => host === item || host.endsWith("." + item));
  if (!root) {
    console.error("Откройте " + SITE_HINT + " и запустите скрипт на этой странице.");
    return;
  }
  const secure = location.protocol === "https:" ? "TRUE" : "FALSE";
  const cookies = new Map();
  const pairs = document.cookie ? document.cookie.split(";") : [];
  for (const pair of pairs) {
    const trimmed = pair.trim();
    const index = trimmed.indexOf("=");
    if (index <= 0) continue;
    const name = trimmed.slice(0, index).trim();
    const value = trimmed.slice(index + 1);
    if (!name || /[\s\u0000-\u001f\u007f]/.test(name) || /[\u0000-\u001f\u007f]/.test(value)) continue;
    cookies.set(name, value);
  }
  if (cookies.size === 0) {
    console.error("В document.cookie нет доступных cookies. Войдите в аккаунт и повторите.");
    return;
  }
  const lines = [];
  for (const [name, value] of cookies) {
    lines.push(["." + root, "TRUE", "/", secure, "0", name, value].join("\t"));
  }
  const text = "# Netscape HTTP Cookie File\n" + lines.join("\n") + "\n";
  const blob = new Blob([text], { type: "text/plain;charset=utf-8" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = FILE_NAME;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
  if (navigator.clipboard && navigator.clipboard.writeText) {
    navigator.clipboard.writeText(text).then(
      () => console.log("Готово: " + cookies.size + " cookies, файл " + FILE_NAME + " скачан, текст скопирован в буфер."),
      () => console.log("Готово: " + cookies.size + " cookies, файл " + FILE_NAME + " скачан.")
    );
  } else {
    console.log("Готово: " + cookies.size + " cookies, файл " + FILE_NAME + " скачан.");
  }
})();
`,
  },
};
