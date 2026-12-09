import {
  Badge,
  Button,
  Card,
  Checkbox,
  Col,
  Flex,
  Input,
  InputNumber,
  Row,
  Space,
  Spin,
} from "antd";
import { memo, useCallback, useMemo, useState } from "react";

import { StateBlock } from "@/components/ui";
import { ChannelRewardRecord } from "@/shared/api";
import { ChannelRewardsManager } from "@/shared/api/http-clients/ChannelRewardsManager";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";

import styles from "./TwitchRewardsPage.module.scss";

interface RewardCardProperties {
  reward: ChannelRewardRecord;
  current: ChannelRewardRecord;
  saving: boolean;
  onDraft: (patch: Partial<ChannelRewardRecord>) => void;
  onSave: () => void;
  onDisable: () => void;
}

const RewardCard = memo(
  ({
    reward,
    current,
    saving,
    onDraft,
    onSave,
    onDisable,
  }: RewardCardProperties) => (
    <Card className={styles.card} aria-label={`Награда ${reward.title}`}>
      <Flex justify="space-between" align="start">
        <Space direction="vertical" style={{ width: "100%" }}>
          <strong className="text-[15px]">{reward.title}</strong>
          <div className="text-sm text-[var(--site-text-secondary)]">
            {reward.prompt}
          </div>
          <Space wrap>
            <Badge text={`Стоимость: ${reward.cost}`} />
            <Badge text={`ID: ${reward.twitchRewardId || "—"}`} />
            <Badge
              text={reward.isUserInputRequired ? "Требует ввод" : "Без ввода"}
            />
          </Space>

          <Row gutter={12}>
            <Col span={6}>
              <Checkbox
                checked={current.isEnabled}
                onChange={event => onDraft({ isEnabled: event.target.checked })}
                aria-label="Включена"
              >
                Включена
              </Checkbox>
            </Col>
            <Col span={6}>
              <Checkbox
                checked={current.isMaxPerStreamEnabled}
                onChange={event =>
                  onDraft({ isMaxPerStreamEnabled: event.target.checked })
                }
                aria-label="Лимит на стрим"
              >
                Лимит на стрим
              </Checkbox>
              <InputNumber
                value={current.maxPerStream}
                onChange={v => onDraft({ maxPerStream: v ?? undefined })}
                disabled={!current.isMaxPerStreamEnabled}
                min={1}
                style={{ width: "100%" }}
                aria-label="Максимум на стрим"
              />
            </Col>
            <Col span={6}>
              <Checkbox
                checked={current.isMaxPerUserPerStreamEnabled}
                onChange={event =>
                  onDraft({
                    isMaxPerUserPerStreamEnabled: event.target.checked,
                  })
                }
                aria-label="Лимит на пользователя"
              >
                Лимит на пользователя
              </Checkbox>
              <InputNumber
                value={current.maxPerUserPerStream}
                onChange={v => onDraft({ maxPerUserPerStream: v ?? undefined })}
                disabled={!current.isMaxPerUserPerStreamEnabled}
                min={1}
                style={{ width: "100%" }}
                aria-label="Максимум на пользователя"
              />
            </Col>
            <Col span={6}>
              <Checkbox
                checked={current.isGlobalCooldownEnabled}
                onChange={event =>
                  onDraft({ isGlobalCooldownEnabled: event.target.checked })
                }
                aria-label="Cooldown"
              >
                Cooldown
              </Checkbox>
              <InputNumber
                value={current.globalCooldownSeconds}
                onChange={v =>
                  onDraft({ globalCooldownSeconds: v ?? undefined })
                }
                disabled={!current.isGlobalCooldownEnabled}
                min={0}
                style={{ width: "100%" }}
                aria-label="Cooldown секунды"
              />
            </Col>
          </Row>

          <Checkbox
            checked={current.shouldRedemptionsSkipRequestQueue}
            onChange={event =>
              onDraft({
                shouldRedemptionsSkipRequestQueue: event.target.checked,
              })
            }
            aria-label="Пропускать очередь запросов"
          >
            Пропускать очередь запросов
          </Checkbox>

          <Space>
            <Button
              type="primary"
              onClick={onSave}
              loading={saving}
              aria-label={`Сохранить ${reward.title}`}
            >
              Сохранить
            </Button>
            <Button
              danger
              onClick={onDisable}
              loading={saving}
              aria-label={`Отключить ${reward.title}`}
            >
              Отключить
            </Button>
          </Space>
        </Space>
      </Flex>
    </Card>
  )
);

