import tsconfigPaths from "vite-tsconfig-paths";
import { defineConfig } from "vitest/config";

// Stryker's Vitest runner does not support browser mode, so mutation tests run
// only the jsdom unit project (the Storybook project stays on `vitest.config.ts`).
export default defineConfig({
  plugins: [tsconfigPaths()],
  test: {
    name: "unit",
    environment: "jsdom",
    include: ["src/**/*.test.{ts,tsx}", "src/**/*.spec.{ts,tsx}"],
    setupFiles: ["src/tests/vitest.setup.ts"],
    testTimeout: 60000,
  },
});
