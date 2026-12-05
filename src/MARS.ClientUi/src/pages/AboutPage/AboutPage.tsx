import { memo } from "react";
import { Link } from "react-router-dom";

interface TeamMember {
  name: string;
  role: string;
  description: string;
}

interface Milestone {
  year: string;
  title: string;
  description: string;
}

interface Stat {
  value: string;
  label: string;
}

const TEAM_MEMBERS: TeamMember[] = [
  {
    name: "Команда разработки",
    role: "Backend & Frontend",
    description: "Создание мощной архитектуры и современного интерфейса",
  },
  {
    name: "Дизайн команда",
    role: "UI/UX Design",
    description: "Создание красивых и удобных интерфейсов",
  },
  {
    name: "QA команда",
    role: "Тестирование",
    description: "Обеспечение качества и стабильности работы",
  },
];

const MILESTONES: Milestone[] = [
  {
    year: "2024",
    title: "Запуск проекта",
    description: "Начало разработки MARS Client",
  },
  {
    year: "2024",
    title: "Первая версия",
    description: "Базовые OBS компоненты и панель управления",
  },
  {
    year: "2024",
    title: "Расширение функционала",
    description: "Добавление новых компонентов и улучшение UI",
  },
];

const STATS: Stat[] = [
  { value: "100+", label: "Компонентов" },
  { value: "1000+", label: "Пользователей" },
  { value: "24/7", label: "Поддержка" },
];

const sectionTitleClassName =
  "mb-10 text-center text-2xl font-bold text-[color:var(--site-text-primary)] sm:mb-14 sm:text-3xl";

const TeamCard = memo(({ member }: { member: TeamMember }) => (
  <article className="rounded-[20px] border border-[color:var(--site-border-primary)] bg-[color:var(--site-bg-tertiary)] px-8 py-10 text-center text-[color:var(--site-text-primary)] transition hover:-translate-y-2 hover:shadow-[var(--site-shadow-heavy)]">
    <div
      aria-hidden="true"
      className="mx-auto mb-5 flex h-20 w-20 items-center justify-center rounded-full bg-[image:var(--primary-gradient)] text-3xl font-bold text-[color:var(--site-text-light)]"
    >
      {member.name.charAt(0)}
    </div>
    <h3 className="mb-2 text-2xl font-semibold">{member.name}</h3>
    <p className="mb-4 font-semibold text-[color:var(--site-text-accent)]">
      {member.role}
    </p>
    <p className="leading-relaxed">{member.description}</p>
  </article>
));
TeamCard.displayName = "TeamCard";

const TimelineItem = memo(({ milestone }: { milestone: Milestone }) => (
  <li className="flex flex-col items-start gap-4 md:flex-row md:items-center md:gap-6">
    <span className="z-10 shrink-0 rounded-full bg-[color:var(--site-text-accent)] px-6 py-3 font-semibold text-[color:var(--site-text-light)]">
      {milestone.year}
    </span>
    <div className="flex-1 rounded-[15px] border border-[color:var(--site-border-primary)] bg-[color:var(--site-bg-card)] p-6 text-[color:var(--site-text-primary)] shadow-[var(--site-shadow-light)]">
      <h3 className="mb-2 text-xl font-semibold">{milestone.title}</h3>
      <p className="leading-relaxed">{milestone.description}</p>
    </div>
  </li>
));
TimelineItem.displayName = "TimelineItem";

