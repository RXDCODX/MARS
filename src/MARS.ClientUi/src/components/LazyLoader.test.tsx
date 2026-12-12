/* eslint-disable unicorn/filename-case -- директории компонентов названы в PascalCase */
import { render } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { OBSLazyLoader, PageLoader } from "./LazyLoader";

describe("LazyLoader", () => {
  it("centres a large spinner on a full-height transparent screen", () => {
    const { container } = render(<OBSLazyLoader />);

    const wrapper = container.firstElementChild as HTMLElement;

    expect(container.querySelector(".ant-spin-lg")).toBeTruthy();
    expect(wrapper.style.height).toBe("100vh");
    expect(wrapper.style.backgroundColor).toBe("transparent");
    expect(wrapper.style.display).toBe("flex");
  });

  it("reserves viewport height and uses the site text colour for pages", () => {
    const { container } = render(<PageLoader />);

    const wrapper = container.firstElementChild as HTMLElement;

    expect(container.querySelector(".ant-spin-lg")).toBeTruthy();
    expect(wrapper.style.minHeight).toBe("60vh");
    expect(wrapper.style.color).toBe("var(--site-text-primary)");
    expect(wrapper.style.display).toBe("flex");
  });
});
