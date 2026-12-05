import { Alert } from "antd";
import { memo, useCallback, useEffect, useRef, useState } from "react";

interface ContactChannel {
  icon: string;
  title: string;
  value: string;
  link: string;
}

interface FaqEntry {
  question: string;
  answer: string;
}

const CONTACT_CHANNELS: ContactChannel[] = [
  {
    icon: "📧",
    title: "Email",
    value: "support@marsclient.com",
    link: "mailto:support@marsclient.com",
  },
  {
    icon: "💬",
    title: "Discord",
    value: "MARS Client Community",
    link: "#",
  },
  {
    icon: "🐙",
    title: "GitHub",
    value: "github.com/marsclient",
    link: "#",
  },
  {
    icon: "📱",
    title: "Telegram",
    value: "@marsclient_support",
    link: "#",
  },
];

const FAQ_ENTRIES: FaqEntry[] = [
  {
    question: "Как начать использовать MARS Client?",
    answer:
      "Скачайте приложение, создайте аккаунт и следуйте инструкциям по настройке. Наша документация поможет вам быстро освоить все функции.",
  },
  {
    question: "Поддерживаются ли мобильные устройства?",
    answer:
      "Да, MARS Client работает на всех современных устройствах, включая смартфоны и планшеты.",
  },
  {
    question: "Есть ли бесплатная версия?",
    answer:
      "Да, мы предлагаем бесплатный план с базовыми функциями. Для расширенных возможностей доступны платные подписки.",
  },
  {
    question: "Как получить техническую поддержку?",
    answer:
      "Вы можете обратиться к нам через форму выше, Discord сервер или email. Мы отвечаем в течение 24 часов.",
  },
];

const SUBJECT_OPTIONS = [
  { value: "general", label: "Общий вопрос" },
  { value: "technical", label: "Техническая поддержка" },
  { value: "feature", label: "Предложение функции" },
  { value: "bug", label: "Сообщить об ошибке" },
  { value: "partnership", label: "Партнерство" },
];

const EMPTY_FORM = { name: "", email: "", subject: "", message: "" };

const inputClassName =
  "w-full rounded-[10px] border-2 border-[color:var(--site-border-primary)] bg-[color:var(--site-bg-primary)] px-4 py-3 text-base text-[color:var(--site-text-primary)] transition focus:border-[color:var(--site-text-accent)] focus:ring-[3px] focus:ring-[color:var(--site-focus-ring)] focus:outline-none placeholder:text-[color:var(--site-text-primary)] placeholder:opacity-60";

const labelClassName =
  "text-sm font-semibold text-[color:var(--site-text-primary)]";

const ContactCard = memo(({ channel }: { channel: ContactChannel }) => (
  <a
    href={channel.link}
    target="_blank"
    rel="noopener noreferrer"
    className="flex items-center gap-4 rounded-[15px] border border-[color:var(--site-border-primary)] bg-[color:var(--site-bg-card)] p-5 shadow-[var(--site-shadow-light)] transition hover:-translate-y-1 hover:shadow-[var(--site-shadow-heavy)]"
    aria-label={`${channel.title}: ${channel.value}`}
  >
    <span
      aria-hidden="true"
      className="flex h-[60px] w-[60px] shrink-0 items-center justify-center rounded-full bg-[image:var(--primary-gradient)] text-3xl text-[color:var(--site-text-light)]"
    >
      {channel.icon}
    </span>
    <span className="flex flex-col">
      <span className="text-lg font-semibold text-[color:var(--site-text-primary)]">
        {channel.title}
      </span>
      <span className="text-[color:var(--site-text-primary)]">
        {channel.value}
      </span>
    </span>
  </a>
));
ContactCard.displayName = "ContactCard";

const FaqItem = memo(({ entry }: { entry: FaqEntry }) => (
  <li className="rounded-[15px] border border-[color:var(--site-border-primary)] border-l-4 border-l-[color:var(--site-text-accent)] bg-[color:var(--site-bg-tertiary)] p-7">
    <h3 className="mb-3 text-xl font-semibold text-[color:var(--site-text-primary)]">
      {entry.question}
    </h3>
    <p className="leading-relaxed text-[color:var(--site-text-primary)]">
      {entry.answer}
    </p>
  </li>
));
FaqItem.displayName = "FaqItem";

