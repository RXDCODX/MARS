export interface FooterLink {
  to: string;
  label: string;
}

export interface FooterLinkSection {
  title: string;
  links: readonly FooterLink[];
}

export interface FooterSocialLink {
  href: string;
  label: string;
  icon: string;
}

export const FOOTER_LINK_SECTIONS: readonly FooterLinkSection[] = [
  {
    title: "Быстрые ссылки",
    links: [
      { to: "/", label: "Главная" },
      { to: "/about", label: "О проекте" },
      { to: "/docs", label: "Документация" },
      { to: "/contacts", label: "Контакты" },
    ],
  },
  {
    title: "OBS Компоненты",
    links: [
      { to: "/pyroalerts", label: "Pyro Alerts" },
      { to: "/waifu", label: "Waifu Alerts" },
      { to: "/chath", label: "Горизонтальный чат" },
      { to: "/chatv", label: "Вертикальный чат" },
    ],
  },
  {
    title: "Панель управления",
    links: [
      { to: "/admin", label: "Админ панель" },
      { to: "/activity", label: "Бизнес-активности" },
      { to: "/main", label: "Просмотр серверов" },
      { to: "/services", label: "Сервисы" },
    ],
  },
];

export const FOOTER_SOCIAL_LINKS: readonly FooterSocialLink[] = [
  { href: "#", label: "GitHub", icon: "🐙" },
  { href: "#", label: "Discord", icon: "💬" },
  { href: "#", label: "Twitter", icon: "🐦" },
];
