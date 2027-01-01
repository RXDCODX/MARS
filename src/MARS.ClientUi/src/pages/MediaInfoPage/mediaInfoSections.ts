export const mediaInfoSectionIds = {
  basic: "media-info-section-basic",
  reward: "media-info-section-reward",
  file: "media-info-section-file",
  position: "media-info-section-position",
  behavior: "media-info-section-behavior",
  styles: "media-info-section-styles",
} as const;

export const mediaInfoSectionLinks = [
  { id: mediaInfoSectionIds.basic, label: "Основные данные" },
  { id: mediaInfoSectionIds.reward, label: "Своя награда" },
  { id: mediaInfoSectionIds.file, label: "Файл" },
  { id: mediaInfoSectionIds.position, label: "Позиция и размер" },
  { id: mediaInfoSectionIds.behavior, label: "Поведение" },
  { id: mediaInfoSectionIds.styles, label: "Стили" },
];
