import { Alert, Button, Card, Input, Spin } from "antd";
import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";

import { StateBlock } from "@/components/ui";
import { SpotifyAuth } from "@/shared/api";
import {
  OperationResult,
  SpotifyAuthStartResult,
  SpotifyAuthStatusResult,
} from "@/shared/api/types/data-contracts";
import { useAsyncResource } from "@/shared/hooks";
import { useToastModal } from "@/shared/utils/ToastModal";

import styles from "./SpotifyAuthManager.module.scss";

const MASKED_VALUE = "████████████";

const SpotifyAuthManager: React.FC = () => {
  const [clientId, setClientId] = useState("");
  const [clientSecret, setClientSecret] = useState("");
  const [isLoading, setIsLoading] = useState(false);
  const { showToast } = useToastModal();

  const apiClient = useMemo(() => new SpotifyAuth(), []);
  const statusRefreshTimeoutReference = useRef<ReturnType<
    typeof setTimeout
  > | null>(null);

  useEffect(
    () => () => {
      if (statusRefreshTimeoutReference.current !== null) {
        clearTimeout(statusRefreshTimeoutReference.current);
        statusRefreshTimeoutReference.current = null;
      }
    },
    []
  );

  const resource = useAsyncResource<SpotifyAuthStatusResult | null>(
    async signal => {
      const response = await apiClient.spotifyAuthStatusList();
      if (signal.aborted) {
        return null;
      }
      const result = response.data;
      if (!result.success) {
        throw new Error(
          result.message || "Не удалось проверить статус Spotify"
        );
      }
      return result.data ?? null;
    },
    [apiClient]
  );

  const status = resource.data ?? null;
  const isCheckingStatus = resource.loading;

  useEffect(() => {
    if (status?.hasClientCredentials) {
      setClientId(MASKED_VALUE);
      setClientSecret(MASKED_VALUE);
    } else {
      setClientId("");
      setClientSecret("");
    }
  }, [status]);

  const checkAuthStatus = useCallback(() => {
    resource.retry();
  }, [resource]);

  const handleStartAuth = async () => {
    if (
      !clientId ||
      !clientSecret ||
      clientId === MASKED_VALUE ||
      clientSecret === MASKED_VALUE
    ) {
      showToast({
        success: false,
        message: "Пожалуйста, введите ClientId и ClientSecret",
      });
      return;
    }

    setIsLoading(true);
    try {
      const response = await apiClient.spotifyAuthStartCreate({
        clientId: clientId.trim(),
        clientSecret: clientSecret.trim(),
        redirectUri: `${location.origin}/api/SpotifyAuth/callback`,
      });
      const result = response.data as OperationResult<SpotifyAuthStartResult>;

      if (result.success && result.data?.authUrl) {
        showToast({
          success: true,
          message: "Открываю Spotify для авторизации...",
        });
        window.open(result.data.authUrl, "_blank");

        if (statusRefreshTimeoutReference.current !== null) {
          clearTimeout(statusRefreshTimeoutReference.current);
        }

        statusRefreshTimeoutReference.current = setTimeout(() => {
          statusRefreshTimeoutReference.current = null;
          checkAuthStatus();
        }, 2000);
      } else {
        showToast({
          success: false,
          message: result.message || "Ошибка при старте авторизации",
        });
      }
    } catch {
      showToast({
        success: false,
        message: "Ошибка при старте авторизации",
      });
    } finally {
      setIsLoading(false);
    }
  };

  const handleDisconnect = async () => {
    if (!globalThis.confirm("Вы уверены, что хотите отключить Spotify?")) {
      return;
    }

    setIsLoading(true);
    try {
      const response = await apiClient.spotifyAuthDisconnectCreate();
      const result = response.data as OperationResult;
      if (result.success) {
        showToast({
          success: true,
          message: "Spotify аккаунт отключен",
        });
        resource.retry();
      } else {
        showToast({
          success: false,
          message: result.message || "Ошибка при отключении",
        });
      }
    } catch {
      showToast({
        success: false,
        message: "Ошибка при отключении",
      });
    } finally {
      setIsLoading(false);
    }
  };

  if (isCheckingStatus) {
    return (
      <Card className={styles.spotifyManager}>
        <StateBlock.Loading message="Проверяю статус Spotify..." />
      </Card>
    );
  }

  if (resource.error) {
    return (
      <Card className={styles.spotifyManager}>
        <StateBlock.Error title="Ошибка" subTitle={resource.error.message} />
        <div className="mt-4 flex justify-center">
          <Button onClick={checkAuthStatus}>Повторить</Button>
        </div>
      </Card>
    );
  }

  return (
    <Card className={styles.spotifyManager}>
      <div className={styles.header}>
        <h3>🎵 Spotify для SoundRequest</h3>
      </div>
      {status?.isLinked && (
        <Alert
          type="success"
          className={styles.statusAlert}
          message={
            <div className={styles.statusContent}>
              <div className={styles.profileBlock}>
                {status.avatarUrl && (
                  <img
                    src={status.avatarUrl}
                    alt={`Аватар ${status.displayName || status.userId || "Spotify"}`}
                    className={styles.avatar}
                  />
                )}

                <div>
                  <strong>Spotify подключен</strong>
                  <p className={styles.userInfo}>
                    👤 {status.displayName || status.userId || "Без имени"}
                  </p>
                  {status.userId && (
                    <p className={styles.nickInfo}>
                      🏷️ Никнейм: @{status.userId}
                    </p>
                  )}
                  {status.product && (
                    <p className={styles.productInfo}>
                      🎼 Тариф: {status.product}
                    </p>
                  )}
                  {status.deviceId && (
                    <p className={styles.deviceInfo}>
                      🎧 Устройство: {status.deviceId}
                    </p>
                  )}
                </div>
              </div>
              <Button
                danger
                onClick={handleDisconnect}
                disabled={isLoading}
                className={styles.disconnectBtn}
              >
                Отключить
              </Button>
            </div>
          }
        />
      )}

      {!status?.isLinked && (
        <div className={styles.formContainer}>
          <div style={{ marginBottom: 12 }}>
            <label style={{ display: "block", marginBottom: 4 }}>
              Spotify Client ID
            </label>
            <Input
              type="text"
              placeholder="Введите Client ID"
              value={clientId}
              onChange={e => setClientId(e.target.value)}
              disabled={isLoading || status?.hasClientCredentials}
            />
            <span
              style={{
                display: "block",
                marginTop: 4,
                color: "#8c8c8c",
                fontSize: 12,
              }}
            >
              Получите на{" "}
              <a
                href="https://developer.spotify.com/dashboard"
                target="_blank"
                rel="noreferrer"
              >
                Spotify Developer Dashboard
              </a>
            </span>
          </div>

          <div style={{ marginBottom: 12 }}>
            <label style={{ display: "block", marginBottom: 4 }}>
              Spotify Client Secret
            </label>
            <Input.Password
              placeholder="Введите Client Secret"
              value={clientSecret}
              onChange={e => setClientSecret(e.target.value)}
              disabled={isLoading || status?.hasClientCredentials}
            />
            <span
              style={{
                display: "block",
                marginTop: 4,
                color: "#8c8c8c",
                fontSize: 12,
              }}
            >
              Никогда не делитесь этим ключом
            </span>
          </div>

          <div className={styles.buttonGroup}>
            <Button
              type="primary"
              onClick={handleStartAuth}
              disabled={isLoading || !clientId || !clientSecret}
              className={styles.connectBtn}
              style={{
                background: isLoading ? undefined : "#52c41a",
                borderColor: isLoading ? undefined : "#52c41a",
              }}
            >
              {isLoading ? (
                <>
                  <Spin size="small" style={{ marginRight: 8 }} />
                  Подключение...
                </>
              ) : (
                "Подключить Spotify"
              )}
            </Button>
          </div>

          {status?.hasClientCredentials && !status?.isLinked && (
            <Alert
              type="warning"
              message="⚠️ Учетные данные сохранены, но аккаунт еще не подключен. Нажмите кнопку выше для авторизации."
              style={{ marginTop: 12 }}
            />
          )}
        </div>
      )}

      <div className={styles.info}>
        <h5>ℹ️ Информация</h5>
        <ul>
          <li>
            Spotify режим позволяет заказывать треки из Spotify вместо YouTube
          </li>
          <li>
            После подключения приватные ключи хранятся безопасно только на
            сервере
          </li>
          <li>
            Управление соединением работает как Songify: берет активное
            устройство Spotify
          </li>
        </ul>
      </div>
    </Card>
  );
};

export default SpotifyAuthManager;
