import { ServiceApiKeyHost } from "@/components/ServiceApiKey";

import Footer from "./Footer/Footer";
import Header from "./Header/Header";
import styles from "./Layout.module.scss";

interface LayoutProperties {
  children: React.ReactNode;
}

/**
 * Каркас страниц сайта: объявляет ориентиры документа (banner/navigation/main/
 * contentinfo), даёт клавиатурный «skip link» к содержимому и держит футер
 * прижатым к низу коротких страниц.
 */
const Layout: React.FC<LayoutProperties> = ({ children }) => (
  <div className={`${styles.layout} site-component`} data-testid="layout">
    <a
      href="#main-content"
      className="sr-only z-[2000] focus:not-sr-only focus:fixed focus:top-4 focus:left-4 focus:rounded-lg focus:bg-[var(--site-bg-card)] focus:px-4 focus:py-2 focus:text-sm focus:font-medium focus:text-[var(--site-text-primary)] focus:shadow-lg focus:outline-2 focus:outline-offset-2 focus:outline-[var(--site-focus-ring,var(--site-border-accent))]"
    >
      Перейти к содержимому
    </a>
    <Header />
    <main id="main-content" className={styles.main} tabIndex={-1}>
      {children}
    </main>
    <Footer />
    <ServiceApiKeyHost />
  </div>
);

export default Layout;
