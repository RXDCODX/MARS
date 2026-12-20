import { useEffect, useState } from "react";

import { defaultApiConfig } from "@/shared/api/api-config";
import { TwitchUsers } from "@/shared/api/http-clients/TwitchUsers";
import type { TwitchUserDto } from "@/shared/api/types/data-contracts";

export const resolveTwitchDisplayName = (
  displayName: string | null | undefined,
  profile: TwitchUserDto | null | undefined,
  twitchId?: string | null,
  fallback = "Неизвестный пользователь"
): string =>
  displayName?.trim() ||
  profile?.displayName?.trim() ||
  profile?.userLogin?.trim() ||
  twitchId?.trim() ||
  fallback;

const cache = new Map<string, TwitchUserDto | null>();
const pending = new Map<string, Promise<TwitchUserDto | null>>();
const client = new TwitchUsers(defaultApiConfig);

export const clearTwitchUserProfileCache = (): void => {
  cache.clear();
  pending.clear();
};

const loadProfile = async (twitchId: string): Promise<TwitchUserDto | null> => {
  const cached = cache.get(twitchId);
  if (cached !== undefined) {
    return cached;
  }

  const inFlight = pending.get(twitchId);
  if (inFlight) {
    return inFlight;
  }

  const request = client
    .twitchUsersDetail(twitchId)
    .then(response => {
      const result = response?.data;
      const profile = result?.success ? (result.data ?? null) : null;
      if (result?.success) {
        cache.set(twitchId, profile);
        return profile;
      }
      // Явный «пользователя нет» кэшируем, а сетевую ошибку — нет: иначе один
      // 502 от недоступного Twitch-сервиса навсегда оставляет в списке ID.
      if (result) {
        cache.set(twitchId, null);
      }
      return null;
    })
    .catch(() => null)
    .finally(() => {
      pending.delete(twitchId);
    });

  pending.set(twitchId, request);
  return request;
};

export function useTwitchUserProfile(
  twitchId?: string | null
): TwitchUserDto | null {
  const normalizedId = twitchId?.trim() ?? "";
  const [profile, setProfile] = useState<TwitchUserDto | null>(() =>
    normalizedId ? (cache.get(normalizedId) ?? null) : null
  );

  useEffect(() => {
    if (!normalizedId) {
      setProfile(null);
      return;
    }

    let cancelled = false;
    const cached = cache.get(normalizedId);
    if (cached !== undefined) {
      setProfile(cached);
      return;
    }

    void loadProfile(normalizedId).then(result => {
      if (!cancelled) {
        setProfile(result);
      }
    });

    return () => {
      cancelled = true;
    };
  }, [normalizedId]);

  return profile;
}
