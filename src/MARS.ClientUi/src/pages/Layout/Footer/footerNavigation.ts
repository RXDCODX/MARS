export interface FooterLink {
  to: string;
  label: string;
}

export interface FooterLinkSection {
  title: string;
  links: readonly FooterLink[];
}

export const FOOTER_LINK_SECTIONS: readonly FooterLinkSection[] = [
  {
    title: "Быстрые ссылки",
    links: [{ to: "/", label: "Главная" }],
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
    links: [{ to: "/activity", label: "Бизнес-активности" }],
  },
];
