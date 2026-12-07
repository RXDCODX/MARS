import { fileURLToPath } from "node:url";

import type { StorybookConfig } from "@storybook/react-vite";
import path from "path";

const dirname = path.dirname(fileURLToPath(import.meta.url));

const config: StorybookConfig = {
  stories: ["../src/**/*.mdx", "../src/**/*.stories.@(js|jsx|mjs|ts|tsx)"],
  typescript: {
    reactDocgen: false,
  },
  addons: [
    "@chromatic-com/storybook",
    "@storybook/addon-docs",
    "@storybook/addon-onboarding",
    "@storybook/addon-a11y",
    "@storybook/addon-vitest",
    "@storybook/addon-links",
    "msw-storybook-addon",
  ],
  framework: {
    name: "@storybook/react-vite",
    options: {},
  },
  staticDirs: ["../public", "../src/overlays/FumoFriday/FumosVideos"],
  viteFinal: async config => {
    // Настройка для GitHub Pages.
    //
    // Storybook 10 больше не принимает `--base`, поэтому base приходит
    // переменной окружения: `/MARS/` для project site и `./` для локальной
    // сборки и разработки. `import.meta.env.BASE_URL` подхватывает его, и
    // абсолютные адреса вроде MSW-воркера резолвятся правильно.
    const storybookBase = process.env.STORYBOOK_BASE;

    if (storybookBase !== undefined && storybookBase.length > 0) {
      config.base = storybookBase;
    } else if (config.base === undefined) {
      config.base = "./";
    }

    // Настройки для обработки видео файлов
    config.assetsInclude = config.assetsInclude || [];
    if (Array.isArray(config.assetsInclude)) {
      config.assetsInclude.push("**/*.webm", "**/*.mp4", "**/*.gif");
    }

    // Настройки для обработки ассетов
    config.define = {
      ...config.define,
      "import.meta.env.PROD": false,
      "import.meta.env.DEV": true,
      // API в Storybook живёт под тем же base, что и сайт: MSW-воркер
      // зарегистрирован в /MARS/ и не перехватывает запросы к корню домена.
      "import.meta.env.VITE_API_BASE_URL": JSON.stringify(
        process.env.STORYBOOK_BASE ?? "/"
      ),
    };

    // Алиасы берутся из tsconfig.app.json через vite-tsconfig-paths
    config.plugins = config.plugins || [];
    const { default: tsconfigPaths } = await import("vite-tsconfig-paths");
    config.plugins.push(
      tsconfigPaths({
        projects: [path.resolve(dirname, "../tsconfig.app.json")],
      })
    );

    // SCSS-файлы пишут `@use "@/app/global.scss"`, а Sass резолвит импорты
    // через `resolve.alias`, а не через TS-пути. Без этого Storybook падает на
    // компиляции стилей SoundRequest, хотя приложение собирается.
    const srcDirectory = path.resolve(dirname, "../src");
    config.resolve = config.resolve || {};
    config.resolve.alias = {
      ...(config.resolve.alias as Record<string, string> | undefined),
      "@": srcDirectory,
      "@/components": path.join(srcDirectory, "components"),
      "@/shared": path.join(srcDirectory, "shared"),
      "@/contexts": path.join(srcDirectory, "contexts"),
      "@/routes": path.join(srcDirectory, "routes"),
      "@/app": path.join(srcDirectory, "app"),
      "@/assets": path.join(srcDirectory, "assets"),
      "@/styles": path.join(srcDirectory, "styles"),
      "@/utils": path.join(srcDirectory, "shared/utils"),
      "@/api": path.join(srcDirectory, "shared/api"),
      "@/types": path.join(srcDirectory, "shared/types"),
      "@/pages": path.join(srcDirectory, "pages"),
      "@/overlays": path.join(srcDirectory, "overlays"),
    };

    // Настройки для CSS модулей
    if (config.css) {
      config.css.modules = {
        ...config.css.modules,
        localsConvention: "camelCase",
        generateScopedName: "[name]__[local]___[hash:base64:5]",
      };
    }

    return config;
  },
  env: config => ({
    ...config,
    VITE_STATE: "book",
  }),
};
export default config;
