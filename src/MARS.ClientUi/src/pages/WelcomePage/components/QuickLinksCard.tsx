import { Card } from "antd";
import { memo } from "react";
import { Link } from "react-router-dom";

const QUICK_LINKS = [
  {
    to: "/admin",
    icon: "🔧",
    label: "Панель управления",
    testId: "link-панель-управления",
  },
  { to: "/services", icon: "🔌", label: "Сервисы", testId: "link-сервисы" },
  { to: "/routes", icon: "🗺️", label: "Маршруты", testId: "link-маршруты" },
] as const;

/** Быстрые переходы в основные разделы панели управления. */
const QuickLinksCard = memo(() => (
  <Card
    data-testid="card-quick-links"
    className="min-w-[300px] flex-1 basis-[300px]"
  >
    <h3 className="m-0 mb-3 text-xs font-medium tracking-[0.08em] text-[var(--site-text-secondary)] uppercase">
      Быстрые ссылки
    </h3>
    <div className="flex flex-wrap gap-2">
      {QUICK_LINKS.map(link => (
        <Link
          key={link.to}
          to={link.to}
          data-testid={link.testId}
          className="inline-flex items-center gap-1.5 rounded-lg border border-[var(--site-border-primary)] bg-[var(--site-bg-tertiary)] px-3 py-1.5 text-sm font-medium text-[var(--site-text-primary)] no-underline transition-colors hover:bg-[var(--site-hover-bg)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none"
        >
          <span aria-hidden="true">{link.icon}</span>
          {link.label}
        </Link>
      ))}
    </div>
  </Card>
));
QuickLinksCard.displayName = "QuickLinksCard";

export default QuickLinksCard;
