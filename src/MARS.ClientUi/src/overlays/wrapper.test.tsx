import { render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

vi.mock("@/shared/api/realtime/useOverlayHubLifecycle", () => ({
  useOverlayHubLifecycle: vi.fn(),
}));

import { OBSComponentWrapper, OBSComponentWrapperNoHub } from "./wrapper";

describe("OBSComponentWrapper", () => {
  it("ставит прозрачный фон body на время жизни и восстанавливает после", () => {
    document.body.style.setProperty("background-color", "rgb(1, 2, 3)");
    const { unmount } = render(
      <OBSComponentWrapper>
        <span>inside</span>
      </OBSComponentWrapper>
    );
    expect(screen.getByText("inside")).toBeTruthy();
    expect(document.body.style.getPropertyValue("background-color")).toBe(
      "transparent"
    );
    unmount();
    expect(document.body.style.getPropertyValue("background-color")).toBe(
      "rgb(1, 2, 3)"
    );
  });

  it("NoHub-вариант тоже ставит прозрачный фон", () => {
    const { unmount } = render(
      <OBSComponentWrapperNoHub>
        <span>plain</span>
      </OBSComponentWrapperNoHub>
    );
    expect(screen.getByTestId("obs-component-wrapper")).toBeTruthy();
    expect(document.body.style.getPropertyValue("background-color")).toBe(
      "transparent"
    );
    unmount();
  });
});
