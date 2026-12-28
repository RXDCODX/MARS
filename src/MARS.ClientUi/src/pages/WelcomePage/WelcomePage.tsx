import { ReloadOutlined } from "@ant-design/icons";
import { Button, Card, Skeleton, Typography } from "antd";
import { useMemo, useState } from "react";

import { StateBlock } from "@/components/ui";
import { activityApi } from "@/shared/api/activity";
import { dashboardApi } from "@/shared/api/dashboard";
import { homeCardsApi } from "@/shared/api/homeCards";
import { useCachedResource } from "@/shared/hooks";

import ActivityPreviewCard from "./components/ActivityPreviewCard";
import DashboardHeader from "./components/DashboardHeader";
import MetricModal from "./components/MetricModal";
import RandomMemCard from "./components/RandomMemCard";
import ServiceTiles from "./components/ServiceTiles";
import SoundRequestCard from "./components/SoundRequestCard";
import StatCard from "./components/StatCard";
import StatusCard, { type StatusTone } from "./components/StatusCard";
import WaifuCountCard from "./components/WaifuCountCard";
import WeddingAnniversaryCard from "./components/WeddingAnniversaryCard";
import { loadServerStats } from "./welcomeApi";
import {
  formatBytes,
  formatRelativeTime,
  formatUptime,
} from "./welcomeFormatters";
import type { ServerStats } from "./WelcomePage.types";

type MetricKey = "cpu" | "memory" | "gc" | "uptime" | "threads";

const METRIC_TITLES: Record<MetricKey, string> = {
  cpu: "CPU",
  memory: "Память (Working Set)",
  gc: "GC Heap",
  uptime: "Аптайм",
  threads: "Потоки",
};

const RELAY_DESCRIPTIONS: Record<string, string> = {
  "routing-active": "маршрутизирует в голосовой канал",
  "target-not-in-channel": "цель не в голосовом канале",
  "bot-not-in-channel": "бот не в голосовом канале",
  idle: "ожидает цель",
  "discord-gateway-down": "Discord gateway недоступен",
  "lavalink-down": "Lavalink недоступен",
  "tts-hub-down": "TTS hub недоступен",
  unknown: "нет данных от Discord",
};

const relayTone = (state?: string | null): "ok" | "error" | "neutral" => {
  switch (state) {
    case "routing-active": {
      return "ok";
    }
    case "discord-gateway-down":
    case "lavalink-down":
    case "tts-hub-down": {
      return "error";
    }
    default: {
      return "neutral";
    }
  }
};

const booleanTone = (value: boolean): "ok" | "error" =>
  value ? "ok" : "error";

const toggleTone = (value: boolean): "ok" | "neutral" =>
  value ? "ok" : "neutral";

const ttsTone = (stats: ServerStats): "ok" | "warning" | "error" => {
  if (stats.isTtsConnected) return "ok";
  return stats.isTtsServiceAvailable ? "warning" : "error";
};

const ttsState = (stats: ServerStats): string => {
  if (stats.isTtsConnected) return "Подключено";
  return stats.isTtsServiceAvailable ? "Плеер не подключён" : "Недоступно";
};

const DISCORD_GATEWAY_STATES: Record<
  string,
  { state: string; tone: StatusTone }
> = {
  Connected: { state: "Подключено", tone: "ok" },
  Connecting: { state: "Подключение…", tone: "warning" },
  Reconnecting: { state: "Переподключение", tone: "warning" },
  Faulted: { state: "Ошибка", tone: "error" },
  Disconnected: { state: "Отключено", tone: "error" },
};

const DISCORD_DISCONNECT_REASONS: Record<string, string> = {
  "heartbeat-timeout": "heartbeat не приходил",
  "session-not-connected": "сессия gateway не активна",
  "token-unauthorized": "токен Discord отклонён",
  "token-missing": "токен Discord не задан",
};

const MAX_PROBE_ERROR_LENGTH = 80;

const compactProbeError = (error?: string | null): string => {
  const trimmed = error?.trim();
  if (!trimmed) return "неизвестная ошибка";
  return trimmed.length > MAX_PROBE_ERROR_LENGTH
    ? `${trimmed.slice(0, MAX_PROBE_ERROR_LENGTH - 1)}…`
    : trimmed;
};

