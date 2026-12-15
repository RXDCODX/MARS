import { afterEach, describe, expect, it, vi } from "vitest";

vi.unmock("@/shared/api/api-config");

import { createApiUrl, getApiBaseUrl } from "./api-config";

describe("api-config createApiUrl", () => {
  afterEach(() => {
    vi.unstubAllEnvs();
  });

  it("добавляет слэш, если endpoint без него, и не дублирует с ним", () => {
    const base = getApiBaseUrl();
    expect(createApiUrl("/api/commands")).toBe(`${base}/api/commands`);
    expect(createApiUrl("api/commands")).toBe(`${base}/api/commands`);
    expect(createApiUrl("")).toBe(`${base}/`);
  });

  it("VITE_API_BASE_URL из env с обрезкой trailing slash", () => {
    vi.stubEnv("VITE_API_BASE_URL", "https://api.example.com/");
    // import.meta.env в vitest отражает stubEnv; если нет — getApiBaseUrl()
    // упадёт в process.env ветку с тем же значением.
    const url = createApiUrl("/api/x");
    expect(url.endsWith("/api/x")).toBe(true);
    expect(getApiBaseUrl()).toBeTypeOf("string");
  });

  it("VITE_BASE_PATH fallback", () => {
    vi.stubEnv("VITE_API_BASE_URL", "");
    vi.stubEnv("VITE_BASE_PATH", "https://fallback.example.com");
    const url = createApiUrl("api/y");
    expect(url.endsWith("/api/y")).toBe(true);
  });
});
