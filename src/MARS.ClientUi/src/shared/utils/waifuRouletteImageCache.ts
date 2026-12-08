import { getApiBaseUrl } from "@/shared/api/api-config";

import type { RoulettePrize } from "@/shared/utils/roulettePrizeCatalog";

export const ROULETTE_PLACEHOLDER_IMAGE =
  "data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHdpZHRoPSIxIiBoZWlnaHQ9IjEiPjwvc3ZnPg==";

function buildProxyUrl(url: string): string {
  return `${getApiBaseUrl()}/api/WaifuRoll/images/proxy?url=${encodeURIComponent(url)}`;
}

const dataUrlCache = new Map<string, string>();
const inFlightCache = new Map<string, Promise<string>>();

const MAX_CONCURRENT_IMAGE_FETCHES = 4;
let activeImageFetches = 0;
const imageFetchQueue: Array<() => void> = [];

function acquireImageFetchSlot(): Promise<void> {
  if (activeImageFetches < MAX_CONCURRENT_IMAGE_FETCHES) {
    activeImageFetches += 1;
    return Promise.resolve();
  }

  return new Promise(resolve => {
    imageFetchQueue.push(() => {
      activeImageFetches += 1;
      resolve();
    });
  });
}

function releaseImageFetchSlot(): void {
  activeImageFetches = Math.max(0, activeImageFetches - 1);
  const next = imageFetchQueue.shift();
  if (next) {
    next();
  }
}

function readFileAsDataUrl(blob: Blob): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => {
      if (typeof reader.result === "string") {
        resolve(reader.result);
      } else {
        reject(new Error("Image could not be converted to base64."));
      }
    };
    reader.onerror = () =>
      reject(
        reader.error ?? new Error("Image could not be converted to base64.")
      );
    reader.readAsDataURL(blob);
  });
}

export async function fetchRouletteImageDataUrl(url: string): Promise<string> {
  if (!url) {
    throw new Error("Image URL is empty.");
  }

  if (url.startsWith("data:") || url.startsWith("blob:")) {
    return url;
  }

  const cached = dataUrlCache.get(url);
  if (cached) {
    return cached;
  }

  const inFlight = inFlightCache.get(url);
  if (inFlight) {
    return inFlight;
  }

  const promise = (async () => {
    await acquireImageFetchSlot();

    const controller = new AbortController();
    const timeout = window.setTimeout(() => controller.abort(), 30000);

    try {
      const response = await fetch(buildProxyUrl(url), {
        signal: controller.signal,
      });

      if (!response.ok) {
        throw new Error(`Image request failed with ${response.status}.`);
      }

      const blob = await response.blob();
      if (!blob.type.startsWith("image/")) {
        throw new Error("Image response has an invalid content type.");
      }

      const dataUrl = await readFileAsDataUrl(blob);
      dataUrlCache.set(url, dataUrl);
      return dataUrl;
    } finally {
      window.clearTimeout(timeout);
      releaseImageFetchSlot();
      inFlightCache.delete(url);
    }
  })();

  inFlightCache.set(url, promise);
  return promise;
}

export async function hydrateRoulettePrizeImages(
  prizes: RoulettePrize[]
): Promise<RoulettePrize[]> {
  return Promise.all(
    prizes.map(async prize => {
      if (!prize.image) {
        return prize;
      }

      try {
        const image = await fetchRouletteImageDataUrl(prize.image);
        return { ...prize, image };
      } catch {
        return { ...prize, image: ROULETTE_PLACEHOLDER_IMAGE };
      }
    })
  );
}
