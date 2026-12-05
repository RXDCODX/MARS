import { memo } from "react";

import { FOOTER_SOCIAL_LINKS } from "./footerNavigation";

const socialLinkClassName =
  "flex h-10 w-10 items-center justify-center rounded-full border border-[var(--site-border-primary)] bg-[var(--site-bg-tertiary)] text-lg text-[var(--site-text-secondary)] no-underline transition hover:-translate-y-0.5 hover:bg-[var(--site-bg-accent)] hover:text-[var(--site-text-light)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--site-focus-ring,var(--site-border-accent))] motion-reduce:transform-none motion-reduce:transition-none";

/** Иконки соцсетей: доступное имя задаёт `aria-label`, эмодзи скрыт. */
const FooterSocialLinks = memo(() => (
  <div className="flex items-center gap-3">
    {FOOTER_SOCIAL_LINKS.map(social => (
      <a
        key={social.label}
        href={social.href}
        aria-label={social.label}
        className={socialLinkClassName}
      >
        <span aria-hidden="true">{social.icon}</span>
      </a>
    ))}
  </div>
));
FooterSocialLinks.displayName = "FooterSocialLinks";

export default FooterSocialLinks;
