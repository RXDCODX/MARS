export interface RoulettePrize {
  id: string;
  image: string;
  text: string;
}

export type PrizeLoadStatus = "idle" | "loading" | "ready" | "error";

export const ROULETTE_PLACEHOLDER_IMAGE =
  "data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHdpZHRoPSIxIiBoZWlnaHQ9IjEiPjwvc3ZnPg==";

const dataUrlCache = new Map<string, string>();
const inFlightCache = new Map<string, Promise<string>>();

function buildProxyUrl(url: string): string {
  return `/api/WaifuRoll/images/proxy?url=${encodeURIComponent(url)}`;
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
    reader.onerror = () => reject(reader.error ?? new Error("Image could not be converted to base64."));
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
    const controller = new AbortController();
    const timeout = window.setTimeout(() => controller.abort(), 5000);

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

export interface OperationResult<T> {
  success: boolean;
  result?: T;
  errorMessage?: string;
}

export async function fetchRoulettePrizeCatalog(
  endpoint: string
): Promise<RoulettePrize[]> {
  const response = await fetch(endpoint);
  const payload = (await response.json()) as OperationResult<RoulettePrize[]>;

  if (!response.ok || !payload.success || !payload.result) {
    throw new Error(payload.errorMessage || "Prize catalog could not be loaded.");
  }

  return payload.result.map(prize => ({
    id: String(prize.id),
    image: prize.image,
    text: prize.text ?? "",
  }));
}