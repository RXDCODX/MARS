import { renderHook } from "@testing-library/react";
import { Button, ConfigProvider, Input } from "antd";
import { render } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import { useGeekTheme } from "./geekTheme";
import { useMuiTheme } from "./muiTheme";

const renderWithTheme = (theme: never) =>
  render(
    <ConfigProvider theme={theme}>
      <Button type="primary">Primary</Button>
      <Button danger>Ex</Button>
      <Button>Default</Button>
      <Input status="error" placeholder="err" />
      <Input placeholder="ok" />
    </ConfigProvider>
  );

describe("geek/mui themes", () => {
  it("useGeekTheme отдаёт тему, classNames-колбэки кнопок срабатывают", () => {
    const { result } = renderHook(() => useGeekTheme(false), {
      wrapper: Providers,
    });
    expect(result.current.theme).toBeTruthy();
    const { unmount } = renderWithTheme(result.current.theme as never);
    unmount();
  });

  it("useGeekTheme в тёмном варианте", () => {
    const { result } = renderHook(() => useGeekTheme(true), {
      wrapper: Providers,
    });
    expect(result.current.theme).toBeTruthy();
  });

  it("useMuiTheme отдаёт тему, classNames кнопок и инпутов срабатывают", () => {
    const { result } = renderHook(() => useMuiTheme(false), {
      wrapper: Providers,
    });
    expect(result.current.theme).toBeTruthy();
    const { unmount } = renderWithTheme(result.current.theme as never);
    unmount();
  });

  it("useMuiTheme в тёмном варианте", () => {
    const { result } = renderHook(() => useMuiTheme(true), {
      wrapper: Providers,
    });
    expect(result.current.theme).toBeTruthy();
    const { unmount } = renderWithTheme(result.current.theme as never);
    unmount();
  });
});
