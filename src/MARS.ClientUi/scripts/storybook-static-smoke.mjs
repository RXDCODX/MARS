import { createServer } from "node:http";
import { readFile, stat } from "node:fs/promises";
import { extname, join, resolve, sep } from "node:path";

import { chromium } from "playwright";

/**
 * Smoke собранного Storybook.
 *
 * Проверяет то, чего не видят тесты историй: сборка отдаётся под base `/MARS/`,
 * ассеты и MSW-воркер резолвятся, история открывается, кнопка активации
 * работает, статичные изображение и видео действительно загружаются.
 *
 * Аргументы: <dir> <base> <port>, по умолчанию `storybook-static`, затем
 * `STORYBOOK_BASE` или `/MARS/`, затем `4173`.
 */

const rootDirectory = resolve(process.argv[2] ?? "storybook-static");
const basePath = normalizeBase(
  process.argv[3] ?? process.env.STORYBOOK_BASE ?? "/MARS/"
);
const port = Number(process.argv[4] ?? 4173);
const origin = `http://127.0.0.1:${port}`;

const MIME_TYPES = {
  ".html": "text/html; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".mjs": "text/javascript; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".map": "application/json; charset=utf-8",
  ".svg": "image/svg+xml",
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".jpeg": "image/jpeg",
  ".gif": "image/gif",
  ".webp": "image/webp",
  ".mp3": "audio/mpeg",
  ".wav": "audio/wav",
  ".ogg": "audio/ogg",
  ".mp4": "video/mp4",
  ".webm": "video/webm",
  ".woff": "font/woff",
  ".woff2": "font/woff2",
  ".ttf": "font/ttf",
  ".ico": "image/x-icon",
};

function normalizeBase(value) {
  const withLeading = value.startsWith("/") ? value : `/${value}`;
  return withLeading.endsWith("/") ? withLeading : `${withLeading}/`;
}

function resolveFile(urlPath) {
  let withoutQuery;

  try {
    withoutQuery = decodeURIComponent(urlPath.split("?")[0]);
  } catch {
    // Кривой `%` в пути — это 404, а не падение процесса в async-хендлере.
    return null;
  }

  if (!withoutQuery.startsWith(basePath)) {
    return null;
  }

  const relative = withoutQuery.slice(basePath.length);
  const candidate = resolve(join(rootDirectory, relative));

  if (
    candidate !== rootDirectory &&
    !candidate.startsWith(rootDirectory + sep)
  ) {
    return null;
  }

  return candidate;
}

async function serveFile(request, response) {
  const urlPath = request.url ?? "/";
  let filePath = resolveFile(urlPath);

  if (filePath === null) {
    response.writeHead(404).end("not found");
    return;
  }

  try {
    const info = await stat(filePath);

    if (info.isDirectory()) {
      filePath = join(filePath, "index.html");
    }

    const body = await readFile(filePath);
    const type =
      MIME_TYPES[extname(filePath).toLowerCase()] ?? "application/octet-stream";

    response.writeHead(200, { "Content-Type": type }).end(body);
  } catch {
    response.writeHead(404).end("not found");
  }
}

/**
 * Шум, который не означает поломку собранного Storybook.
 *
 * favicon и sourcemap часто отсутствуют в статике, а MSW пишет свои сообщения.
 * Настоящие ошибки скриптов и разметки приходят через `pageerror` и не
 * фильтруются; сломанные картинки ловит проверка загрузки ниже.
 */
const IGNORED_CONSOLE_ERRORS = [/favicon\.ico/i, /\.map(\?|$)/i, /sourcemap/i];

function isIgnorableConsoleError(text) {
  return IGNORED_CONSOLE_ERRORS.some(pattern => pattern.test(text));
}

async function main() {
  const server = createServer((request, response) => {
    void serveFile(request, response);
  });

  await new Promise(resolveListen =>
    server.listen(port, "127.0.0.1", resolveListen)
  );

  const failures = [];
  let browser;

  try {
    browser = await chromium.launch({
      args: ["--autoplay-policy=no-user-gesture-required"],
    });

    const page = await browser.newPage();
    const consoleErrors = [];

    page.on("console", message => {
      const text = message.text();

      if (message.type() === "error" && !isIgnorableConsoleError(text)) {
        consoleErrors.push(text);
      }
    });
    page.on("pageerror", error => consoleErrors.push(String(error)));

    const workerResponse = await page.request.get(
      `${origin}${basePath}mockServiceWorker.js`
    );

    if (workerResponse.status() !== 200) {
      failures.push(
        `MSW worker: ожидался 200, получен ${workerResponse.status()} (${basePath}mockServiceWorker.js)`
      );
    }

    const managerResponse = await page.goto(`${origin}${basePath}`, {
      waitUntil: "domcontentloaded",
    });

    if (managerResponse === null || managerResponse.status() !== 200) {
      failures.push(
        `Менеджер: ожидался 200, получен ${managerResponse?.status() ?? "нет ответа"}`
      );
    }

    const storyResponse = await page.goto(
      `${origin}${basePath}iframe.html?id=stream-components-randommem--default`,
      { waitUntil: "load" }
    );

    if (storyResponse === null || storyResponse.status() !== 200) {
      failures.push(
        `История: ожидался 200, получен ${storyResponse?.status() ?? "нет ответа"}`
      );
    }

    await page.waitForSelector('[data-testid="story-activate"]', {
      timeout: 20_000,
    });
    await page.click('[data-testid="story-activate"]');

    await page.waitForFunction(
      () => {
        const image = document.querySelector("img");

        return image !== null && image.complete && image.naturalWidth > 0;
      },
      { timeout: 15_000 }
    );

    // Следующий вариант RandomMem — видео. В статике проверяется и оно:
    // headless Chromium без нужного кодека не дойдёт до HAVE_CURRENT_DATA.
    await page.click('[data-testid="story-next"]');

    await page.waitForFunction(
      () => {
        const video = document.querySelector("video");

        return (
          video !== null &&
          video.readyState >= 2 &&
          video.videoWidth > 0 &&
          video.videoHeight > 0
        );
      },
      { timeout: 20_000 }
    );

    if (consoleErrors.length > 0) {
      failures.push(`Ошибки в консоли:\n${consoleErrors.join("\n")}`);
    }
  } catch (error) {
    // Проверки ниже по потоку бросают исключения; уже накопленные failures
    // должны быть напечатаны, иначе причина теряется.
    failures.push(String(error));
  } finally {
    if (browser !== undefined) {
      await browser.close().catch(() => undefined);
    }

    await new Promise(resolveClose => server.close(resolveClose));
  }

  if (failures.length > 0) {
    console.error("Storybook static smoke провален:");

    for (const failure of failures) {
      console.error(` - ${failure}`);
    }

    process.exit(1);
  }

  console.log("Storybook static smoke пройден");
}

main().catch(error => {
  console.error(error);
  process.exit(1);
});