const ContactsPage: React.FC = () => {
  const [formData, setFormData] = useState(EMPTY_FORM);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [submitStatus, setSubmitStatus] = useState<
    "idle" | "success" | "error"
  >("idle");
  const timersReference = useRef<ReturnType<typeof setTimeout>[]>([]);

  useEffect(
    () => () => {
      for (const timer of timersReference.current) clearTimeout(timer);
    },
    []
  );

  const handleInputChange = useCallback(
    (
      event: React.ChangeEvent<
        HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement
      >
    ) => {
      const { name, value } = event.target;
      setFormData(previous => ({ ...previous, [name]: value }));
    },
    []
  );

  const handleSubmit = (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setIsSubmitting(true);
    setSubmitStatus("idle");

    // Имитация отправки формы: результат приходит через 2 секунды, затем
    // подтверждение скрывается само через 3 секунды.
    timersReference.current.push(
      setTimeout(() => {
        setIsSubmitting(false);
        setSubmitStatus("success");
        setFormData(EMPTY_FORM);
        timersReference.current.push(
          setTimeout(() => setSubmitStatus("idle"), 3000)
        );
      }, 2000)
    );
  };

  return (
    <div className="min-h-screen">
      <section
        className="bg-[image:var(--primary-gradient)] py-14 text-center text-[color:var(--site-text-light)] sm:py-24"
        aria-labelledby="contacts-hero-title"
      >
        <div className="mx-auto max-w-[1200px] px-5">
          <h1
            id="contacts-hero-title"
            className="mb-5 text-3xl font-bold sm:text-4xl lg:text-5xl"
          >
            Свяжитесь с нами
          </h1>
          <p className="mx-auto max-w-[600px] text-lg opacity-90">
            Есть вопросы или предложения? Мы всегда готовы помочь!
          </p>
        </div>
      </section>

      <section
        className="bg-[color:var(--site-bg-primary)] py-14 sm:py-24"
        aria-labelledby="contacts-info-title"
      >
        <div className="mx-auto grid max-w-[1200px] grid-cols-1 gap-10 px-5 md:grid-cols-2 md:gap-14">
          <div>
            <h2
              id="contacts-info-title"
              className="mb-5 text-2xl font-bold text-[color:var(--site-text-primary)] sm:text-3xl"
            >
              Наши контакты
            </h2>
            <p className="mb-10 text-lg leading-relaxed text-[color:var(--site-text-primary)]">
              Выберите наиболее удобный для вас способ связи. Мы постараемся
              ответить в кратчайшие сроки.
            </p>

            <div className="flex flex-col gap-5">
              {CONTACT_CHANNELS.map(channel => (
                <ContactCard key={channel.title} channel={channel} />
              ))}
            </div>
          </div>

          <div className="rounded-[20px] border border-[color:var(--site-border-primary)] bg-[color:var(--site-bg-card)] p-6 shadow-[var(--site-shadow-light)] sm:p-10">
            <h2 className="mb-4 text-2xl font-bold text-[color:var(--site-text-primary)] sm:text-3xl">
              Отправить сообщение
            </h2>
            <p className="mb-7 leading-relaxed text-[color:var(--site-text-primary)]">
              Заполните форму ниже, и мы свяжемся с вами в ближайшее время.
            </p>

            <form onSubmit={handleSubmit} className="flex flex-col gap-5">
              <div className="flex flex-col gap-2">
                <label htmlFor="contact-name" className={labelClassName}>
                  Имя *
                </label>
                <input
                  type="text"
                  id="contact-name"
                  name="name"
                  value={formData.name}
                  onChange={handleInputChange}
                  required
                  autoComplete="name"
                  placeholder="Ваше имя"
                  className={inputClassName}
                />
              </div>

              <div className="flex flex-col gap-2">
                <label htmlFor="contact-email" className={labelClassName}>
                  Email *
                </label>
                <input
                  type="email"
                  id="contact-email"
                  name="email"
                  value={formData.email}
                  onChange={handleInputChange}
                  required
                  autoComplete="email"
                  placeholder="your@email.com"
                  className={inputClassName}
                />
              </div>

              <div className="flex flex-col gap-2">
                <label htmlFor="contact-subject" className={labelClassName}>
                  Тема *
                </label>
                <select
                  id="contact-subject"
                  name="subject"
                  value={formData.subject}
                  onChange={handleInputChange}
                  required
                  className={inputClassName}
                >
                  <option value="">Выберите тему</option>
                  {SUBJECT_OPTIONS.map(option => (
                    <option key={option.value} value={option.value}>
                      {option.label}
                    </option>
                  ))}
                </select>
              </div>

              <div className="flex flex-col gap-2">
                <label htmlFor="contact-message" className={labelClassName}>
                  Сообщение *
                </label>
                <textarea
                  id="contact-message"
                  name="message"
                  value={formData.message}
                  onChange={handleInputChange}
                  required
                  rows={6}
                  placeholder="Опишите ваш вопрос или предложение..."
                  className={`${inputClassName} min-h-[120px] resize-y`}
                />
              </div>

              <button
                type="submit"
                disabled={isSubmitting}
                aria-busy={isSubmitting}
                className="mt-2 rounded-full bg-[image:var(--primary-gradient)] px-8 py-4 text-lg font-semibold text-[color:var(--site-text-light)] transition hover:-translate-y-0.5 hover:shadow-[var(--site-shadow-heavy)] disabled:cursor-not-allowed disabled:opacity-70"
              >
                {isSubmitting ? "Отправка..." : "Отправить сообщение"}
              </button>

              <div aria-live="polite">
                {submitStatus === "success" && (
                  <Alert
                    type="success"
                    showIcon
                    message="Сообщение успешно отправлено! Мы свяжемся с вами в ближайшее время."
                  />
                )}
                {submitStatus === "error" && (
                  <Alert
                    type="error"
                    showIcon
                    message="Произошла ошибка при отправке. Попробуйте еще раз."
                  />
                )}
              </div>
            </form>
          </div>
        </div>
      </section>

      <section
        className="bg-[color:var(--site-bg-card)] py-14 sm:py-24"
        aria-labelledby="contacts-faq-title"
      >
        <div className="mx-auto max-w-[1200px] px-5">
          <h2
            id="contacts-faq-title"
            className="mb-10 text-center text-2xl font-bold text-[color:var(--site-text-primary)] sm:mb-14 sm:text-3xl"
          >
            Часто задаваемые вопросы
          </h2>
          <ul className="grid list-none grid-cols-1 gap-6 p-0 md:grid-cols-2 md:gap-8">
            {FAQ_ENTRIES.map(entry => (
              <FaqItem key={entry.question} entry={entry} />
            ))}
          </ul>
        </div>
      </section>
    </div>
  );
};

export default ContactsPage;
