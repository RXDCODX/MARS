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
    <Card data-testid="card-wedding-anniversary" className="mt-6">
      <h3 className="m-0 mb-2 text-[12px] font-medium text-[var(--site-text-secondary)]">
        Ближайшая годовщина свадьбы
      </h3>
      <p className="m-0 text-[14px]">
        <strong>@{user ?? "—"}</strong>
        <span> — </span>
        <span>{name ?? "—"}</span>
        <span className="ml-2 text-[12px] text-[var(--site-text-secondary)]">
          {formatAnniversaryDate(date)}
        </span>
      </p>
    </Card>
  )
);
WeddingAnniversaryCard.displayName = "WeddingAnniversaryCard";

export default WeddingAnniversaryCard;
