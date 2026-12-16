import { Alert, Button, Card, Input, Popconfirm, Space, Tag } from "antd";
import { Check, RefreshCw, Save, Search, Trash2, X } from "lucide-react";
import { useCallback, useEffect, useState } from "react";

import TekkenAvatar from "@/components/TekkenAvatar";
import { StateBlock } from "@/components/ui";
import {
  tekkenApi,
  type TekkenStatusDto,
  type TekkenTargetPreviewDto,
} from "@/shared/api/tekken";
import { messageOf } from "@/shared/types/OperationResult";
import {
  DEFAULT_POLL_INTERVAL_SECONDS,
  formatDateTime,
  formatLostPoints,
  formatRank,
  formatSignedPoints,
  parsePollInterval,
} from "@/shared/utils/tekken-ui";
import { useToastModal } from "@/shared/utils/ToastModal";

import styles from "./TekkenPage.module.scss";

const STATUS_POLL_INTERVAL_MS = 15_000;

const StatTile = ({
  label,
  value,
  tone,
}: {
  label: string;
  value: string;
  tone?: "positive" | "negative";
}) => (
  <div className={styles.statTile}>
    <dt>{label}</dt>
    <dd
      className={
        tone === "positive"
          ? styles.positive
          : tone === "negative"
            ? styles.negative
            : undefined
      }
    >
      {value}
    </dd>
  </div>
);

