import { Tag } from "antd";
import { memo } from "react";

import { formatVersionTag } from "../welcomeFormatters";
import type { ServerStats } from "../WelcomePage.types";

interface DashboardHeaderProperties {
  stats?: ServerStats;
  offline: boolean;
}

const MetaValue = ({ value }: { value?: string }) => (
  <li className="text-[var(--site-text-secondary)]">{value || "—"}</li>
);

/** Заголовок дашборда, индикатор доступности и сведения о стенде. */
const DashboardHeader = memo(
  ({ stats, offline }: DashboardHeaderProperties) => {
    const versionTag = formatVersionTag(stats?.version);

    return (
      <header className="mb-8 flex flex-wrap items-center justify-between gap-4">
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="m-0 text-[28px] leading-tight font-semibold tracking-tight text-[var(--site-text-primary)]">
            MARS Server Dashboard
          </h1>
          {versionTag && (
            <Tag
              data-testid="dashboard-version-tag"
              aria-label={`Версия сборки: ${versionTag}`}
            >
              {versionTag}
            </Tag>
          )}
          <Tag
            color={offline ? "error" : "success"}
            role="status"
            aria-label={`Состояние сервера: ${offline ? "офлайн" : "онлайн"}`}
          >
            {offline ? "Офлайн" : "Онлайн"}
          </Tag>
        </div>

        {stats && (
          <ul className="m-0 flex list-none flex-wrap items-center gap-x-3 gap-y-1 p-0 text-[12px]">
            <MetaValue value={stats.machineName} />
            <li
              aria-hidden="true"
              className="text-[var(--site-text-secondary)]"
            >
              |
            </li>
            <MetaValue value={stats.osVersion} />
            <li
              aria-hidden="true"
              className="text-[var(--site-text-secondary)]"
            >
              |
            </li>
            <MetaValue value={stats.runtimeVersion} />
          </ul>
        )}
      </header>
    );
  }
);
DashboardHeader.displayName = "DashboardHeader";

export default DashboardHeader;
