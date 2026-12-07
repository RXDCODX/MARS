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
  selector = "img",
  timeout = 4000
): Promise<HTMLImageElement> {
  return waitForElement<HTMLImageElement>(
    scope,
    selector,
    image => image.complete && image.naturalWidth > 0,
    timeout,
    "Картинка не загрузилась"
  );
}

/**
 * Ждёт, пока видео загрузит первые кадры.
 *
 * `readyState >= 2` — HAVE_CURRENT_DATA: кодеки проверились и данные для
 * текущей позиции есть. Элемент без поддерживаемого источника сюда не дойдёт.
 */
export async function waitForVideoReady(
  scope: ParentNode,
  selector = "video",
  timeout = 8000
): Promise<HTMLVideoElement> {
  return waitForElement<HTMLVideoElement>(
    scope,
    selector,
    video => video.readyState >= 2 && video.videoWidth > 0,
    timeout,
    "Видео не загрузило первые кадры"
  );
}

async function waitForElement<T extends Element>(
  scope: ParentNode,
  selector: string,
  isReady: (element: T) => boolean,
  timeout: number,
  label: string
): Promise<T> {
  try {
    return (await waitFor(
      () => {
        const element = scope.querySelector<T>(selector);

        return element !== null && isReady(element) ? element : null;
      },
      { timeout }
    )) as T;
  } catch (error) {
    throw new Error(`${label}: ${selector} не готов за ${timeout} мс`, {
      cause: error,
    });
  }
}
