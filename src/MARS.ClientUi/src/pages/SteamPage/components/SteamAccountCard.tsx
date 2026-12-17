import {
  Alert,
  Button,
  Card,
  Form,
  Input,
  Popconfirm,
  QRCode,
  Space,
  Tabs,
  Tag,
  Typography,
} from "antd";
import { KeyRound, LogOut, QrCode } from "lucide-react";
import { useEffect, useState } from "react";

import type { SteamCredentialsRequest } from "@/shared/api/steam";
import { messageOf } from "@/shared/types/OperationResult";
import { useToastModal } from "@/shared/utils/ToastModal";

import styles from "../SteamPage.module.scss";
import { useSteamStore } from "../store/useSteamStore";
import { describeAccount, guardHint, parseGuardMessage } from "../steamUi";

/** Как часто открытый QR-код сверяется со Steam, мс. */
const QR_POLL_INTERVAL_MS = 3000;

const formatWhen = (value: string | null): string => {
  if (!value) {
    return "—";
  }

  const date = new Date(value);

  return Number.isNaN(date.getTime()) ? "—" : date.toLocaleString("ru-RU");
};

/** Статус шага входа словами: QR и форма показывают его одинаково. */
const loginStatusText = (status: string): string => {
  switch (status) {
    case "pending": {
      return "Ожидаем подтверждение входа.";
    }
    case "guard-required": {
      return "Нужен код Steam Guard.";
    }
    case "succeeded": {
      return "Вход выполнен.";
    }
    default: {
      return "Вход не выполнен.";
    }
  }
};

