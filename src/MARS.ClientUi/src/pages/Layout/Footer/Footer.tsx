import { useMemo } from "react";

import styles from "./Footer.module.scss";
import FooterLinkSection from "./FooterLinkSection";
import { FOOTER_LINK_SECTIONS } from "./footerNavigation";
import FooterSocialLinks from "./FooterSocialLinks";

/**
 * Подвал сайта: бренд, навигационные колонки и правовая строка.
 * Семантика `footer` даёт ориентир `contentinfo`.
 */
const Footer: React.FC = () => {
  const currentYear = useMemo(() => new Date().getFullYear(), []);

  return (
    <footer
      className={`${styles.footer} mt-auto border-t border-[var(--site-border-primary)] bg-[var(--site-bg-secondary)] text-[var(--site-text-primary)]`}
      data-testid="footer"
    >
      <div className="mx-auto max-w-[1200px] px-5 pt-10 pb-8">
        <div className="mb-10 grid gap-10 sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <h2 className="mb-3 text-xl font-bold text-[var(--site-text-primary)]">
              🚀 MARS Client
            </h2>
            <p className="max-w-[36ch] text-sm leading-relaxed text-[var(--site-text-secondary)]">
              Мощная платформа для управления стримингом и создания
              интерактивных компонентов для OBS.
            </p>
          </div>

          {FOOTER_LINK_SECTIONS.map(section => (
            <FooterLinkSection key={section.title} {...section} />
          ))}
        </div>

        <div className="flex flex-col items-center justify-between gap-5 border-t border-[var(--site-border-primary)] pt-6 text-center sm:flex-row sm:text-left">
          <p className="m-0 text-sm text-[var(--site-text-muted)]">
            &copy; {currentYear} MARS Client. Все права защищены.
          </p>
          <FooterSocialLinks />
        </div>
      </div>
    </footer>
  );
};

export default Footer;
