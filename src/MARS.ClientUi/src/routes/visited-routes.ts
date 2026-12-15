/**
 * Какие маршруты пользователь уже открывал.
 *
 * Список нужен странице /routes, чтобы подсветить ни разу не открытые страницы.
 * Хранилище может отсутствовать или падать (SSR, приватный режим, квота) —
 * отметка о посещении не должна ломать навигацию, поэтому ошибки глушатся.
 */
const STORAGE_KEY = "mars.visitedRoutes";

const storage = (): Storage | undefined => {
  try {
    return typeof localStorage === "undefined" ? undefined : localStorage;
  } catch {
    return undefined;
  }
};

export function getVisitedRoutes(): Set<string> {
  try {
    const raw = storage()?.getItem(STORAGE_KEY);
    const parsed: unknown = raw ? JSON.parse(raw) : [];
    return new Set(
      Array.isArray(parsed)
        ? parsed.filter((path): path is string => typeof path === "string")
        : []
    );
  } catch {
    return new Set();
  }
}

export function markRouteVisited(path: string): void {
  const visited = getVisitedRoutes();
  if (visited.has(path)) return;
  visited.add(path);
  try {
    storage()?.setItem(STORAGE_KEY, JSON.stringify([...visited]));
  } catch {
    // Запись недоступна — отметка не сохранится, страница просто останется «новой».
  }
}
