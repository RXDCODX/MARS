import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import { SpotifyAuth } from "@/shared/api";
import { defaultApiConfig } from "@/shared/api/api-config";
import { RootState } from "@/shared/api/http-clients/RootState";
import type { SpotifyAuthStatusResult } from "@/shared/api/types/data-contracts";
import type { OperationResult } from "@/shared/types/OperationResult";
import { useToastModal } from "@/shared/utils/ToastModal";

/**
 * Провайдер, из которого SoundRequest берёт треки.
 *
 * Значение хранится в `RootState` под ключом `SoundRequestProvider`, поэтому
 * переключение видно и бэкенду, и всем открытым пультам.
 */
export const SOUND_REQUEST_PROVIDER_KEY = "SoundRequestProvider";

export const PROVIDER_YOUTUBE = "YouTube";
export const PROVIDER_SPOTIFY = "Spotify";

export type SoundRequestProviderName =
  | typeof PROVIDER_YOUTUBE
  | typeof PROVIDER_SPOTIFY;

const parseProvider = (value?: string): SoundRequestProviderName =>
  value?.trim().toLowerCase() === PROVIDER_SPOTIFY.toLowerCase()
    ? PROVIDER_SPOTIFY
    : PROVIDER_YOUTUBE;

export interface SoundRequestProviderState {
  provider: SoundRequestProviderName;
  /** Первичное чтение значения из `RootState`. */
  isLoading: boolean;
  /** Запись уже началась и ещё не завершилась. */
  isSaving: boolean;
  isDisabled: boolean;
  toggle: () => Promise<void>;
  reload: () => Promise<void>;
}

/**
 * Чтение и переключение провайдера SoundRequest.
 *
 * Раньше эта логика жила внутри `PlayerToolbar`, и любая новая раскладка
 * пульта вынуждена была копировать полсотни строк вместе с проверкой
 * привязанного Spotify-аккаунта. Хук оставляет раскладке только оформление.
 */
export const useSoundRequestProvider = (): SoundRequestProviderState => {
  const { showToast } = useToastModal();
  const spotifyAuthApi = useMemo(() => new SpotifyAuth(defaultApiConfig), []);

  const [provider, setProvider] =
    useState<SoundRequestProviderName>(PROVIDER_YOUTUBE);
  const [isLoading, setIsLoading] = useState(true);
  const [isSaving, setIsSaving] = useState(false);

  // Ответ сервера приходит асинхронно и может обогнать размонтирование
  // раскладки. Без этого флага обновление состояния после teardown падало
  // с «window is not defined» уже вне теста: в консоли CI это выглядело как
  // упавший набор тестов, хотя все тесты проходили.
  const isMountedReference = useRef(true);

  useEffect(
    () => () => {
      isMountedReference.current = false;
    },
    []
  );

  const reload = useCallback(async () => {
    setIsLoading(true);

    try {
      const client = new RootState(defaultApiConfig);
      const response = await client.rootStateDetail(SOUND_REQUEST_PROVIDER_KEY);
      const operation = response.data;

      if (!isMountedReference.current) {
        return;
      }

      setProvider(
        operation.success
          ? parseProvider(operation.data?.value)
          : PROVIDER_YOUTUBE
      );
    } catch {
      if (!isMountedReference.current) {
        return;
      }

      setProvider(PROVIDER_YOUTUBE);
    } finally {
      if (isMountedReference.current) {
        setIsLoading(false);
      }
    }
  }, []);

  useEffect(() => {
    void reload();
  }, [reload]);

  const toggle = useCallback(async () => {
    const nextProvider =
      provider === PROVIDER_YOUTUBE ? PROVIDER_SPOTIFY : PROVIDER_YOUTUBE;

    setIsSaving(true);

    try {
      if (nextProvider === PROVIDER_SPOTIFY) {
        const statusResponse = await spotifyAuthApi.spotifyAuthStatusList();
        const statusOperation =
          statusResponse.data as OperationResult<SpotifyAuthStatusResult>;
        const isSpotifyLinked =
          statusOperation.success && Boolean(statusOperation.data?.isLinked);

        if (!isSpotifyLinked) {
          showToast({
            success: false,
            message:
              "Spotify аккаунт не подключен. Подключите его в админ-панели: /spotify",
          });
          return;
        }
      }

      const client = new RootState(defaultApiConfig);
      const response = await client.rootStateCreate({
        name: SOUND_REQUEST_PROVIDER_KEY,
        value: nextProvider,
        description: "Активный провайдер SoundRequest (YouTube/Spotify)",
        typeDescription: "enum: SoundRequestProvider",
      });
      const operation = response.data;

      if (operation.success) {
        setProvider(nextProvider);
        showToast({
          success: true,
          message: `Провайдер переключен: ${nextProvider}`,
        });
        return;
      }

      showToast({
        success: false,
        message: operation.message ?? "Не удалось переключить провайдер",
      });
    } catch (error) {
      showToast({
        success: false,
        message:
          error instanceof Error
            ? error.message
            : "Ошибка при переключении провайдера",
      });
    } finally {
      setIsSaving(false);
    }
  }, [provider, showToast, spotifyAuthApi]);

  return {
    provider,
    isLoading,
    isSaving,
    isDisabled: isLoading || isSaving,
    toggle,
    reload,
  };
};
