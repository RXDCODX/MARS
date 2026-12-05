import { Card } from "antd";
import { memo } from "react";

interface WeddingAnniversaryCardProperties {
  user?: string;
  name?: string;
  date?: string;
}

const formatAnniversaryDate = (isoDate?: string): string => {
  if (!isoDate) return "";
  return new Date(isoDate).toLocaleDateString("ru-RU", {
    day: "numeric",
    month: "long",
    year: "numeric",
  });
};

/** Ближайшая годовщина свадьбы из связанного сервиса. */
const WeddingAnniversaryCard = memo(
  ({ user, name, date }: WeddingAnniversaryCardProperties) => (
    <Card data-testid="card-wedding-anniversary" className="mt-3">
      <h3 className="m-0 mb-3 text-xs font-medium tracking-[0.08em] text-[var(--site-text-secondary)] uppercase">
        Ближайшая годовщина свадьбы 💍
      </h3>
      <p className="m-0 text-sm">
        <strong>@{user ?? "—"}</strong>
        <span> — </span>
        <span>{name ?? "—"}</span>
        <span className="ml-2 text-xs text-[var(--site-text-secondary)]">
          {formatAnniversaryDate(date)}
        </span>
      </p>
    </Card>
  )
);
WeddingAnniversaryCard.displayName = "WeddingAnniversaryCard";

export default WeddingAnniversaryCard;
