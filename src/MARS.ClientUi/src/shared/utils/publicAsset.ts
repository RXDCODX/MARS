/**
 * Адрес файла из `public/` с учётом базового пути сборки.
 *
 * Абсолютные строки вида `/flags/ru.svg` работают только тогда, когда
 * приложение отдаётся с корня домена. Storybook на GitHub Pages живёт по
 * `/MARS/`, и такие пути там дают 404. `import.meta.env.BASE_URL` знает
 * фактический base: `/` для приложения, `/MARS/` для опубликованного
 * Storybook.
 *
 * Фиксированные файлы (одна картинка, один звук) надёжнее импортировать —
 * Vite сам подставит base и добавит хеш. Хелпер нужен там, где путь
 * собирается динамически: флаги стран, иконки провайдеров, каталоги призов.
 */
export function assetUrl(path: string): string {
  const base = import.meta.env.BASE_URL || "/";
  const normalized = path.replace(/^\/+/, "");

  return base.endsWith("/") ? `${base}${normalized}` : `${base}/${normalized}`;
}