const describeDiscordHealthProbe = (stats: ServerStats): string => {
  const isConfigured = stats.discordHealthCheckConfigured === true;
  const state = stats.discordHealthCheckState;

  if (!isConfigured && (!state || state === "Disabled")) {
    return "Проба: не настроена";
  }

  switch (state) {
    case "Succeeded": {
      const latency = stats.discordHealthCheckLastLatencyMs;
      return `Проба: OK${
        typeof latency === "number" ? ` · RTT ${latency} мс` : ""
      }`;
    }
    case "Failed":
    case "ConfigError": {
      const error = stats.discordHealthCheckLastError?.trim();
      return `Проба: ошибка${error ? `: ${compactProbeError(error)}` : ""}`;
    }
    case "Checking": {
      return "Проба: проверка идёт";
    }
    case "Idle": {
      return "Проба: ожидает подключения";
    }
    case "Disabled": {
      return "Проба: выключена";
    }
    default: {
      return isConfigured ? "Проба: нет данных" : "Проба: не настроена";
    }
  }
};

interface DiscordGatewayView {
  state: string;
  tone: StatusTone;
  description: string;
}

const describeDiscordGateway = (stats: ServerStats): DiscordGatewayView => {
  const knownState = stats.discordGatewayState
    ? DISCORD_GATEWAY_STATES[stats.discordGatewayState]
    : undefined;
  const state =
    knownState ??
    (stats.discordGatewayConnected
      ? { state: "Подключено", tone: "ok" as const }
      : { state: "Отключено", tone: "error" as const });

  const parts: string[] = [];
  const heartbeatAt = stats.discordGatewayLastHeartbeatAtUtc;
  if (heartbeatAt) {
    const latency = stats.discordGatewayLastHeartbeatLatencyMs;
    parts.push(
      `Heartbeat: ${formatRelativeTime(heartbeatAt)}${
        typeof latency === "number" ? `, ${latency} мс` : ""
      }`
    );
  } else if (state.state === "Подключено") {
    parts.push("Heartbeat: нет данных");
  }

  if (stats.discordGatewayDisconnectReason) {
    parts.push(
      `Причина: ${
        DISCORD_DISCONNECT_REASONS[stats.discordGatewayDisconnectReason] ??
        stats.discordGatewayDisconnectReason
      }`
    );
  }

  if (stats.discordGatewayLastError) {
    parts.push(`Ошибка: ${stats.discordGatewayLastError}`);
  }

  const attempts = stats.discordGatewayReconnectAttempts ?? 0;
  if (attempts > 0) {
    parts.push(`Попыток переподключения: ${attempts}`);
  }

  if (parts.length === 0) {
    parts.push(
      stats.discordGatewayConnected
        ? "Нет данных о heartbeat"
        : "Нет соединения с Discord"
    );
  }

  parts.push(describeDiscordHealthProbe(stats));

  return {
    state: state.state,
    tone: state.tone,
    description: parts.join(" · "),
  };
};

const describeTwitchChatProbe = (stats: ServerStats): string => {
  if (stats.isChatFallback) {
    return "Зонд: не выполняется (fallback владельца)";
  }

  const at = stats.twitchChatLastProbeAtUtc
    ? formatRelativeTime(stats.twitchChatLastProbeAtUtc)
    : "нет данных";

  if (stats.twitchChatLastProbeSucceeded === true) {
    const latency = stats.twitchChatLastProbeLatencyMs;
    return `Зонд: ${at} · OK${
      typeof latency === "number" ? ` · ${latency} мс` : ""
    }`;
  }

  if (stats.twitchChatLastProbeSucceeded === false) {
    return `Зонд: ${at} · Ошибка: ${compactProbeError(
      stats.twitchChatLastProbeError
    )}`;
  }

  return "Зонд: —";
};

const describeTwitchChat = (stats: ServerStats): string =>
  [
    stats.isBotTokenValid
      ? "Токен бота действителен"
      : "Токен бота недействителен",
    `Активный аккаунт: ${stats.activeChatAccount ?? "—"}`,
    ...(stats.isChatFallback
      ? [
          "Бот не авторизован или токен недействителен — чат работает под владельцем",
        ]
      : []),
    describeTwitchChatProbe(stats),
    `PING: ${
      stats.twitchChatLastPingAtUtc
        ? formatRelativeTime(stats.twitchChatLastPingAtUtc)
        : "—"
    }`,
  ].join(" · ");