const TekkenTrackingPanel: React.FC = () => {
  const { showToast } = useToastModal();
  const [status, setStatus] = useState<TekkenStatusDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [reloadToken, setReloadToken] = useState(0);

  const [tekkenIdInput, setTekkenIdInput] = useState("");
  const [preview, setPreview] = useState<TekkenTargetPreviewDto | null>(null);
  const [previewError, setPreviewError] = useState<string | null>(null);
  const [isPreviewing, setIsPreviewing] = useState(false);
  const [isConfirming, setIsConfirming] = useState(false);

  const [pollIntervalInput, setPollIntervalInput] = useState(
    String(DEFAULT_POLL_INTERVAL_SECONDS)
  );
  const [pollIntervalError, setPollIntervalError] = useState<string | null>(
    null
  );
  const [isSavingInterval, setIsSavingInterval] = useState(false);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [isClearing, setIsClearing] = useState(false);

  useEffect(() => {
    let active = true;

    const loadStatus = async () => {
      try {
        const next = await tekkenApi.getStatus();

        if (!active) {
          return;
        }

        setStatus(next);
        setLoadError(null);
      } catch (error) {
        if (!active) {
          return;
        }

        setLoadError(
          messageOf(error, "Не удалось загрузить статус слежения Tekken")
        );
      } finally {
        if (active) {
          setLoading(false);
        }
      }
    };

    void loadStatus();
    const timer = window.setInterval(() => {
      void loadStatus();
    }, STATUS_POLL_INTERVAL_MS);

    return () => {
      active = false;
      window.clearInterval(timer);
    };
  }, [reloadToken]);

  const serverPollInterval = status?.pollIntervalSeconds;

  useEffect(() => {
    if (serverPollInterval !== undefined) {
      setPollIntervalInput(String(serverPollInterval));
    }
  }, [serverPollInterval]);

  const reload = useCallback(() => {
    setLoading(true);
    setReloadToken(value => value + 1);
  }, []);

  const handlePreview = async () => {
    const tekkenId = tekkenIdInput.trim();

    if (!tekkenId) {
      setPreviewError("Введите Tekken ID игрока");
      return;
    }

    setIsPreviewing(true);
    setPreviewError(null);
    setPreview(null);

    try {
      setPreview(await tekkenApi.previewTarget(tekkenId));
    } catch (error) {
      const message = messageOf(error, "Не удалось проверить Tekken ID");
      setPreviewError(message);
      showToast({ success: false, message });
    } finally {
      setIsPreviewing(false);
    }
  };

  const handleConfirm = async () => {
    if (!preview) {
      return;
    }

    setIsConfirming(true);
    setPreviewError(null);

    try {
      const next = await tekkenApi.confirmTarget(preview.tekkenId);
      setStatus(next);
      setPreview(null);
      setTekkenIdInput("");
      setLoadError(null);
      showToast({ success: true, message: "Игрок добавлен под слежение" });
    } catch (error) {
      const message = messageOf(error, "Не удалось подтвердить цель Tekken");
      setPreviewError(message);
      showToast({ success: false, message });
    } finally {
      setIsConfirming(false);
    }
  };

  const handleCancelPreview = () => {
    setPreview(null);
    setPreviewError(null);
  };

  const handleSavePollInterval = async () => {
    const interval = parsePollInterval(pollIntervalInput);

    if (interval === null) {
      setPollIntervalError(
        "Укажите целое число от 15 до 600 секунд включительно"
      );
      return;
    }

    setPollIntervalError(null);
    setIsSavingInterval(true);

    try {
      const next = await tekkenApi.updateSettings(interval);
      setStatus(next);
      setPollIntervalInput(String(next.pollIntervalSeconds));
      setLoadError(null);
      showToast({ success: true, message: "Интервал опроса сохранён" });
    } catch (error) {
      const message = messageOf(error, "Не удалось сохранить интервал опроса");
      setPollIntervalError(message);
      showToast({ success: false, message });
    } finally {
      setIsSavingInterval(false);
    }
  };

  const handleRefresh = async () => {
    setIsRefreshing(true);

    try {
      const next = await tekkenApi.refresh();
      setStatus(next);
      setLoadError(null);
      showToast({ success: true, message: "Статистика Tekken обновлена" });
    } catch (error) {
      showToast({
        success: false,
        message: messageOf(error, "Не удалось обновить статистику Tekken"),
      });
    } finally {
      setIsRefreshing(false);
    }
  };

  const handleClear = async () => {
    setIsClearing(true);

    try {
      const next = await tekkenApi.clearTarget();
      setStatus(next);
      setPreview(null);
      setPreviewError(null);
      setLoadError(null);
      showToast({
        success: true,
        message: "Слежение остановлено, цель очищена",
      });
    } catch (error) {
      showToast({
        success: false,
        message: messageOf(error, "Не удалось остановить слежение"),
      });
    } finally {
      setIsClearing(false);
    }
  };

  const target = status?.target ?? null;
  const stats = status?.stats ?? null;
  const isTracking = Boolean(status?.isTracking);

  return (
    <div className={styles.pageWrapper}>
      <div className={styles.header}>
        <div>
          <h1>Tekken 8</h1>
          <p>
            Слежение за игроком Tekken 8 и статистика матчей за последние 24
            часа. Источник данных — MARS.Steam и API Tekken.
          </p>
        </div>
        <Button
          onClick={() => void handleRefresh()}
          loading={isRefreshing}
          aria-label="Обновить статистику Tekken сейчас"
          icon={
            isRefreshing ? undefined : (
              <RefreshCw size={14} aria-hidden="true" />
            )
          }
        >
          Обновить сейчас
        </Button>
      </div>

      {loading && !status ? (
        <Card>
          <StateBlock.Loading description="Загрузка статуса Tekken..." />
        </Card>
      ) : loadError && !status ? (
        <Card>
          <StateBlock.Error
            title="Не удалось загрузить статус Tekken"
            subTitle={loadError}
            extra={<Button onClick={reload}>Повторить</Button>}
          />
        </Card>
      ) : (
        status && (
          <Space orientation="vertical" size={16} className={styles.stack}>
            {loadError && (
              <Alert
                type="warning"
                showIcon
                title="Не удалось обновить статус Tekken"
                description={loadError}
                action={
                  <Button size="small" onClick={reload}>
                    Повторить
                  </Button>
                }
              />
            )}

            {status.errorMessage && (
              <Alert
                type="error"
                showIcon
                title="Ошибка слежения Tekken"
                description={status.errorMessage}
              />
            )}

            <Card className={styles.sectionCard}>
              <div className={styles.cardHeader}>
                <div>
                  <h2 className={styles.cardTitle}>Текущая цель</h2>
                  <p className={styles.cardHint}>
                    Кого отслеживает сервис и как часто обновляются данные.
                  </p>
                </div>
                <Tag color={isTracking ? "success" : "default"}>
                  {isTracking ? "Слежение активно" : "Слежение остановлено"}
                </Tag>
              </div>

              {target ? (
                <>
                  <div className={styles.targetRow}>
                    <TekkenAvatar
                      avatarUrl={target.avatarUrl}
                      name={target.playerName}
                      platformLabel={target.platformLabel}
                      className={styles.avatar}
                    />
                    <div className={styles.targetInfo}>
                      <span className={styles.strong}>{target.playerName}</span>
                      <span className={styles.secondary}>
                        {target.displayTekkenId} · {target.platformLabel}
                      </span>
                    </div>
                    <Popconfirm
                      title="Остановить слежение и очистить цель?"
                      description="Статистика перестанет обновляться, текущая цель будет удалена из настроек Tekken."
                      okText="Остановить и очистить"
                      cancelText="Отмена"
                      okButtonProps={{ danger: true }}
                      onConfirm={() => void handleClear()}
                    >
                      <Button
                        danger
                        loading={isClearing}
                        icon={<Trash2 size={14} aria-hidden="true" />}
                      >
                        Остановить слежение и очистить
                      </Button>
                    </Popconfirm>
                  </div>

                  <dl className={styles.metaGrid}>
                    <div>
                      <dt>Tekken ID</dt>
                      <dd className={styles.mono}>{target.displayTekkenId}</dd>
                    </div>
                    <div>
                      <dt>Платформа</dt>
                      <dd>{target.platformLabel}</dd>
                    </div>
                    {target.steamNickname &&
                      target.steamNickname !== target.playerName && (
                        <div>
                          <dt>Steam</dt>
                          <dd>{target.steamNickname}</dd>
                        </div>
                      )}
                    <div>
                      <dt>Персонаж</dt>
                      <dd>{target.mainCharaName ?? "—"}</dd>
                    </div>
                    <div>
                      <dt>Ранг</dt>
                      <dd>{formatRank(target, stats)}</dd>
                    </div>
                    <div>
                      <dt>Последнее обновление</dt>
                      <dd>{formatDateTime(status.lastSuccessAtUtc)}</dd>
                    </div>
                  </dl>
                </>
              ) : (
                <StateBlock.Empty description="Цель Tekken не выбрана. Найдите игрока по Tekken ID и подтвердите слежение." />
              )}
            </Card>

            <Card className={styles.sectionCard}>
              <div className={styles.cardHeader}>
                <div>
                  <h2 className={styles.cardTitle}>Статистика за 24 часа</h2>
                  <p className={styles.cardHint}>
                    Победы и поражения, а также изменение очков рейтинга.
                  </p>
                </div>
              </div>

              <dl className={styles.statsGrid}>
                <StatTile
                  label="Победы"
                  value={stats ? String(stats.wins) : "—"}
                />
                <StatTile
                  label="Поражения"
                  value={stats ? String(stats.losses) : "—"}
                />
                <StatTile
                  label="Получено"
                  value={stats ? formatSignedPoints(stats.pointsGained) : "—"}
                  tone="positive"
                />
                <StatTile
                  label="Потеряно"
                  value={stats ? formatLostPoints(stats.pointsLost) : "—"}
                  tone="negative"
                />
                <StatTile
                  label="Баланс"
                  value={stats ? formatSignedPoints(stats.pointsBalance) : "—"}
                />
              </dl>
            </Card>

            <Card className={styles.sectionCard}>
              <div className={styles.cardHeader}>
                <div>
                  <h2 className={styles.cardTitle}>Добавить цель</h2>
                  <p className={styles.cardHint}>
                    Введите Tekken ID игрока, проверьте кандидата и подтвердите
                    слежение.
                  </p>
                </div>
              </div>

              <div className={styles.inlineForm}>
                <label htmlFor="tekken-id-input">Tekken ID</label>
                <Input
                  id="tekken-id-input"
                  value={tekkenIdInput}
                  onChange={event => {
                    setTekkenIdInput(event.target.value);
                    setPreviewError(null);
                  }}
                  onPressEnter={() => void handlePreview()}
                  placeholder="Tekken ID игрока"
                  autoComplete="off"
                  aria-invalid={Boolean(previewError)}
                />
                <Button
                  type="primary"
                  onClick={() => void handlePreview()}
                  loading={isPreviewing}
                  icon={
                    isPreviewing ? undefined : (
                      <Search size={14} aria-hidden="true" />
                    )
                  }
                >
                  Проверить Tekken ID
                </Button>
              </div>

              {previewError && (
                <Alert
                  className={styles.inlineAlert}
                  type="error"
                  showIcon
                  title="Не удалось проверить Tekken ID"
                  description={previewError}
                />
              )}

              {preview && (
                <div className={styles.previewCard}>
                  <div className={styles.targetRow}>
                    <TekkenAvatar
                      avatarUrl={preview.avatarUrl}
                      name={preview.playerName}
                      platformLabel={preview.platformLabel}
                      className={styles.avatar}
                    />
                    <div className={styles.targetInfo}>
                      <span className={styles.strong}>
                        {preview.playerName}
                      </span>
                      <span className={styles.secondary}>
                        {preview.steamNickname
                          ? `Steam: ${preview.steamNickname}`
                          : `Steam: не привязан · ${preview.platformLabel}`}
                      </span>
                    </div>
                  </div>

                  <dl className={styles.metaGrid}>
                    <div>
                      <dt>Tekken ID</dt>
                      <dd className={styles.mono}>{preview.displayTekkenId}</dd>
                    </div>
                    <div>
                      <dt>Платформа</dt>
                      <dd>{preview.platformLabel}</dd>
                    </div>
                    <div>
                      <dt>Steam</dt>
                      <dd>{preview.steamNickname ?? "—"}</dd>
                    </div>
                    <div>
                      <dt>Персонаж</dt>
                      <dd>{preview.mainCharaName ?? "—"}</dd>
                    </div>
                    <div>
                      <dt>Ранг</dt>
                      <dd>
                        {preview.mainCharaRankName ?? "—"}
                        {preview.mainCharaRankPoint !== null
                          ? ` · ${preview.mainCharaRankPoint} очков`
                          : ""}
                      </dd>
                    </div>
                    {preview.tekkenPower !== null && (
                      <div>
                        <dt>Tekken Power</dt>
                        <dd>{preview.tekkenPower}</dd>
                      </div>
                    )}
                  </dl>

                  <Space wrap>
                    <Button
                      type="primary"
                      onClick={() => void handleConfirm()}
                      loading={isConfirming}
                      icon={
                        isConfirming ? undefined : (
                          <Check size={14} aria-hidden="true" />
                        )
                      }
                    >
                      Подтвердить и следить
                    </Button>
                    <Button
                      onClick={handleCancelPreview}
                      disabled={isConfirming}
                      icon={<X size={14} aria-hidden="true" />}
                    >
                      Отмена
                    </Button>
                  </Space>
                </div>
              )}
            </Card>

            <Card className={styles.sectionCard}>
              <div className={styles.cardHeader}>
                <div>
                  <h2 className={styles.cardTitle}>Параметры опроса</h2>
                  <p className={styles.cardHint}>
                    Как часто сервис запрашивает статистику у Tekken. Допустимо
                    от 15 до 600 секунд.
                  </p>
                </div>
              </div>

              <div className={styles.inlineForm}>
                <label htmlFor="tekken-poll-interval">
                  Интервал опроса, секунд
                </label>
                <Input
                  id="tekken-poll-interval"
                  type="number"
                  min={15}
                  max={600}
                  value={pollIntervalInput}
                  onChange={event => {
                    setPollIntervalInput(event.target.value);
                    setPollIntervalError(null);
                  }}
                  status={pollIntervalError ? "error" : undefined}
                  aria-invalid={Boolean(pollIntervalError)}
                  aria-describedby={
                    pollIntervalError ? "tekken-poll-interval-error" : undefined
                  }
                  className={styles.intervalInput}
                />
                <Button
                  type="primary"
                  onClick={() => void handleSavePollInterval()}
                  loading={isSavingInterval}
                  icon={
                    isSavingInterval ? undefined : (
                      <Save size={14} aria-hidden="true" />
                    )
                  }
                >
                  Сохранить интервал
                </Button>
              </div>

              {pollIntervalError && (
                <p
                  id="tekken-poll-interval-error"
                  className={styles.fieldError}
                  role="alert"
                >
                  {pollIntervalError}
                </p>
              )}
            </Card>
          </Space>
        )
      )}
    </div>
  );
};

export default TekkenTrackingPanel;
