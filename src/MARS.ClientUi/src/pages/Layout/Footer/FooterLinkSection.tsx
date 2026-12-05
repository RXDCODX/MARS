import { memo } from "react";
import { Link } from "react-router-dom";

import type { FooterLinkSection as FooterLinkSectionModel } from "./footerNavigation";

/** Колонка футера со ссылками: навигационный ориентир с заголовком. */
const FooterLinkSection = memo(({ title, links }: FooterLinkSectionModel) => (
  <nav aria-label={title}>
    <h3 className="mb-3 text-[13px] font-semibold tracking-[0.08em] text-[var(--site-text-primary)] uppercase">
      {title}
    </h3>
    <ul className="m-0 list-none space-y-2 p-0">
      {links.map(link => (
        <li key={link.to}>
          <Link
            to={link.to}
            className="inline-block rounded text-sm text-[var(--site-text-secondary)] no-underline transition-colors hover:text-[var(--site-text-accent)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transition-none"
          >
            {link.label}
          </Link>
        </li>
      ))}
    </ul>
  </nav>
));
FooterLinkSection.displayName = "FooterLinkSection";

export default FooterLinkSection;
