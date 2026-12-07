import * as a11yAddonAnnotations from "@storybook/addon-a11y/preview";
import { setProjectAnnotations } from "@storybook/react-vite";

import * as projectAnnotations from "./preview";

// This is an important step to apply the right configuration when testing your stories.
// More info at: https://storybook.js.org/docs/api/portable-stories/portable-stories-vitest#setprojectannotations
setProjectAnnotations([a11yAddonAnnotations, projectAnnotations]);

/**
 * Браузерный прогон не считает падением `AbortError` от медиа.
 *
 * Стори монтируют и размонтируют видео и аудио между кейсами. Когда элемент
 * исчезает из документа во время `play()`, Chromium отвергает промис с
 * `AbortError: The play() request was interrupted because the media was removed
 * from the document`. Это не ошибка приложения: обработчик в компоненте
 * ловит отказ, но браузер успевает сообщить о нём как о необработанном.
 */
if (typeof window !== "undefined") {
  window.addEventListener("unhandledrejection", event => {
    const reason: unknown = event.reason;

    if (reason instanceof DOMException && reason.name === "AbortError") {
      event.preventDefault();
    }
  });
}
