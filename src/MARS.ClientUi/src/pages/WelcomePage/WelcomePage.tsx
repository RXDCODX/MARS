import { ReloadOutlined } from "@ant-design/icons";
import { Button } from "antd";
import { Suspense, useCallback, useEffect, useMemo, useState } from "react";

import { reactBitsBackgroundComponentRegistry } from "@/components/ReactBitsBackgroundsLegacy/registry";
import { StateBlock } from "@/components/ui";
import { useAsyncResource } from "@/shared/hooks";

import ConnectionCard from "./components/ConnectionCard";
import DashboardHeader from "./components/DashboardHeader";
import QuickLinksCard from "./components/QuickLinksCard";
import StatCard from "./components/StatCard";
import WeddingAnniversaryCard from "./components/WeddingAnniversaryCard";
import { loadServerStats } from "./welcomeApi";
import {
  formatBytes,
  formatRelativeTime,
  formatUptime,
} from "./welcomeFormatters";
import type { ServerStats } from "./WelcomePage.types";

const ParticlesBg = reactBitsBackgroundComponentRegistry.Particles;
const POLL_INTERVAL_MS = 3000;

const WelcomePage: React.FC = () => {
  const [liveStats, setLiveStats] = useState<ServerStats>();
  const [pollError, setPollError] = useState<string>();

  const fetchStats = useCallback(
    (signal: AbortSignal) => loadServerStats(signal),
    []
  );

  const { data, loading, error, retry } = useAsyncResource(fetchStats, []);

  const stats = liveStats ?? data;
  const errorMessage = error?.message ?? pollError;

  // Первичную загрузку делает useAsyncResource; после неё раз в 3 секунды
  // обновляем только данные, не переводя страницу в состояние загрузки.
  useEffect(() => {
    if (!data) return;

    let isCancelled = false;
    const timer = setInterval(() => {
      if (document.visibilityState === "hidden") return;

      void loadServerStats()
        .then(next => {
          if (isCancelled) return;
          setLiveStats(next);
          setPollError(undefined);
        })
        .catch(() => {
          if (!isCancelled) setPollError("Сервер недоступен");
        });
    }, POLL_INTERVAL_MS);

    return () => {
      isCancelled = true;
      clearInterval(timer);
    };
  }, [data]);

  const memoryUsedPercent = useMemo(
    () =>
      stats && stats.memoryTotalBytes > 0
        ? Math.round(
            ((stats.memoryWorkingSetBytes ?? 0) / stats.memoryTotalBytes) * 100
          )
        : 0,
    [stats]
  );

  const gcUsedPercent = useMemo(
    () =>
      stats && stats.memoryTotalBytes > 0
        ? Math.round(
            ((stats.memoryGcHeapBytes ?? 0) / stats.memoryTotalBytes) * 100
          )
        : 0,
    [stats]
  );

  const handleRetry = useCallback(() => {
    setPollError(undefined);
    retry();
  }, [retry]);

  const showLoading = loading && !stats;
  const isErrorVisible = Boolean(errorMessage) && !stats && !loading;

  return (
    <div className="relative min-h-screen" data-testid="page-welcome">
      <div
        aria-hidden="true"
        className="pointer-events-none fixed inset-0 -z-10 hidden motion-safe:block"
      >
        <Suspense fallback={undefined}>
          <ParticlesBg
            style={{ position: "absolute", inset: 0 }}
            particleCount={80}
            speed={1}
            color="#667eea"
            opacity={0.3}
          />
        </Suspense>
      </div>
      <div className="mx-auto max-w-[1200px] px-6 py-8">
        <DashboardHeader stats={stats} offline={Boolean(errorMessage)} />

        {loading && stats && (
          <span role="status" className="sr-only">
            Обновление статистики…
          </span>
        )}

        {showLoading && <StateBlock.Loading message="Загрузка статистики..." />}

        {isErrorVisible && (
          <StateBlock.Error
            title="Не удалось загрузить статистику"
            subTitle={errorMessage}
            extra={
              <Button icon={<ReloadOutlined />} onClick={handleRetry}>
                Повторить
              </Button>
            }
          />
        )}

        {stats && (
          <>
            <section
              aria-label="Основные метрики"
              className="mb-3 flex flex-wrap gap-3"
            >
              <StatCard
                title="CPU"
                value={`${stats.cpuUsagePercent}%`}
                subtitle={`${stats.processorCount ?? 0} ядер`}
                icon="⚡"
                progress={stats.cpuUsagePercent ?? 0}
                dataTestId="stat-cpu"
              />
              <StatCard
                title="Память (Working Set)"
                value={formatBytes(stats.memoryWorkingSetBytes)}
                subtitle={`из ${formatBytes(stats.memoryTotalBytes)}`}
                icon="💾"
                progress={memoryUsedPercent}
                dataTestId="stat-memory-working"
              />
              <StatCard
                title="GC Heap"
                value={formatBytes(stats.memoryGcHeapBytes)}
                subtitle={`${gcUsedPercent}% от total`}
                icon="🗑️"
                progress={gcUsedPercent}
                dataTestId="stat-gc-heap"
              />
              <StatCard
                title="Аптайм"
                value={formatUptime(stats.uptimeSeconds)}
                subtitle="время работы"
                icon="⏱️"
                dataTestId="stat-uptime"
              />
            </section>

            <section
              aria-label="Ресурсы и быстрые ссылки"
              className="flex flex-wrap gap-3"
            >
              <StatCard
                title="Потоки"
                value={String(stats.threadCount ?? 0)}
                subtitle="активных потоков"
                icon="🧵"
                dataTestId="stat-threads"
              />
              <StatCard
                title="Сервисы"
                value={`${stats.activeServicesCount ?? 0}/${stats.totalServicesCount ?? 0}`}
                subtitle="активных"
                icon="⚙️"
                dataTestId="stat-services"
              />
              <QuickLinksCard />
            </section>

            <section
              aria-label="Состояние подключений"
              className="mt-3 flex flex-wrap gap-3"
            >
              <ConnectionCard
                title="Twitch EventSub"
                connected={stats.isEventSubConnected}
                icon="🔌"
                dataTestId="stat-eventsub"
              />
              <ConnectionCard
                title="Twitch Chat"
                connected={stats.isTwitchChatConnected}
                icon="💬"
                dataTestId="stat-twitch-chat"
              />
              <ConnectionCard
                title="AudioController (SoundBar)"
                connected={stats.isAudioControllerConnected}
                icon="🔊"
                dataTestId="stat-audio-soundbar"
              />
              <ConnectionCard
                title="AudioController (TTS)"
                connected={stats.isTtsConnected}
                icon="🗣️"
                dataTestId="stat-audio-tts"
              />
              <ConnectionCard
                title="PuntoSwitcher"
                connected={stats.isPuntoSwitcherEnabled}
                icon="⌨️"
                dataTestId="stat-punto-switcher"
                connectedText="Включено"
                disconnectedText="Выключено"
              />
              <ConnectionCard
                title="TTS Filter"
                connected={stats.isTtsFilterEnabled}
                icon="🔇"
                dataTestId="stat-tts-filter"
                connectedText="Включено"
                disconnectedText="Выключено"
              />
              <ConnectionCard
                title="Discord TTS Relay"
                connected={stats.isDiscordTtsRelayEnabled ?? false}
                icon="🤖"
                dataTestId="stat-discord-tts-relay"
                connectedText="Активно"
                disconnectedText="Неактивно"
              />
            </section>

            <section
              aria-label="Активность автоматизаций"
              className="mt-3 flex flex-wrap gap-3"
            >
              <StatCard
                title="Danbooru AutoPost"
                value={String(stats.danbooruAutoPostTotalPosts ?? 0)}
                subtitle={`постов | ${formatRelativeTime(stats.danbooruAutoPostLastPostedAtUtc)}`}
                icon="🎨"
                dataTestId="stat-danbooru-autopost"
              />
              <StatCard
                title="NSFWBooru AutoPost"
                value={String(stats.nsfwBooruAutoPostTotalPosts ?? 0)}
                subtitle={`постов | ${formatRelativeTime(stats.nsfwBooruAutoPostLastPostedAtUtc)}`}
                icon="🔒"
                dataTestId="stat-nsfwbooru-autopost"
              />
              <StatCard
                title="Telegram-Discord Bridge"
                value={String(stats.telegramDiscordBridgeTotalBindings ?? 0)}
                subtitle={`связей | ${formatRelativeTime(stats.telegramDiscordBridgeLastProcessedAtUtc)}`}
                icon="🌉"
                dataTestId="stat-telegram-discord-bridge"
              />
            </section>

            {(stats.nearestWeddingAnniversaryName ||
              stats.nearestWeddingAnniversaryUser ||
              stats.nearestWeddingAnniversaryDate) && (
              <WeddingAnniversaryCard
                user={stats.nearestWeddingAnniversaryUser}
                name={stats.nearestWeddingAnniversaryName}
                date={stats.nearestWeddingAnniversaryDate}
              />
            )}
          </>
        )}
      </div>
    </div>
  );
};

export default WelcomePage;
