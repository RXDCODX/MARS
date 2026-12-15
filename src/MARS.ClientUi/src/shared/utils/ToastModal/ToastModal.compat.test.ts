import { describe, expect, it } from "vitest";

import {
  createErrorToast,
  createInfoToast,
  createSuccessToast,
  createWarningToast,
} from "./ToastModal.compat";

describe("ToastModal.compat", () => {
  it("создаёт результаты", () => {
    expect(createSuccessToast("ok").success).toBe(true);
    expect(createInfoToast("info").success).toBe(true);
    expect(createErrorToast("err").success).toBe(false);
    expect(createWarningToast("warn").success).toBe(false);
  });
});
