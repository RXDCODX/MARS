/**
 * Ожидание условия с таймаутом.
 *
 * `expect.poll` не типизирован в `storybook/test`, поэтому стори ждут явно:
 * проверка повторяется до успеха или до истечения таймаута.
 */
export async function waitFor<T>(
  check: () => T,
  {
    timeout = 3000,
    interval = 50,
  }: { timeout?: number; interval?: number } = {}
): Promise<T> {
  const startedAt = Date.now();

  for (;;) {
    const value = check();

    if (value) {
      return value;
    }

    if (Date.now() - startedAt >= timeout) {
      throw new Error(`waitFor: условие не выполнено за ${timeout} мс`);
    }

    await new Promise(resolve => setTimeout(resolve, interval));
  }
}