const SteamAccountCard: React.FC = () => {
  const { showToast } = useToastModal();
  const account = useSteamStore(state => state.account);
  const qrChallengeUrl = useSteamStore(state => state.qrChallengeUrl);
  const qrStatus = useSteamStore(state => state.qrStatus);
  const loginStatus = useSteamStore(state => state.loginStatus);
  const startQr = useSteamStore(state => state.startQr);
  const pollQr = useSteamStore(state => state.pollQr);
  const login = useSteamStore(state => state.login);
  const disconnect = useSteamStore(state => state.disconnect);

  const [form] = Form.useForm<SteamCredentialsRequest>();
  const [isStartingQr, setIsStartingQr] = useState(false);
  const [isLoggingIn, setIsLoggingIn] = useState(false);
  const [isDisconnecting, setIsDisconnecting] = useState(false);

  const state = describeAccount(account);
  const guardRequirement = parseGuardMessage(loginStatus);
  const showLoginPanel = state.kind !== "connected";
  const isQrTerminal =
    qrStatus?.status === "succeeded" || qrStatus?.status === "failed";
  const shouldPollQr =
    showLoginPanel && Boolean(qrChallengeUrl) && !isQrTerminal;

  useEffect(() => {
    if (!shouldPollQr) {
      return;
    }

    let isCancelled = false;
    let isInFlight = false;
    let timerId: ReturnType<typeof setInterval> | undefined;

    const poll = async () => {
      if (isInFlight || isCancelled) {
        return;
      }

      isInFlight = true;
      try {
        const status = await pollQr();

        if (!isCancelled && status.status === "succeeded") {
          showToast({ success: true, message: "Steam-аккаунт подключён" });
        }
      } catch (error) {
        if (!isCancelled) {
          if (timerId !== undefined) {
            clearInterval(timerId);
          }
          showToast({
            success: false,
            message: messageOf(error, "Не удалось проверить QR-код"),
          });
        }
      } finally {
        isInFlight = false;
      }
    };

    // Первый опрос сразу показывает ожидание, дальше сверяемся со Steam по таймеру.
    void poll();
    timerId = setInterval(() => void poll(), QR_POLL_INTERVAL_MS);

    return () => {
      isCancelled = true;
      if (timerId !== undefined) {
        clearInterval(timerId);
      }
    };
  }, [pollQr, shouldPollQr, showToast]);

  const handleStartQr = async () => {
    setIsStartingQr(true);
    try {
      await startQr();
    } catch (error) {
      showToast({
        success: false,
        message: messageOf(error, "Не удалось начать вход по QR-коду"),
      });
    } finally {
      setIsStartingQr(false);
    }
  };

  const handleLogin = async (values: SteamCredentialsRequest) => {
    setIsLoggingIn(true);
    try {
      const status = await login({
        login: values.login.trim(),
        password: values.password,
        guardCode: values.guardCode?.trim() || null,
      });

      if (status.status === "succeeded") {
        showToast({ success: true, message: "Steam-аккаунт подключён" });
        form.resetFields();
      }
    } catch (error) {
      showToast({
        success: false,
        message: messageOf(error, "Не удалось войти в Steam"),
      });
    } finally {
      setIsLoggingIn(false);
    }
  };

  const handleDisconnect = async () => {
    setIsDisconnecting(true);
    try {
      await disconnect();
      showToast({ success: true, message: "Steam-аккаунт отключён" });
    } catch (error) {
      showToast({
        success: false,
        message: messageOf(error, "Не удалось отключить Steam-аккаунт"),
      });
    } finally {
      setIsDisconnecting(false);
    }
  };

  return (
    <Card className={styles.accountCard}>
      <div className={styles.cardHeader}>
        <div>
          <h2 className={styles.cardTitle}>Steam-аккаунт</h2>
          <p className={styles.cardHint}>
            Через этот аккаунт сервис видит друзей и их лобби. Пароль не
            сохраняется — только токен входа.
          </p>
        </div>
        <Space size="middle" wrap>
          <Tag color={state.color}>{state.label}</Tag>
          {account && (
            <Popconfirm
              title="Отключить Steam-аккаунт?"
              description="Сервис перестанет видеть лобби, пока вы не войдёте снова."
              okText="Отключить"
              cancelText="Отмена"
              okButtonProps={{ danger: true }}
              onConfirm={() => void handleDisconnect()}
            >
              <Button
                danger
                size="small"
                loading={isDisconnecting}
                icon={<LogOut size={14} aria-hidden="true" />}
              >
                Отключить
              </Button>
            </Popconfirm>
          )}
        </Space>
      </div>

      {account && (
        <dl className={styles.accountMeta}>
          <div>
            <dt>SteamID64</dt>
            <dd>
              {account.steamId64 ?? (
                <span className={styles.secondary}>уточняется после входа</span>
              )}
            </dd>
          </div>
          <div>
            <dt>Имя</dt>
            <dd>{account.accountName || "—"}</dd>
          </div>
          <div>
            <dt>Последний вход</dt>
            <dd>{formatWhen(account.lastLogonAtUtc)}</dd>
          </div>
        </dl>
      )}

      {account?.lastError && (
        <Alert
          className={styles.accountAlert}
          type="warning"
          showIcon
          message="Steam сообщает об ошибке входа"
          description={`${account.lastError} Войдите заново, чтобы восстановить связь.`}
        />
      )}

      {showLoginPanel ? (
        <Tabs
          className={styles.loginTabs}
          items={[
            {
              key: "qr",
              label: (
                <span>
                  <QrCode size={14} aria-hidden="true" /> QR-код
                </span>
              ),
              children: (
                <div className={styles.qrPanel}>
                  {qrChallengeUrl ? (
                    <>
                      <div
                        role="img"
                        aria-label="QR-код для входа в Steam"
                        className={styles.qrCode}
                      >
                        <QRCode value={qrChallengeUrl} size={180} />
                      </div>
                      <Typography.Paragraph className={styles.qrHint}>
                        Откройте Steam на телефоне, выберите «Вход по QR-коду» и
                        наведите камеру. После подтверждения вход выполнится
                        автоматически.
                      </Typography.Paragraph>
                      <Space wrap>
                        <Button
                          onClick={() => void handleStartQr()}
                          loading={isStartingQr}
                        >
                          Новый QR-код
                        </Button>
                      </Space>
                    </>
                  ) : (
                    <>
                      <Typography.Paragraph className={styles.qrHint}>
                        Сгенерируйте QR-код и подтвердите вход в мобильном
                        приложении Steam.
                      </Typography.Paragraph>
                      <Button
                        type="primary"
                        onClick={() => void handleStartQr()}
                        loading={isStartingQr}
                        icon={
                          isStartingQr ? undefined : (
                            <QrCode size={14} aria-hidden="true" />
                          )
                        }
                      >
                        Получить QR-код
                      </Button>
                    </>
                  )}

                  {qrStatus && (
                    <Alert
                      className={styles.accountAlert}
                      type={
                        qrStatus.status === "failed"
                          ? "error"
                          : qrStatus.status === "succeeded"
                            ? "success"
                            : "info"
                      }
                      showIcon
                      message={loginStatusText(qrStatus.status)}
                      description={qrStatus.message || undefined}
                    />
                  )}
                </div>
              ),
            },
            {
              key: "credentials",
              label: (
                <span>
                  <KeyRound size={14} aria-hidden="true" /> Логин и пароль
                </span>
              ),
              children: (
                <Form
                  form={form}
                  layout="vertical"
                  requiredMark="optional"
                  onFinish={values => void handleLogin(values)}
                  className={styles.credentialsForm}
                >
                  <Form.Item
                    name="login"
                    label="Логин Steam"
                    rules={[{ required: true, message: "Введите логин Steam" }]}
                  >
                    <Input autoComplete="username" placeholder="steam_login" />
                  </Form.Item>
                  <Form.Item
                    name="password"
                    label="Пароль"
                    rules={[
                      { required: true, message: "Введите пароль Steam" },
                    ]}
                  >
                    <Input.Password
                      autoComplete="current-password"
                      placeholder="Пароль"
                    />
                  </Form.Item>

                  {guardRequirement && (
                    <Alert
                      className={styles.accountAlert}
                      type="warning"
                      showIcon
                      message="Steam Guard"
                      description={guardHint(guardRequirement)}
                    />
                  )}

                  <Form.Item
                    name="guardCode"
                    label="Код Steam Guard"
                    tooltip="Одноразовый код из приложения Steam или письма."
                    rules={
                      guardRequirement
                        ? [
                            {
                              required: true,
                              message: "Введите код Steam Guard",
                            },
                          ]
                        : []
                    }
                  >
                    <Input
                      inputMode="numeric"
                      autoComplete="one-time-code"
                      placeholder="Например: ABC12"
                    />
                  </Form.Item>

                  {loginStatus && loginStatus.status !== "guard-required" && (
                    <Alert
                      className={styles.accountAlert}
                      type={loginStatus.status === "failed" ? "error" : "info"}
                      showIcon
                      message={loginStatusText(loginStatus.status)}
                      description={loginStatus.message || undefined}
                    />
                  )}

                  <Form.Item className={styles.formActions}>
                    <Button
                      type="primary"
                      htmlType="submit"
                      loading={isLoggingIn}
                    >
                      Войти
                    </Button>
                  </Form.Item>
                </Form>
              ),
            },
          ]}
        />
      ) : (
        <Typography.Paragraph className={styles.connectedNote}>
          Аккаунт подключён. Сервис получает presence друзей и отправляет ссылки
          на лобби в Discord по правилам целей.
        </Typography.Paragraph>
      )}
    </Card>
  );
};

export default SteamAccountCard;
