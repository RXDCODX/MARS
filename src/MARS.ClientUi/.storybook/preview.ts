import "./storybook-global.scss";

import type { Preview } from "@storybook/react-vite";
import { setupWorker } from "msw/browser";
import { mswLoader } from "msw-storybook-addon/csf3";

import { storybookHandlers } from "../src/overlays/__storybook__/mswHandlers";
import {
  withStorybookAttribute,
  withThemeProvider,
  withToastModalProvider,
} from "./decorators";

/**
 * Воркер MSW с адресом под base сборки.
 *
 * По умолчанию аддон ищет `/mockServiceWorker.js`, но опубликованный Storybook
 * живёт по `/MARS/`, и от корня файл не находится. `BASE_URL` знает фактический
 * base: `/` в dev, `/MARS/` на GitHub Pages.
 */
const startMswWorker = async () => {
  const worker = setupWorker();

  await worker.start({
    quiet: true,
    serviceWorker: {
      url: `${import.meta.env.BASE_URL}mockServiceWorker.js`,
    },
    onUnhandledRequest: "bypass",
  });

  return worker;
};

const preview: Preview = {
  decorators: [
    withThemeProvider,
    withToastModalProvider,
    withStorybookAttribute,
  ],
  loaders: [mswLoader(startMswWorker)],
  parameters: {
    msw: storybookHandlers,

    controls: {
      matchers: {
        color: /(background|color)$/i,
        date: /Date$/i,
      },
    },

    a11y: {
      // 'todo' - show a11y violations in the test UI only
      // 'error' - fail CI on a11y violations
      // 'off' - skip a11y checks entirely
      test: "todo",
    },

    backgrounds: {
      default: "dark",
      values: [
        {
          name: "dark",
          value: "#000000",
        },
        {
          name: "light",
          value: "#ffffff",
        },
        {
          name: "gradient",
          value: "linear-gradient(135deg, #667eea 0%, #764ba2 100%)",
        },
      ],
    },
  },

  globalTypes: {
    theme: {
      description: "Global theme for components",
      defaultValue: "dark",
      toolbar: {
        title: "Theme",
        icon: "circlehollow",
        items: ["light", "dark"],
        dynamicTitle: true,
      },
    },
  },
};

export default preview;
