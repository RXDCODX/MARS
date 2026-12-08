import { getApiBaseUrl } from "@/shared/api/api-config";

export interface RoulettePrize {
  id: string;
  image: string;
  text: string;
}

export type PrizeLoadStatus = "idle" | "loading" | "ready" | "error";

export interface OperationResult<T> {
  success: boolean;
  result?: T;
  errorMessage?: string;
}

export async function fetchRoulettePrizeCatalog(
  endpoint: string
): Promise<RoulettePrize[]> {
  const response = await fetch(`${getApiBaseUrl()}${endpoint}`);
  const payload = (await response.json()) as OperationResult<RoulettePrize[]>;

  if (!response.ok || !payload.success || !payload.result) {
    throw new Error(
      payload.errorMessage || "Prize catalog could not be loaded."
    );
  }

  return payload.result.map(prize => ({
    id: String(prize.id),
    image: prize.image,
    text: prize.text ?? "",
  }));
}
