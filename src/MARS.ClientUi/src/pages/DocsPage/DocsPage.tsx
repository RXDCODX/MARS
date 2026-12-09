import { memo, useCallback, useRef, useState } from "react";
import { Link } from "react-router-dom";

interface DocumentTab {
  id: string;
  label: string;
}

interface ObsComponentDocument {
  name: string;
  path: string;
  description: string;
  features: string[];
}

interface AdminFeatureDocument {
  icon: string;
  title: string;
  description: string;
  path: string;
  action: string;
}

const TABS: DocumentTab[] = [
  { id: "getting-started", label: "Начало работы" },
  { id: "obs-components", label: "OBS Компоненты" },
  { id: "admin-panel", label: "Панель управления" },
  { id: "api", label: "API Документация" },
];

const OBS_COMPONENTS: ObsComponentDocument[] = [
  {
    name: "Pyro Alerts",
    path: "/pyroalerts",
    description: "Красивые алерты для донатов и подписок",
    features: [
      "Настраиваемые анимации",
      "Поддержка различных платформ",
      "Кастомные звуки",
    ],
  },
  {
    name: "Waifu Alerts",
    path: "/waifu",
    description: "Алерты с аниме персонажами",
    features: [
      "Аниме персонажи",
      "Интерактивные элементы",
      "Настраиваемые реакции",
    ],
  },
  {
    name: "Chat Horizontal",
    path: "/chath",
    description: "Горизонтальный чат для стримов",
    features: [
      "Горизонтальное отображение",
      "Фильтрация сообщений",
      "Настройка стилей",
    ],
  },
  {
    name: "Chat Vertical",
    path: "/chatv",
    description: "Вертикальный чат с анимациями",
    features: [
      "Вертикальное отображение",
      "Плавные анимации",
      "Кастомные эффекты",
    ],
  },
  {
    name: "Fumo Friday",
    path: "/fumofriday",
    description: "Пятничные фумо анимации",
    features: ["Фумо персонажи", "Пятничные эффекты", "Интерактивность"],
  },
  {
    name: "Screen Particles",
    path: "/confetti",
    description: "Экранные эффекты и частицы",
    features: ["Конфетти эффекты", "Настраиваемые частицы", "Триггеры событий"],
  },
  {
    name: "AFK Screen",
    path: "/afkscreen",
    description:
      "Автоматическое воспроизведение случайных видео из YouTube плейлиста",
    features: [
      "Автоматическое переключение видео",
      "Случайный выбор из плейлиста",
      "Интеграция с YouTube",
      "Элементы управления воспроизведением",
    ],
  },
];

const ADMIN_FEATURES: AdminFeatureDocument[] = [
  {
    icon: "📊",
    title: "Бизнес-активности",
    description:
      "Единый журнал действий сервисов с фильтрами и ссылкой в Grafana.",
    path: "/activity",
    action: "Открыть журнал",
  },
  {
    icon: "⚙️",
    title: "Настройки",
    description: "Конфигурация всех компонентов и интеграций.",
    path: "/admin",
    action: "Открыть настройки",
  },
  {
    icon: "🔧",
    title: "Сервисы",
    description: "Управление подключенными сервисами и API.",
    path: "/services",
    action: "Управление сервисами",
  },
];

const linkButtonClassName =
  "inline-block rounded-full bg-[image:var(--primary-gradient)] px-6 py-3 text-sm font-semibold text-[color:var(--site-text-light)] transition hover:-translate-y-0.5 hover:shadow-[var(--site-shadow-heavy)]";

const cardClassName =
  "rounded-xl border-l-4 border-[color:var(--site-text-accent)] bg-[color:var(--site-bg-tertiary)] p-6 text-[color:var(--site-text-primary)]";

const codeBlockClassName =
  "mt-3 block rounded-lg bg-[color:var(--site-bg-primary)] px-4 py-3 font-mono text-sm text-[color:var(--site-text-primary)]";

const paragraphClassName =
  "mb-6 text-lg leading-relaxed text-[color:var(--site-text-primary)]";

const ObsComponentCard = memo(({ doc }: { doc: ObsComponentDocument }) => (
  <article className="rounded-xl border-2 border-transparent bg-[color:var(--site-bg-tertiary)] p-6 text-[color:var(--site-text-primary)] transition hover:-translate-y-1 hover:border-[color:var(--site-text-accent)] hover:shadow-[var(--site-shadow-heavy)]">
    <h3 className="mb-4 text-xl font-semibold">{doc.name}</h3>
    <p className="mb-5 leading-relaxed">{doc.description}</p>
    <ul className="mb-5 list-disc space-y-2 pl-5 leading-relaxed marker:text-[color:var(--site-text-accent)]">
      {doc.features.map(feature => (
        <li key={feature}>{feature}</li>
      ))}
    </ul>
    <Link to={doc.path} className={linkButtonClassName}>
      Попробовать
    </Link>
  </article>
));
ObsComponentCard.displayName = "ObsComponentCard";

