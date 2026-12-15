import { describe, expect, it } from "vitest";

import { waitFor, waitForImageLoaded, waitForVideoReady } from "./waitFor";

describe("storybook waitFor", () => {
  it("сразу возвращает truthy значение", async () => {
    await expect(waitFor(() => 42)).resolves.toBe(42);
  });

  it("повторяет проверку до успеха", async () => {
    let calls = 0;
    const value = await waitFor(
      () => {
        calls += 1;
        return calls >= 3 ? "ready" : null;
      },
      { timeout: 2000, interval: 5 }
    );
    expect(value).toBe("ready");
    expect(calls).toBeGreaterThanOrEqual(3);
  });

  it("бросает по истечении таймаута", async () => {
    await expect(
      waitFor(() => null, { timeout: 60, interval: 10 })
    ).rejects.toThrow("waitFor: условие не выполнено за 60 мс");
  });

  it("waitForImageLoaded находит готовую картинку", async () => {
    const scope = document.createElement("div");
    const img = document.createElement("img");
    Object.defineProperties(img, {
      complete: { value: true, configurable: true },
      naturalWidth: { value: 640, configurable: true },
    });
    scope.append(img);
    await expect(waitForImageLoaded(scope)).resolves.toBe(img);
  });

  it("waitForImageLoaded бросает с cause при неготовности", async () => {
    const scope = document.createElement("div");
    scope.append(document.createElement("img"));
    await expect(waitForImageLoaded(scope, "img", 60)).rejects.toThrow(
      "Картинка не загрузилась: img не готов за 60 мс"
    );
  });

  it("waitForVideoReady находит готовое видео и бросает для пустого", async () => {
    const scope = document.createElement("div");
    const video = document.createElement("video");
    Object.defineProperties(video, {
      readyState: { value: 3, configurable: true },
      videoWidth: { value: 1920, configurable: true },
    });
    scope.append(video);
    await expect(waitForVideoReady(scope)).resolves.toBe(video);

    const empty = document.createElement("div");
    await expect(waitForVideoReady(empty, "video", 60)).rejects.toThrow(
      "Видео не загрузило первые кадры"
    );
  });
});
