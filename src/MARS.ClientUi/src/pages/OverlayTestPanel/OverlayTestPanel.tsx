import {
  Alert,
  Button,
  Card,
  Collapse,
  Input,
  Space,
  Tag,
  Typography,
} from "antd";
import { memo, useCallback, useMemo, useState } from "react";

import { obsComponentRoutes } from "@/routes/config/obsComponentRoutes";
import { defaultApiConfig } from "@/shared/api/api-config";
import { OverlayTestEvent } from "@/shared/api/http-clients/OverlayTestEvent";

import { OVERLAY_TEMPLATES, type OverlayTemplate } from "./templates";

const { Paragraph } = Typography;
const { TextArea } = Input;

interface SendState {
  status: "idle" | "sending" | "ok" | "error";
  message?: string;
}

interface OverlayCoverageEntry {
  path: string;
  name: string;
  events: string[];
}

function formatPayload(payload: unknown | null): string {
  if (payload === null) return "";
  return JSON.stringify(payload, null, 2);
}

const TemplateCard = memo(
  ({
    template,
    onSend,
  }: {
    template: OverlayTemplate;
    onSend: (event: string, payloadJson: string | null) => Promise<void>;
  }) => {
    const [initialPayload] = useState(() => template.buildPayload());
    const [payloadText, setPayloadText] = useState(() =>
      formatPayload(initialPayload)
    );
    const [state, setState] = useState<SendState>({ status: "idle" });

    const isParameterless = initialPayload === null;

    const regenerate = () => {
      setPayloadText(formatPayload(template.buildPayload()));
      setState({ status: "idle" });
    };

    const send = async () => {
      setState({ status: "sending" });
      try {
        const trimmed = payloadText.trim();
        if (trimmed) {
          JSON.parse(trimmed);
        }
        await onSend(template.event, isParameterless ? null : trimmed || null);
        setState({ status: "ok", message: "Отправлено" });
      } catch (error) {
        setState({
          status: "error",
          message: error instanceof Error ? error.message : String(error),
        });
      }
    };

    return (
      <Card
        size="small"
        className="mb-3"
        title={
          <Space wrap>
            <span>{template.title}</span>
            <Tag>{template.event}</Tag>
          </Space>
        }
        extra={
          <Space>
            {!isParameterless && (
              <Button size="small" onClick={regenerate}>
                Перегенерировать
              </Button>
            )}
            <Button
              size="small"
              type="primary"
              loading={state.status === "sending"}
              onClick={() => void send()}
              aria-label={`Отправить событие ${template.event}`}
            >
              Отправить
            </Button>
          </Space>
        }
      >
        <Paragraph type="secondary" className="mb-2!">
          {template.description}
        </Paragraph>
        <Space wrap className="mb-2">
          {template.overlayRoutes.map(route => (
            <a key={route} href={route} target="_blank" rel="noreferrer">
              <Tag>{route}</Tag>
            </a>
          ))}
        </Space>
        {!isParameterless && (
          <TextArea
            value={payloadText}
            onChange={event => {
              setPayloadText(event.target.value);
              if (state.status !== "idle") setState({ status: "idle" });
            }}
            autoSize={{ minRows: 3, maxRows: 18 }}
            className="font-mono text-xs!"
            aria-label={`JSON payload события ${template.event}`}
          />
        )}
        {state.status === "ok" && (
          <Alert
            className="mt-2"
            type="success"
            showIcon
            message={state.message}
          />
        )}
        {state.status === "error" && (
          <Alert
            className="mt-2"
            type="error"
            showIcon
            message={state.message}
          />
        )}
      </Card>
    );
  }
);
TemplateCard.displayName = "TemplateCard";

const CoverageTag = memo(({ entry }: { entry: OverlayCoverageEntry }) => (
  <Tag color={entry.events.length > 0 ? "success" : "default"}>
    {entry.path}
    {entry.events.length > 0 ? ` (${entry.events.length})` : " — без хаба"}
  </Tag>
));
CoverageTag.displayName = "CoverageTag";

export default function OverlayTestPanel() {
  const client = useMemo(() => new OverlayTestEvent(defaultApiConfig), []);
  const [globalError, setGlobalError] = useState<string | null>(null);

  const onSend = useCallback(
    async (event: string, payloadJson: string | null) => {
      setGlobalError(null);
      try {
        await client.overlayTestEventCreate({
          eventName: event,
          payloadJson: payloadJson ?? undefined,
        });
      } catch (error) {
        setGlobalError(error instanceof Error ? error.message : String(error));
        throw error;
      }
    },
    [client]
  );

  const overlayCoverage = useMemo<OverlayCoverageEntry[]>(() => {
    const eventsByRoute = new Map<string, string[]>();
    for (const template of OVERLAY_TEMPLATES) {
      for (const route of template.overlayRoutes) {
        const events = eventsByRoute.get(route) ?? [];
        events.push(template.event);
        eventsByRoute.set(route, events);
      }
    }
    return obsComponentRoutes.map(route => ({
      path: route.path,
      name: route.name ?? route.path,
      events: eventsByRoute.get(route.path) ?? [],
    }));
  }, []);

  return (
    <div className="mx-auto max-w-[1200px] p-4 sm:p-6">
      <header className="mb-6 flex flex-col gap-1">
        <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
          Пульт тестирования оверлеев
        </h1>
        <p className="m-0 text-sm text-[var(--site-text-secondary)]">
          Отправляет события через Gateway и SignalR. Откройте оверлей в другой
          вкладке и нажмите «Отправить».
        </p>
      </header>
      <Paragraph type="secondary" className="mb-4 text-sm!">
        Для звука кликните по странице оверлея (браузерный autoplay policy).
      </Paragraph>
      <Alert
        type="info"
        showIcon
        className="mb-4"
        message="Требуется OverlayDevTools:Enabled=true на MARS.Alerts (в dev включено по умолчанию)."
      />
      {globalError && (
        <Alert type="error" showIcon className="mb-4" message={globalError} />
      )}

      <Collapse
        className="mb-4"
        items={[
          {
            key: "coverage",
            label: `Покрытие оверлеев (${overlayCoverage.length} маршрутов)`,
            children: (
              <Space wrap>
                {overlayCoverage.map(entry => (
                  <CoverageTag key={entry.path} entry={entry} />
                ))}
              </Space>
            ),
          },
        ]}
      />

      {OVERLAY_TEMPLATES.map(template => (
        <TemplateCard
          key={template.event}
          template={template}
          onSend={onSend}
        />
      ))}
    </div>
  );
}
