import path from "node:path";
import { fileURLToPath } from "node:url";

import { storybookTest } from "@storybook/addon-vitest/vitest-plugin";
import { playwright } from "@vitest/browser-playwright";
import tsconfigPaths from "vite-tsconfig-paths";
import { defineConfig } from "vitest/config";

const dirname =
  typeof __dirname !== "undefined"
    ? __dirname
    : path.dirname(fileURLToPath(import.meta.url));

/**
 * Таймаут одного теста.
 *
 * Умолчание vitest — 5 секунд, и три теста в этом проекте в него не укладываются:
 * они импортируют большие деревья модулей (RoutesPage, WaifuRollPage,
 * OBSComponentsSmokeCoverage), и на этой машине импорт занимает около 6 секунд.
 * То есть падал не тест, а трансформация, и результат зависел от скорости
 * машины: на CI тот же код мог пройти, а локально падал.
 *
 * Тяжёлые тесты с AntD и userEvent на нагруженном CI-раннере доходят до 16
 * секунд, поэтому лимит 60 секунд — как у команд с `--coverage`. Зависание он
 * всё равно ловит, в отличие от `testTimeout: 0`.
 */
const UNIT_TEST_TIMEOUT_MS = 60000;

export default defineConfig(() => {
  const plugins = [tsconfigPaths()];
  const includeStorybook = !process.env.SKIP_STORYBOOK_VITEST;

  return {
    plugins,
    optimizeDeps: {
      // Без предварительной оптимизации Vite находит antd-style уже во время
      // прогона историй и перезагружает страницу, что роняет остальные тесты.
      include: ["antd-style"],
    },
    test: {
      /**
       * Покрытие модульных тестов.
       *
       * Раньше покрытия не было вовсе, поэтому его нельзя было ни увидеть, ни
       * двигать: любой разговор «сколько у нас протестировано» упирался в
       * отсутствие цифры. Замер на `origin/main` (коммит `3440270c`): lines
       * 26.86%, statements 26.41%, functions 24.93%, branches 25.11% по 622
       * файлам.
       *
       * Пороги ниже — обязательные значения покрытия: гейт в CI блокирующий,
       * ветка красная, пока пороги не достигнуты. Пороги только поднимаются по
       * мере прихода тестов; опускать их нельзя — иначе падение покрытия
       * перестаёт быть заметным.
       *
       * Считается только по флагу `--coverage`, обычный прогон остаётся
       * быстрым.
       *
       * `testTimeout` общий — 60 секунд (см. `UNIT_TEST_TIMEOUT_MS`); команды с
       * `--coverage` передают то же значение флагом.
       */
      coverage: {
        provider: "v8",
        reportsDirectory: "coverage",
        reporter: ["text-summary", "json-summary", "html", "lcov"],
        include: ["src/**/*.{ts,tsx}"],
        exclude: [
          "src/**/*.test.{ts,tsx}",
          "src/**/*.spec.{ts,tsx}",
          "src/**/*.stories.{ts,tsx}",
          "src/**/*.d.ts",
          "src/tests/**",
          "src/components/ReactBitsBackgrounds/**",
          // Сгенерированный по swagger клиент: правится не руками, поэтому его
          // проценты говорили бы о генераторе, а не о тестах.
          "src/api/**",
        ],
        reportOnFailure: true,
        thresholds: {
          lines: 60,
          branches: 60,
          functions: 95,
          statements: 95,
        },
      },
      projects: includeStorybook
        ? [
            {
              extends: true,
              test: {
                name: "unit",
                environment: "jsdom",
                include: ["src/**/*.test.{ts,tsx}", "src/**/*.spec.{ts,tsx}"],
                setupFiles: ["src/tests/vitest.setup.ts"],
                testTimeout: UNIT_TEST_TIMEOUT_MS,
              },
            },
            {
              extends: true,
              plugins: [
                storybookTest({
                  configDir: path.join(dirname, ".storybook"),
                  // Гейт проверяет оверлеи — их истории помечены тегом
                  // `overlay`. Легаси-истории подкомпонентов (панели табло,
                  // плеер Sound Request) проверялись бы своими тестами, а не
                  // браузерным прогоном всего каталога.
                  tags: { include: ["overlay"] },
                }),
              ],
              test: {
                name: "storybook",
                testTimeout: 20_000,
                hookTimeout: 20_000,
                browser: {
                  enabled: true,
                  headless: true,
                  provider: playwright({
                    launchOptions: {
                      args: [
                        "--autoplay-policy=no-user-gesture-required",
                        // Headless Chromium без GPU не создаёт WebGL-контекст
                        // для WebGL2-фонов, если не включить программный
                        // растеризатор SwiftShader.
                        "--enable-unsafe-swiftshader",
                        "--use-angle=swiftshader",
                      ],
                    },
                  }),
                  instances: [
                    {
                      browser: "chromium",
                    },
                  ],
                },
                setupFiles: [".storybook/vitest.setup.ts"],
              },
            },
          ]
        : [
            {
              extends: true,
              test: {
                name: "unit",
                environment: "jsdom",
                include: ["src/**/*.test.{ts,tsx}", "src/**/*.spec.{ts,tsx}"],
                setupFiles: ["src/tests/vitest.setup.ts"],
                testTimeout: UNIT_TEST_TIMEOUT_MS,
              },
            },
          ],
    },
  };
});