const AdminFeatureCard = memo(({ doc }: { doc: AdminFeatureDocument }) => (
  <article className="rounded-xl bg-[color:var(--site-bg-tertiary)] p-6 text-center text-[color:var(--site-text-primary)]">
    <h3 className="mb-4 text-xl font-semibold">
      <span aria-hidden="true" className="mr-2">
        {doc.icon}
      </span>
      {doc.title}
    </h3>
    <p className="mb-5 leading-relaxed">{doc.description}</p>
    <Link to={doc.path} className={linkButtonClassName}>
      {doc.action}
    </Link>
  </article>
));
AdminFeatureCard.displayName = "AdminFeatureCard";

const GettingStartedPanel = memo(() => (
  <>
    <h2 className="mb-5 text-2xl font-bold text-[color:var(--site-text-primary)] sm:text-3xl">
      Быстрый старт
    </h2>
    <p className={paragraphClassName}>
      Добро пожаловать в документацию MARS Client! Этот раздел поможет вам
      быстро начать работу с платформой.
    </p>

    <div className={`${cardClassName} mb-5`}>
      <h3 className="mb-3 text-xl font-semibold">Шаг 1: Установка</h3>
      <p className="mb-3 leading-relaxed">
        Скачайте и установите MARS Client на ваш компьютер.
      </p>
      <code className={codeBlockClassName}>npm install mars-client</code>
    </div>

    <div className={`${cardClassName} mb-5`}>
      <h3 className="mb-3 text-xl font-semibold">Шаг 2: Настройка OBS</h3>
      <p className="mb-3 leading-relaxed">
        Добавьте компоненты в OBS Studio как Browser Source.
      </p>
      <code className={codeBlockClassName}>
        URL: http://localhost:3000/pyroalerts
      </code>
    </div>

    <div className={cardClassName}>
      <h3 className="mb-3 text-xl font-semibold">
        Шаг 3: Настройка панели управления
      </h3>
      <p className="mb-4 leading-relaxed">
        Откройте панель управления для настройки компонентов.
      </p>
      <Link to="/admin" className={linkButtonClassName}>
        Открыть панель управления
      </Link>
    </div>
  </>
));
GettingStartedPanel.displayName = "GettingStartedPanel";

const ObsComponentsPanel = memo(() => (
  <>
    <h2 className="mb-5 text-2xl font-bold text-[color:var(--site-text-primary)] sm:text-3xl">
      OBS Компоненты
    </h2>
    <p className={paragraphClassName}>
      Все доступные компоненты для интеграции в OBS Studio.
    </p>
    <div className="grid grid-cols-1 gap-6 md:grid-cols-2 xl:grid-cols-3">
      {OBS_COMPONENTS.map(component => (
        <ObsComponentCard key={component.path} doc={component} />
      ))}
    </div>
  </>
));
ObsComponentsPanel.displayName = "ObsComponentsPanel";

const AdminPanelDocs = memo(() => (
  <>
    <h2 className="mb-5 text-2xl font-bold text-[color:var(--site-text-primary)] sm:text-3xl">
      Панель управления
    </h2>
    <p className={paragraphClassName}>
      Мощная админ-панель для управления всеми аспектами вашего стрима.
    </p>
    <div className="grid grid-cols-1 gap-6 md:grid-cols-2 xl:grid-cols-3">
      {ADMIN_FEATURES.map(feature => (
        <AdminFeatureCard key={feature.path} doc={feature} />
      ))}
    </div>
  </>
));
AdminPanelDocs.displayName = "AdminPanelDocs";