const TwitchRewardsPage: React.FC = () => {
  const api = useMemo(() => new ChannelRewardsManager(), []);

  const [rewards, setRewards] = useState<ChannelRewardRecord[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [filter, setFilter] = useState("");
  const [syncing, setSyncing] = useState(false);
  const [savingId, setSavingId] = useState<string | null>(null);
  const [drafts, setDrafts] = useState<
    Record<string, Partial<ChannelRewardRecord>>
  >({});

  const loadRewards = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const result = await api.channelRewardsManagerLocalList();
      const data = result.data?.result ?? [];
      setRewards((data as ChannelRewardRecord[]).filter(r => !r.isDeleted));
    } catch (error_) {
      const message = messageOf(error_, "Не удалось загрузить награды");
      setError(message);
    } finally {
      setLoading(false);
    }
  }, [api]);

  const {
    loading: resourceLoading,
    error: resourceError,
    retry,
  } = useAsyncResource(async () => {
    await loadRewards();
    return;
  }, [loadRewards]);

  const setDraft = useCallback(
    (id: string, patch: Partial<ChannelRewardRecord>) => {
      setDrafts(previous => ({
        ...previous,
        [id]: { ...previous[id], ...patch },
      }));
    },
    []
  );

  const effective = useCallback(
    (reward: ChannelRewardRecord) => ({
      ...reward,
      ...drafts[reward.id],
    }),
    [drafts]
  );

  const saveSettings = useCallback(
    async (reward: ChannelRewardRecord) => {
      const current = effective(reward);
      setSavingId(reward.id);
      setError("");
      try {
        await api.channelRewardsManagerLocalUpdate(reward.id, {
          isEnabled: current.isEnabled,
          isMaxPerStreamEnabled: current.isMaxPerStreamEnabled,
          maxPerStream: current.isMaxPerStreamEnabled
            ? current.maxPerStream
            : undefined,
          isMaxPerUserPerStreamEnabled: current.isMaxPerUserPerStreamEnabled,
          maxPerUserPerStream: current.isMaxPerUserPerStreamEnabled
            ? current.maxPerUserPerStream
            : undefined,
          isGlobalCooldownEnabled: current.isGlobalCooldownEnabled,
          globalCooldownSeconds: current.isGlobalCooldownEnabled
            ? current.globalCooldownSeconds
            : undefined,
          shouldRedemptionsSkipRequestQueue:
            current.shouldRedemptionsSkipRequestQueue,
        });
        await api.channelRewardsManagerSyncCreate();
        setDrafts(previous => {
          const next = { ...previous };
          delete next[reward.id];
          return next;
        });
        await loadRewards();
      } catch (error_) {
        setError(messageOf(error_, "Не удалось сохранить настройки"));
      } finally {
        setSavingId(null);
      }
    },
    [api, effective, loadRewards]
  );

  const disableReward = useCallback(
    async (reward: ChannelRewardRecord) => {
      setSavingId(reward.id);
      setError("");
      try {
        await api.channelRewardsManagerLocalUpdate(reward.id, {
          isEnabled: false,
        });
        await api.channelRewardsManagerSyncCreate();
        await loadRewards();
      } catch (error_) {
        setError(messageOf(error_, "Не удалось отключить награду"));
      } finally {
        setSavingId(null);
      }
    },
    [api, loadRewards]
  );

  const syncAll = useCallback(async () => {
    setSyncing(true);
    setError("");
    try {
      await api.channelRewardsManagerSyncCreate();
      await loadRewards();
    } catch (error_) {
      setError(messageOf(error_, "Не удалось синхронизировать награды"));
    } finally {
      setSyncing(false);
    }
  }, [api, loadRewards]);

  const filteredRewards = useMemo(() => {
    if (!filter.trim()) return rewards;
    const q = filter.toLowerCase();
    return rewards.filter(r =>
      [r.title, r.prompt, r.id].some(v => (v || "").toLowerCase().includes(q))
    );
  }, [rewards, filter]);

  const isLoading = loading || resourceLoading;
  const errorText = error || (resourceError ? resourceError.message : "");

  if (errorText) {
    return (
      <div className={styles.page} data-testid="twitch-rewards-page">
        <StateBlock.Error
          title="Ошибка загрузки наград"
          subTitle={errorText}
          extra={
            <Button onClick={retry} aria-label="Повторить загрузку">
              Повторить
            </Button>
          }
          data-testid="error-state"
        />
      </div>
    );
  }

  if (isLoading && rewards.length === 0) {
    return (
      <div className={styles.page} data-testid="twitch-rewards-page">
        <StateBlock.Loading
          description="Загрузка наград..."
          data-testid="loading-spinner"
        />
      </div>
    );
  }

  if (filteredRewards.length === 0) {
    return (
      <div className={styles.page} data-testid="twitch-rewards-page">
        <Flex
          justify="space-between"
          align="center"
          className="mb-5 flex-wrap gap-3"
        >
          <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
            Твич награды
          </h1>
          <Space>
            <Input
              placeholder="Поиск"
              value={filter}
              onChange={event => setFilter(event.target.value)}
              style={{ width: 220 }}
              aria-label="Поиск наград"
            />
            <Button onClick={syncAll} disabled={syncing || isLoading}>
              {syncing ? <Spin size="small" /> : "Синхронизировать"}
            </Button>
            <Button onClick={loadRewards} disabled={isLoading}>
              {isLoading ? <Spin size="small" /> : "Обновить"}
            </Button>
          </Space>
        </Flex>
        <StateBlock.Empty
          description="Награды не найдены"
          data-testid="empty-state"
        />
      </div>
    );
  }

  return (
    <div className={styles.page} data-testid="twitch-rewards-page">
      <Flex
        justify="space-between"
        align="center"
        className="mb-5 flex-wrap gap-3"
      >
        <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
          Твич награды
        </h1>
        <Space>
          <Input
            placeholder="Поиск"
            value={filter}
            onChange={event => setFilter(event.target.value)}
            style={{ width: 220 }}
            aria-label="Поиск наград"
          />
          <Button onClick={syncAll} disabled={syncing || isLoading}>
            {syncing ? <Spin size="small" /> : "Синхронизировать"}
          </Button>
          <Button onClick={loadRewards} disabled={isLoading}>
            {isLoading ? <Spin size="small" /> : "Обновить"}
          </Button>
        </Space>
      </Flex>

      <Space direction="vertical" style={{ width: "100%" }}>
        {filteredRewards.map(reward => {
          const current = effective(reward);
          return (
            <RewardCard
              key={reward.id}
              reward={reward}
              current={current}
              saving={savingId === reward.id}
              onDraft={patch => setDraft(reward.id, patch)}
              onSave={() => void saveSettings(reward)}
              onDisable={() => void disableReward(reward)}
            />
          );
        })}
      </Space>
    </div>
  );
};

export default TwitchRewardsPage;
