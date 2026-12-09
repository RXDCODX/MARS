import { useMemo } from "react";
import { Link } from "react-router-dom";

import styles from "./Footer.module.scss";
import type { FooterLink } from "./footerNavigation";
import { FOOTER_LINK_SECTIONS } from "./footerNavigation";

/**
 * Плоский список ссылок подвала без групп и дублей. Секции навигации остаются
 * источником данных, но визуально подвал — одна спокойная строка.
 */
const FOOTER_LINKS: readonly FooterLink[] = (() => {
  const seen = new Set<string>();
  const links: FooterLink[] = [];

  const allLinks = FOOTER_LINK_SECTIONS.flatMap(section => section.links);

  for (const link of allLinks) {
    if (seen.has(link.to)) {
      continue;
    }

    seen.add(link.to);
    links.push(link);
  }

  return links;
})();

/**
 * Подвал сайта: одна hairline-строка с брендом, основными ссылками и правовой
 * подписью. Семантика `footer` даёт ориентир `contentinfo`.
 */
const Footer: React.FC = () => {
  const currentYear = useMemo(() => new Date().getFullYear(), []);

  return (
    <footer
      className={`${styles.footer} mt-auto border-t border-[var(--site-border-primary)] bg-[var(--site-bg-primary)] text-[var(--site-text-primary)]`}
      data-testid="footer"
    >
      <div className="mx-auto flex max-w-[1200px] flex-col gap-4 px-5 py-6 sm:flex-row sm:items-center sm:justify-between">
        <Link
          to="/"
          className="rounded text-[14px] font-semibold tracking-tight text-[var(--site-text-primary)] no-underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))]"
        >
          MARS
        </Link>

        <nav
          aria-label="Навигация в подвале"
          className="flex flex-wrap items-center gap-x-4 gap-y-2"
        >
          {FOOTER_LINKS.map(link => (
            <Link
              key={link.to}
              to={link.to}
              className="rounded text-[13px] text-[var(--site-text-secondary)] no-underline transition-colors hover:text-[var(--site-text-primary)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none"
            >
              {link.label}
            </Link>
          ))}
        </nav>

        <p className="m-0 text-[12px] text-[var(--site-text-muted)]">
          &copy; {currentYear} MARS Client
        </p>
      </div>
    </footer>
  );
};

export default Footer;