const ApiPanel = memo(() => (
  <>
    <h2 className="mb-5 text-2xl font-bold text-[color:var(--site-text-primary)] sm:text-3xl">
      API Документация
    </h2>
    <p className={paragraphClassName}>
      Полная документация по API для разработчиков.
    </p>

    <h3 className="mb-3 mt-6 text-xl font-semibold text-[color:var(--site-text-primary)]">
      Базовый URL
    </h3>
    <code className={codeBlockClassName}>https://api.marsclient.com/v1</code>

    <h3 className="mb-3 mt-6 text-xl font-semibold text-[color:var(--site-text-primary)]">
      Аутентификация
    </h3>
    <p className="mb-3 leading-relaxed text-[color:var(--site-text-primary)]">
      Все API запросы требуют API ключ в заголовке:
    </p>
    <code className={codeBlockClassName}>
      Authorization: Bearer YOUR_API_KEY
    </code>

    <h3 className="mb-3 mt-6 text-xl font-semibold text-[color:var(--site-text-primary)]">
      Примеры запросов
    </h3>
    <div className={`${cardClassName} mt-5`}>
      <h4 className="mb-3 text-lg font-semibold">Получение алертов</h4>
      <pre className={`${codeBlockClassName} whitespace-pre-wrap`}>
        {`GET /alerts
Response: {
  "alerts": [...]
}`}
      </pre>
    </div>

    <div className={`${cardClassName} mt-5`}>
      <h4 className="mb-3 text-lg font-semibold">Создание алерта</h4>
      <pre className={`${codeBlockClassName} whitespace-pre-wrap`}>
        {`POST /alerts
Body: {
  "type": "donation",
  "message": "Спасибо за донат!"
}`}
      </pre>
    </div>
  </>
));
ApiPanel.displayName = "ApiPanel";

const PANELS: Record<string, React.ComponentType> = {
  "getting-started": GettingStartedPanel,
  "obs-components": ObsComponentsPanel,
  "admin-panel": AdminPanelDocs,
  api: ApiPanel,
};

const DocsPage: React.FC = () => {
  const [activeTab, setActiveTab] = useState(TABS[0].id);
  const tabReferences = useRef<(HTMLButtonElement | null)[]>([]);

  const handleTabKeyDown = useCallback(
    (event: React.KeyboardEvent<HTMLButtonElement>, index: number) => {
      const lastIndex = TABS.length - 1;
      let nextIndex: number | undefined;

      switch (event.key) {
        case "ArrowDown":
        case "ArrowRight": {
          nextIndex = index === lastIndex ? 0 : index + 1;

          break;
        }
        case "ArrowUp":
        case "ArrowLeft": {
          nextIndex = index === 0 ? lastIndex : index - 1;

          break;
        }
        case "Home": {
          nextIndex = 0;

          break;
        }
        case "End": {
          nextIndex = lastIndex;

          break;
        }
        // No default
      }

      if (nextIndex === undefined) return;

      event.preventDefault();
      setActiveTab(TABS[nextIndex].id);
      tabReferences.current[nextIndex]?.focus();
    },
    []
  );

  const ActivePanel = PANELS[activeTab] ?? GettingStartedPanel;

  return (
    <div className="min-h-screen bg-[color:var(--site-bg-primary)] py-6 sm:py-10">
      <div className="mx-auto grid max-w-[1200px] grid-cols-1 gap-5 px-5 md:grid-cols-[300px_1fr] md:gap-10">
        <aside className="order-2 h-fit rounded-[15px] bg-[color:var(--site-bg-card)] p-6 shadow-[var(--site-shadow-light)] md:order-none md:sticky md:top-[100px] md:p-8">
          <h2 className="mb-6 text-2xl font-bold text-[color:var(--site-text-primary)]">
            Документация
          </h2>
          <nav aria-label="Разделы документации">
            <div
              role="tablist"
              aria-orientation="vertical"
              className="flex flex-col gap-2.5"
            >
              {TABS.map((tab, index) => {
                const isActive = activeTab === tab.id;
                return (
                  <button
                    key={tab.id}
                    ref={element => {
                      tabReferences.current[index] = element;
                    }}
                    type="button"
                    role="tab"
                    id={`docs-tab-${tab.id}`}
                    aria-selected={isActive}
                    aria-controls={`docs-panel-${tab.id}`}
                    tabIndex={isActive ? 0 : -1}
                    onClick={() => setActiveTab(tab.id)}
                    onKeyDown={event => handleTabKeyDown(event, index)}
                    className={`rounded-[10px] px-5 py-3 text-left text-base font-medium transition focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[color:var(--site-text-accent)] ${
                      isActive
                        ? "bg-[image:var(--primary-gradient)] text-[color:var(--site-text-light)]"
                        : "text-[color:var(--site-text-primary)] hover:bg-[color:var(--site-bg-tertiary)] hover:text-[color:var(--site-text-accent)]"
                    }`}
                  >
                    {tab.label}
                  </button>
                );
              })}
            </div>
          </nav>
        </aside>

        <div
          role="tabpanel"
          id={`docs-panel-${activeTab}`}
          aria-labelledby={`docs-tab-${activeTab}`}
          tabIndex={0}
          className="order-1 rounded-[15px] bg-[color:var(--site-bg-card)] p-6 shadow-[var(--site-shadow-light)] focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[color:var(--site-text-accent)] sm:p-10 md:order-none"
        >
          <ActivePanel />
        </div>
      </div>
    </div>
  );
};

export default DocsPage;
