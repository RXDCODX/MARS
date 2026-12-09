import axios from "axios";

import { unwrapEnvelope } from "./envelope";

const API = (import.meta.env.VITE_API_BASE_URL ?? "").replace(/\/+$/, "");

export interface SoundRequestSummary {
  queueCount: number;
  currentTrack: string | null;
}

export interface RandomMemType {
  id: number;
  name: string;
  count: number;
}

export const homeCardsApi = {
  waifuCount: async (signal?: AbortSignal): Promise<number> => {
    const response = await axios.get(`${API}/api/WaifuRoll/waifus`, { signal });
    const waifus = unwrapEnvelope<unknown[]>(response.data);
    return Array.isArray(waifus) ? waifus.length : 0;
  },

  soundRequest: async (signal?: AbortSignal): Promise<SoundRequestSummary> => {
    const [queueResponse, currentResponse] = await Promise.all([
      axios.get(`${API}/api/SoundRequest/queue`, { signal }),
      axios.get(`${API}/api/SoundRequest/current-song`, { signal }),
    ]);

    const queue = unwrapEnvelope<unknown[]>(queueResponse.data);
    let currentTrack: string | null = null;
    try {
      const current = unwrapEnvelope<string | null>(currentResponse.data);
      currentTrack = current && current.trim().length > 0 ? current : null;
    } catch {
      currentTrack = null;
    }

    return {
      queueCount: Array.isArray(queue) ? queue.length : 0,
      currentTrack,
    };
  },

  randomMemCount: async (signal?: AbortSignal): Promise<number> => {
    const response = await axios.get(`${API}/api/RandomMeme/count`, { signal });
    return unwrapEnvelope<number>(response.data);
  },

  randomMemTypes: async (signal?: AbortSignal): Promise<RandomMemType[]> => {
    const typesResponse = await axios.get(`${API}/api/RandomMeme/types`, { signal });
    const types = unwrapEnvelope<Array<{ id: number; name: string }>>(
      typesResponse.data
    );

    const counts = await Promise.all(
      types.map(async type => {
        const response = await axios.get(`${API}/api/RandomMeme/count`, {
          params: { typeId: type.id },
          signal,
        });
        return unwrapEnvelope<number>(response.data);
      })
    );

    return types.map((type, index) => ({
      id: type.id,
      name: type.name,
      count: counts[index] ?? 0,
    }));
  },
};
