import { Button, Drawer } from "antd";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useSearchParams } from "react-router-dom";

import { StateBlock } from "@/components/ui";
import TwitchAccountsStatus from "@/components/TwitchAccountsStatus/TwitchAccountsStatus";
import type { ChannelRewardRecord } from "@/shared/api";
import { ChannelRewardsManager } from "@/shared/api/http-clients/ChannelRewardsManager";
import { useAsyncResource, useMediaQuery } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";
import { useToastModal } from "@/shared/utils/ToastModal";

import RewardSettingsPanel from "./components/RewardSettingsPanel";
import RewardsList from "./components/RewardsList";
import type { BulkProgress } from "./components/RewardsToolbar";
import RewardsToolbar from "./components/RewardsToolbar";
import type {
  RewardDraft,
  RewardSort,
  RewardStatusFilter,
} from "./rewardsState";
import {
  filterRewards,
  hasUnsavedChanges,
  mergeRewardDraft,
  readRewardsPayload,
  sortRewards,
  summarizeRewards,
  toUpdateDto,
} from "./rewardsState";
import styles from "./TwitchRewardsPage.module.scss";

const TwitchRewardsPage: React.FC = () => {
  const api = useMemo(() => new ChannelRewardsManager(), []);
  const { showToast } = useToastModal();
  const isNarrow = useMediaQuery("(max-width: 1024px)");

  const [searchParameters, setSearchParameters] = useSearchParams();

  const [rewards, setRewards] = useState<ChannelRewardRecord[]>([]);
  const [drafts, setDrafts] = useState<Record<string, RewardDraft>>({});
  const [query, setQuery] = useState("");
  const [statusFilter, setStatusFilter] = useState<RewardStatusFilter>("all");
  const [sort, setSort] = useState<RewardSort>("source");
  const [refreshing, setRefreshing] = useState(false);
  const [syncing, setSyncing] = useState(false);
  const [savingId, setSavingId] = useState<string>();
  const [bulk, setBulk] = useState<BulkProgress>();
  const [panelError, setPanelError] = useState("");
  const [drawerOpen, setDrawerOpen] = useState(false);

  const fetchRewards = useCallback(async () => {
    const response = await api.channelRewardsManagerLocalList();

    return readRewardsPayload(response.data);
  }, [api]);

  const {
    data,
    loading,
    error: loadError,
    retry,
  } = useAsyncResource(fetchRewards, [fetchRewards]);

  useEffect(() => {
    if (data) {
      setRewards(data);
    }
  }, [data]);

  const selectedId = searchParameters.get("reward") ?? "";

  const selectedReward = useMemo(
    () => rewards.find(reward => reward.id === selectedId) ?? rewards[0],
    [rewards, selectedId]
  );

  const summary = useMemo(() => summarizeRewards(rewards), [rewards]);

  const visibleRewards = useMemo(
    () => sortRewards(filterRewards(rewards, query, statusFilter), sort),
    [rewards, query, statusFilter, sort]
  );

  const dirtyCount = useMemo(
    () =>
      rewards.filter(reward =>
        hasUnsavedChanges(reward, drafts[reward.id] ?? {})
      ).length,
    [rewards, drafts]
  );

  const isSaving = savingId !== undefined;
  const isBusy = isSaving || bulk !== undefined || syncing || refreshing;

  const applyPatch = useCallback((id: string, patch: RewardDraft) => {
    setDrafts(previous => ({
      ...previous,
      [id]: { ...previous[id], ...patch },
    }));
  }, []);

  const resetDraft = useCallback((id: string) => {
    setDrafts(previous => {
      const next = { ...previous };
      delete next[id];
      return next;
    });
  }, []);

  /** Убирает одно поле черновика, не теряя остальные правки награды. */
  const dropDraftField = useCallback((id: string, field: keyof RewardDraft) => {
    setDrafts(previous => {
      const draft = previous[id];

      if (!draft) {
        return previous;
      }

      const rest = { ...draft };
      delete rest[field];

      const next = { ...previous };

      if (Object.keys(rest).length === 0) {
        delete next[id];
      } else {
        next[id] = rest;
      }

      return next;
    });
  }, []);

  const selectReward = useCallback(
    (id: string) => {
      setSearchParameters(
        previous => {
          const next = new URLSearchParams(previous);
          next.set("reward", id);
          return next;
        },
        { replace: true }
      );
      setPanelError("");

      if (isNarrow) {
        setDrawerOpen(true);
      }
    },
    [isNarrow, setSearchParameters]
  );

  /** Фоновое перечитывание списка: не мигает спиннером и не сбрасывает выбор. */
  const refreshSilently = useCallback(async (): Promise<boolean> => {
    try {
      setRewards(await fetchRewards());
      return true;
    } catch {
      return false;
    }
  }, [fetchRewards]);

  const reload = useCallback(async () => {
    setRefreshing(true);
    try {
      setRewards(await fetchRewards());
      showToast({ success: true, message: "Список наград обновлён" });
    } catch (error_) {
      showToast({
        success: false,
        message: messageOf(error_, "Не удалось обновить список наград"),
      });
    } finally {
      setRefreshing(false);
    }
  }, [fetchRewards, showToast]);

  const syncAll = useCallback(async () => {
    setSyncing(true);
    try {
      await api.channelRewardsManagerSyncCreate();
      const refreshed = await refreshSilently();

      showToast(
        refreshed
          ? { success: true, message: "Награды синхронизированы" }
          : {
              success: false,
              message: "Награды синхронизированы, но список не обновился",
            }
      );
    } catch (error_) {
      showToast({
        success: false,
        message: messageOf(error_, "Не удалось синхронизировать награды"),
      });
    } finally {
      setSyncing(false);
    }
  }, [api, refreshSilently, showToast]);

  const saveReward = useCallback(
    async (reward: ChannelRewardRecord) => {
      setSavingId(reward.id);
      setPanelError("");
      try {
        await api.channelRewardsManagerLocalUpdate(
          reward.id,
          toUpdateDto(reward, drafts[reward.id] ?? {})
        );
        await api.channelRewardsManagerSyncCreate();
        resetDraft(reward.id);

        const refreshed = await refreshSilently();

        showToast(
          refreshed
            ? {
                success: true,
                message: `Награда «${reward.title}» сохранена и синхронизирована`,
              }
            : {
                success: false,
                message: "Настройки сохранены, но список не обновился",
              }
        );
      } catch (error_) {
        const message = messageOf(error_, "Не удалось сохранить настройки");
        setPanelError(message);
        showToast({ success: false, message });
      } finally {
        setSavingId(undefined);
      }
    },
    [api, drafts, refreshSilently, resetDraft, showToast]
  );

  const disableReward = useCallback(
    async (reward: ChannelRewardRecord) => {
      setSavingId(reward.id);
      setPanelError("");
      try {
        await api.channelRewardsManagerLocalUpdate(reward.id, {
          isEnabled: false,
        });
        await api.channelRewardsManagerSyncCreate();
        dropDraftField(reward.id, "isEnabled");

        const refreshed = await refreshSilently();

        showToast(
          refreshed
            ? { success: true, message: `Награда «${reward.title}» отключена` }
            : {
                success: false,
                message: "Награда отключена, но список не обновился",
              }
        );
      } catch (error_) {
        const message = messageOf(error_, "Не удалось отключить награду");
        setPanelError(message);
        showToast({ success: false, message });
      } finally {
        setSavingId(undefined);
      }
    },
    [api, dropDraftField, refreshSilently, showToast]
  );

  const runBulk = useCallback(
    async (shouldEnable: boolean) => {
      const targets = visibleRewards;

      if (targets.length === 0) {
        return;
      }

      setBulk({ done: 0, total: targets.length });
      setPanelError("");

      try {
        for (const reward of targets) {
          await api.channelRewardsManagerLocalUpdate(reward.id, {
            isEnabled: shouldEnable,
          });
          setBulk(previous =>
            previous ? { ...previous, done: previous.done + 1 } : previous
          );
        }

        await api.channelRewardsManagerSyncCreate();

        // Массовое действие авторитетнее черновика: сохранённый флаг включения
        // сбрасывается, остальные правки награды остаются.
        setDrafts(previous => {
          const next = { ...previous };

          for (const reward of targets) {
            const draft = next[reward.id];

            if (!draft) {
              continue;
            }

            const rest = { ...draft };
            delete rest.isEnabled;

            if (Object.keys(rest).length === 0) {
              delete next[reward.id];
            } else {
              next[reward.id] = rest;
            }
          }

          return next;
        });

        const refreshed = await refreshSilently();
        const resultWord = shouldEnable ? "включено" : "отключено";

        showToast(
          refreshed
            ? {
                success: true,
                message: `${resultWord[0].toUpperCase()}${resultWord.slice(1)} наград: ${targets.length}`,
              }
            : {
                success: false,
                message: `Изменения применены, но список не обновился`,
              }
        );
      } catch (error_) {
        showToast({
          success: false,
          message: messageOf(error_, "Не удалось применить массовое действие"),
        });
      } finally {
        setBulk(undefined);
      }
    },
    [api, refreshSilently, showToast, visibleRewards]
  );

  const showSelectedInFilter = useCallback(() => {
    setQuery("");
    setStatusFilter("all");
  }, []);

  const resetFilters = useCallback(() => {
    setQuery("");
    setStatusFilter("all");
    setSort("source");
  }, []);

  const panelReward = selectedReward
    ? mergeRewardDraft(selectedReward, drafts[selectedReward.id] ?? {})
    : undefined;

  const panelDirty = selectedReward
    ? hasUnsavedChanges(selectedReward, drafts[selectedReward.id] ?? {})
    : false;

  const isOutOfFilter =
    selectedReward !== undefined &&
    visibleRewards.every(reward => reward.id !== selectedReward.id);

  const settingsPanel =
    selectedReward && panelReward ? (
      <RewardSettingsPanel
        reward={panelReward}
        dirty={panelDirty}
        isSaving={savingId === selectedReward.id}
        isBusy={isBusy}
        error={panelError}
        isOutOfFilter={isOutOfFilter}
        onChange={patch => applyPatch(selectedReward.id, patch)}
        onSave={() => void saveReward(selectedReward)}
        onDisable={() => void disableReward(selectedReward)}
        onReset={() => resetDraft(selectedReward.id)}
        onShowInFilter={showSelectedInFilter}
      />
    ) : (
      <StateBlock.Empty description="Выберите награду из списка" />
    );

  return (
    <div className={styles.page} data-testid="twitch-rewards-page">
      <TwitchAccountsStatus />
      <RewardsToolbar
        summary={summary}
        visibleCount={visibleRewards.length}
        dirtyCount={dirtyCount}
        query={query}
        status={statusFilter}
        sort={sort}
        refreshing={refreshing}
        syncing={syncing}
        bulk={bulk}
        isBusy={isBusy}
        onQueryChange={setQuery}
        onStatusChange={setStatusFilter}
        onSortChange={setSort}
        onReload={() => void reload()}
        onSync={() => void syncAll()}
        onBulk={shouldEnable => void runBulk(shouldEnable)}
      />

      {loading && rewards.length === 0 ? (
        <StateBlock.Loading
          description="Загрузка наград..."
          data-testid="loading-spinner"
        />
      ) : loadError && rewards.length === 0 ? (
        <StateBlock.Error
          title="Ошибка загрузки наград"
          subTitle={messageOf(loadError, "Не удалось загрузить награды")}
          extra={
            <Button onClick={retry} aria-label="Повторить загрузку">
              Повторить
            </Button>
          }
          data-testid="error-state"
        />
      ) : rewards.length === 0 ? (
        <StateBlock.Empty
          description="Награды не найдены"
          data-testid="empty-state"
        />
      ) : (
        <div className={styles.layout}>
          <section className={styles.listColumn} aria-label="Список наград">
            {visibleRewards.length === 0 ? (
              <div className={styles.noMatch}>
                <p>По поиску и фильтру ничего не найдено</p>
                <Button onClick={resetFilters}>Сбросить фильтры</Button>
              </div>
            ) : (
              <RewardsList
                rewards={visibleRewards}
                drafts={drafts}
                selectedId={selectedReward?.id ?? ""}
                onSelect={selectReward}
              />
            )}
            <p className={styles.listCount}>
              Показано {visibleRewards.length} из {summary.total}
            </p>
          </section>

          <aside className={styles.panelColumn} aria-label="Настройки награды">
            {settingsPanel}
          </aside>
        </div>
      )}

      {isNarrow && drawerOpen && selectedReward ? (
        <Drawer
          open
          onClose={() => setDrawerOpen(false)}
          placement="right"
          width="min(100%, 34rem)"
          zIndex={1200}
          title="Настройки награды"
          styles={{ body: { padding: 0 } }}
        >
          {settingsPanel}
        </Drawer>
      ) : undefined}
    </div>
  );
};

export default TwitchRewardsPage;