const AboutPage: React.FC = () => (
  <div className="min-h-screen">
    <section
      className="bg-[image:var(--primary-gradient)] py-14 text-center text-[color:var(--site-text-light)] sm:py-24"
      aria-labelledby="about-hero-title"
    >
      <div className="mx-auto max-w-[1200px] px-5">
        <h1
          id="about-hero-title"
          className="mb-5 text-3xl font-bold sm:text-4xl lg:text-5xl"
        >
          О проекте MARS Client
        </h1>
        <p className="mx-auto max-w-[600px] text-lg opacity-90">
          Мощная платформа для создания профессиональных стримов с
          интерактивными компонентами
        </p>
      </div>
    </section>

    <section
      className="bg-[color:var(--site-bg-primary)] py-14 sm:py-24"
      aria-labelledby="about-mission-title"
    >
      <div className="mx-auto grid max-w-[1200px] grid-cols-1 items-center gap-10 px-5 md:grid-cols-2 md:gap-14">
        <div className="text-[color:var(--site-text-primary)]">
          <h2
            id="about-mission-title"
            className="mb-6 text-2xl font-bold sm:text-3xl"
          >
            Наша миссия
          </h2>
          <p className="mb-5 text-lg leading-relaxed">
            MARS Client создан для того, чтобы помочь стримерам создавать
            качественный контент с минимальными усилиями. Мы предоставляем
            готовые решения для всех аспектов стриминга: от красивых алертов до
            мощной панели управления.
          </p>
          <p className="text-lg leading-relaxed">
            Наша цель - сделать стриминг доступным и профессиональным для всех,
            кто хочет делиться своим контентом с миром.
          </p>
        </div>

        <div className="flex justify-center">
          <dl className="grid w-full grid-cols-1 gap-6 rounded-[20px] border border-[color:var(--site-border-primary)] bg-[color:var(--site-bg-card)] p-8 text-center shadow-[var(--site-shadow-light)] sm:grid-cols-3">
            {STATS.map(stat => (
              <div
                key={stat.label}
                className="flex flex-col-reverse items-center"
              >
                <dt className="text-sm font-medium text-[color:var(--site-text-primary)]">
                  {stat.label}
                </dt>
                <dd className="mb-2 text-3xl font-bold text-[color:var(--site-text-accent)]">
                  {stat.value}
                </dd>
              </div>
            ))}
          </dl>
        </div>
      </div>
    </section>

    <section
      className="bg-[color:var(--site-bg-card)] py-14 sm:py-24"
      aria-labelledby="about-team-title"
    >
      <div className="mx-auto max-w-[1200px] px-5">
        <h2 id="about-team-title" className={sectionTitleClassName}>
          Наша команда
        </h2>
        <div className="grid grid-cols-1 gap-8 md:grid-cols-2 xl:grid-cols-3">
          {TEAM_MEMBERS.map(member => (
            <TeamCard key={member.name} member={member} />
          ))}
        </div>
      </div>
    </section>

    <section
      className="bg-[color:var(--site-bg-primary)] py-14 sm:py-24"
      aria-labelledby="about-timeline-title"
    >
      <div className="mx-auto max-w-[1200px] px-5">
        <h2 id="about-timeline-title" className={sectionTitleClassName}>
          История развития
        </h2>
        <ol className="mx-auto flex max-w-[800px] list-none flex-col gap-8 p-0">
          {MILESTONES.map(milestone => (
            <TimelineItem key={milestone.title} milestone={milestone} />
          ))}
        </ol>
      </div>
    </section>

    <section
      className="bg-[linear-gradient(135deg,#2c3e50_0%,#34495e_100%)] py-14 text-center text-[color:var(--site-text-light)] sm:py-24"
      aria-labelledby="about-cta-title"
    >
      <div className="mx-auto max-w-[1200px] px-5">
        <h2
          id="about-cta-title"
          className="mb-5 text-2xl font-bold sm:text-3xl"
        >
          Готовы присоединиться?
        </h2>
        <p className="mb-10 text-lg opacity-90">
          Начните использовать MARS Client уже сегодня
        </p>
        <div className="flex flex-col items-center justify-center gap-5 sm:flex-row">
          <Link
            to="/pyroalerts"
            className="rounded-full bg-[linear-gradient(45deg,#ffd700,#ffed4e)] px-8 py-4 text-lg font-semibold text-[color:var(--site-bg-primary)] transition hover:-translate-y-0.5 hover:shadow-[0_8px_25px_rgb(255_215_0_/_40%)]"
          >
            Попробовать бесплатно
          </Link>
          <Link
            to="/contacts"
            className="rounded-full border-2 border-white/30 bg-white/10 px-8 py-4 text-lg font-semibold text-[color:var(--site-text-light)] transition hover:-translate-y-0.5 hover:bg-white/20"
          >
            Связаться с нами
          </Link>
        </div>
      </div>
    </section>
  </div>
);

export default AboutPage;
