/**
 * Ожидание условия с таймаутом.
 *
 * `expect.poll` не типизирован в `storybook/test`, поэтому стори ждут явно:
 * проверка повторяется до успеха или до истечения таймаута.
 */
export async function waitFor<T>(
  check: () => T,
  {
    timeout = 3000,
    interval = 50,
  }: { timeout?: number; interval?: number } = {}
): Promise<T> {
  const startedAt = Date.now();

  for (;;) {
    const value = check();

    if (value) {
      return value;
    }

    if (Date.now() - startedAt >= timeout) {
      throw new Error(`waitFor: условие не выполнено за ${timeout} мс`);
    }

    await new Promise(resolve => setTimeout(resolve, interval));
  }
}

/**
 * Ждёт, пока картинка действительно загрузится.
 *
 * Наличие `<img>` ничего не говорит: при 404 тег есть, а содержимого нет.
 * Стори проверяют рендер статики, поэтому ждут `complete` и ненулевую
 * натуральную ширину — иначе битый путь к ассету проходит зелёным.
 */
export async function waitForImageLoaded(
  scope: ParentNode,
  timeout = 5000
): Promise<HTMLImageElement> {
  return (await waitFor(
    () => {
      const image = scope.querySelector("img");

      if (image === null || !image.complete || image.naturalWidth === 0) {
        return null;
      }

      return image;
    },
    { timeout }
  )) as HTMLImageElement;
}

/**
 * Ждёт, пока видео загрузит первые кадры.
 *
 * `readyState >= 2` — HAVE_CURRENT_DATA: кодеки проверились и данные для
 * текущей позиции есть. Элемент без поддерживаемого источника сюда не дойдёт.
 */
export async function waitForVideoReady(
  scope: ParentNode,
  timeout = 10000
): Promise<HTMLVideoElement> {
  return (await waitFor(
    () => {
      const video = scope.querySelector("video");

      if (video === null || video.readyState < 2 || video.videoWidth === 0) {
        return null;
      }

      return video;
    },
    { timeout }
  )) as HTMLVideoElement;
}