const WelcomePage: React.FC = () => {
  const [metric, setMetric] = useState<MetricKey | null>(null);

  const serverStats = useCachedResource<ServerStats>(
    "server-stats",
    signal => loadServerStats(signal),
    { pollMs: 5000 }
  );

  const overview = useCachedResource(
    "dashboard-overview",
    signal => dashboardApi.overview(signal),
    { pollMs: 15_000 }
  );

  const activity = useCachedResource(
    "activity-preview",
    signal => activityApi.preview(signal),
    { pollMs: 30_000 }
  );

  const waifu = useCachedResource(
    "waifu-count",
    signal => homeCardsApi.waifuCount(signal),
    { pollMs: 30_000 }
  );

  const soundRequest = useCachedResource(
    "sound-request",
    signal => homeCardsApi.soundRequest(signal),
    { pollMs: 30_000 }
  );

  const randomMem = useCachedResource(
    "random-mem",
    async signal => {
      const [total, types] = await Promise.all([
        homeCardsApi.randomMemCount(signal),
        homeCardsApi.randomMemTypes(signal),
      ]);
      return { total, types };
    },
    { pollMs: 30_000 }
  );

  const stats = serverStats.data;
  const gateway = stats ? describeDiscordGateway(stats) : null;
  const services = overview.data?.services ?? [];

  const aggregate = useMemo(() => {
    const sum = (pick: (service: (typeof services)[number]) => number | null | undefined) =>
      services.reduce((total, service) => total + (pick(service) ?? 0), 0);

    const uptime = services.reduce(
      (max, service) => Math.max(max, service.uptimeSeconds ?? 0),
      0
    );

    return {
      cpu: services.length > 0 ? sum(service => service.cpuPercent) : null,
      memory: services.length > 0 ? sum(service => service.memoryBytes) : null,
      gc: services.length > 0 ? sum(service => service.gcHeapBytes) : null,
      threads: services.length > 0 ? sum(service => service.threadsCount) : null,
      uptime: services.length > 0 ? uptime : null,
      online: services.filter(
        service => service.status.toLowerCase() === "running"
      ).length,
      total: services.length,
    };
  }, [services]);

  const statsLoading = serverStats.loading && !stats;
  const statsError = serverStats.error?.message;

  return (
    <div className="relative min-h-screen" data-testid="page-welcome">
      <div className="mx-auto max-w-[1200px] px-5 py-8">
        <DashboardHeader stats={stats} offline={Boolean(statsError)} />

        {statsLoading && (
          <Card className="mb-6">
            <Skeleton active paragraph={{ rows: 2 }} />
          </Card>
        )}

        {statsError && !stats && (
          <StateBlock.Error
            title="Не удалось загрузить статистику"
            subTitle={statsError}
            extra={
              <Button icon={<ReloadOutlined />} onClick={serverStats.refresh}>
                Повторить
              </Button>
            }
          />
        )}

        {stats && gateway && (
          <>
            <section
              aria-label="Основные метрики"
              className="mb-6 flex flex-wrap gap-4"
            >
              <StatCard
                title="CPU"
                value={
                  aggregate.cpu == null ? "—" : `${aggregate.cpu.toFixed(1)}%`
                }
                subtitle={`${aggregate.total} сервисов`}
                icon="⚡"
                dataTestId="stat-cpu"
                onClick={() => setMetric("cpu")}
              />
              <StatCard
                title="Память (Working Set)"
                value={
                  aggregate.memory == null
                    ? "—"
                    : formatBytes(aggregate.memory)
                }
                subtitle="суммарно по сервисам"
                icon="💾"
                dataTestId="stat-memory-working"
                onClick={() => setMetric("memory")}
              />
              <StatCard
                title="GC Heap"
                value={
                  aggregate.gc == null ? "—" : formatBytes(aggregate.gc)
                }
                subtitle="суммарно по сервисам"
                icon="🗑️"
                dataTestId="stat-gc-heap"
                onClick={() => setMetric("gc")}
              />
              <StatCard
                title="Аптайм"
                value={formatUptime(aggregate.uptime)}
                subtitle="самый старый процесс"
                icon="⏱️"
                dataTestId="stat-uptime"
                onClick={() => setMetric("uptime")}
              />
              <StatCard
                title="Потоки"
                value={
                  aggregate.threads == null
                    ? "—"
                    : String(aggregate.threads)
                }
                subtitle="суммарно по процессам"
                icon="🧵"
                dataTestId="stat-threads"
                onClick={() => setMetric("threads")}
              />
              <StatCard
                title="Сервисы"
                value={`${aggregate.online}/${aggregate.total}`}
                subtitle="запущено"
                icon="⚙️"
                dataTestId="stat-services"
              />
            </section>

            <section
              aria-label="Состояние подключений"
              className="mb-6 flex flex-wrap gap-4"
            >
              <StatusCard
                title="Twitch EventSub"
                state={stats.isEventSubConnected ? "Подключено" : "Отключено"}
                description={
                  stats.isOwnerTokenValid
                    ? "Токен владельца действителен"
                    : "Токен владельца недействителен"
                }
                icon="🔌"
                tone={booleanTone(stats.isEventSubConnected)}
                dataTestId="stat-eventsub"
              />
              <StatusCard
                title="Twitch Chat"
                state={stats.isTwitchChatConnected ? "Подключено" : "Отключено"}
                description={describeTwitchChat(stats)}
                icon="💬"
                tone={booleanTone(stats.isTwitchChatConnected)}
                dataTestId="stat-twitch-chat"
              />
              <StatusCard
                title="AudioController (SoundBar)"
                state={
                  stats.isAudioControllerConnected ? "Подключено" : "Отключено"
                }
                icon="🔊"
                tone={booleanTone(stats.isAudioControllerConnected)}
                dataTestId="stat-audio-soundbar"
              />
              <StatusCard
                title="AudioController (TTS)"
                state={ttsState(stats)}
                icon="🗣️"
                tone={ttsTone(stats)}
                dataTestId="stat-audio-tts"
              />
              <StatusCard
                title="PuntoSwitcher"
                state={stats.isPuntoSwitcherEnabled ? "Включено" : "Выключено"}
                icon="⌨️"
                tone={toggleTone(stats.isPuntoSwitcherEnabled)}
                dataTestId="stat-punto-switcher"
              />
              <StatusCard
                title="TTS Filter"
                state={stats.isTtsFilterEnabled ? "Включено" : "Выключено"}
                icon="🔇"
                tone={toggleTone(stats.isTtsFilterEnabled)}
                dataTestId="stat-tts-filter"
              />
              <StatusCard
                title="Discord Gateway"
                state={gateway.state}
                description={gateway.description}
                icon="🛰️"
                tone={gateway.tone}
                dataTestId="stat-discord-gateway"
                to="/discord"
              />
              <StatusCard
                title="Discord TTS Relay"
                state={stats.isDiscordTtsRelayEnabled ? "Активно" : "Неактивно"}
                description={
                  RELAY_DESCRIPTIONS[stats.discordRelayState ?? "unknown"] ??
                  RELAY_DESCRIPTIONS.unknown
                }
                icon="🤖"
                tone={relayTone(stats.discordRelayState)}
                dataTestId="stat-discord-tts-relay"
              />
            </section>
          </>
        )}

        <Card
          title="Сервисы"
          size="small"
          className="mb-6"
          data-testid="card-services"
          extra={
            overview.error ? (
              <Typography.Text type="danger" className="text-xs">
                {overview.error.message}
              </Typography.Text>
            ) : null
          }
        >
          {overview.loading && !overview.data ? (
            <Skeleton active paragraph={{ rows: 3 }} />
          ) : services.length === 0 ? (
            <StateBlock.Empty description="Нет данных о сервисах" />
          ) : (
            <ServiceTiles
              services={services}
              activeAlerts={overview.data?.activeAlerts}
              infrastructure={overview.data?.infrastructure}
            />
          )}
        </Card>

        <section
          aria-label="Сводка"
          className="mt-6 mb-6 flex flex-wrap items-start gap-4"
        >
          <WaifuCountCard
            count={waifu.data ?? 0}
            loading={waifu.loading}
            error={waifu.error?.message}
          />
          <ActivityPreviewCard
            items={activity.data ?? []}
            loading={activity.loading}
            error={activity.error?.message}
            stale={activity.stale}
          />
          <SoundRequestCard
            queueCount={soundRequest.data?.queueCount ?? 0}
            currentTrack={soundRequest.data?.currentTrack}
            loading={soundRequest.loading}
            error={soundRequest.error?.message}
          />
          <RandomMemCard
            total={randomMem.data?.total ?? 0}
            types={randomMem.data?.types ?? []}
            loading={randomMem.loading}
            error={randomMem.error?.message}
          />
        </section>

        {stats &&
          (stats.nearestWeddingAnniversaryName ||
            stats.nearestWeddingAnniversaryUser ||
            stats.nearestWeddingAnniversaryDate) && (
            <WeddingAnniversaryCard
              user={stats.nearestWeddingAnniversaryUser}
              name={stats.nearestWeddingAnniversaryName}
              date={stats.nearestWeddingAnniversaryDate}
            />
          )}

        <MetricModal
          open={metric !== null}
          title={metric ? METRIC_TITLES[metric] : ""}
          services={services}
          generatedAtUtc={overview.data?.generatedAtUtc}
          onClose={() => setMetric(null)}
        />
      </div>
    </div>
  );
};

export default WelcomePage;
