import Spinner from "@/components/ui/Spinner";

/**
 * Компонент загрузки для Suspense при lazy loading OBS компонентов
 */
export const OBSLazyLoader = () => (
  <div
    style={{
      display: "flex",
      justifyContent: "center",
      alignItems: "center",
      height: "100vh",
      backgroundColor: "transparent",
    }}
  >
    <Spinner size="lg" />
  </div>
);

/**
 * Компонент загрузки для Suspense при lazy loading страниц сайта
 */
export const PageLoader = () => (
  <div
    style={{
      display: "flex",
      justifyContent: "center",
      alignItems: "center",
      minHeight: "60vh",
      color: "var(--site-text-primary)",
    }}
  >
    <Spinner size="lg" />
  </div>
);
