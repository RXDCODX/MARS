/**
 * Приводит CJS-модуль к ожидаемому ESM-значению по умолчанию.
 *
 * Часть зависимостей (`react-canvas-confetti` и его preset-обёртки) собрана в
 * CJS с `exports.default`. Vite в приложении подставляет `.default` сам, но
 * браузерный прогон Storybook получает namespace-объект, и React падает с
 * «Element type is invalid: got object». Хелпер одинаково работает в обоих
 * случаях: если `.default` есть — берём его, иначе возвращаем значение как есть.
 */
export function interopDefault<T>(module: T): T {
  if (
    module !== null &&
    typeof module === "object" &&
    "default" in (module as Record<string, unknown>)
  ) {
    const candidate = (module as { default?: unknown }).default;

    if (candidate !== undefined) {
      return candidate as T;
    }
  }

  return module;
}
