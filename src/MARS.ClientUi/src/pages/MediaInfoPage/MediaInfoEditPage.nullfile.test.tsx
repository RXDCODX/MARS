/* eslint-disable unicorn/no-null -- data из API приходит как null */
import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { MemoryRouter, Route, Routes } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import { createDefaultMediaInfo } from "./mediaInfoPageHelpers";

const api = vi.hoisted(() => ({
  detail: vi.fn(),
  update: vi.fn(),
  remove: vi.fn(),
}));

vi.mock("@/shared/api/http-clients/MediaInfoApi", () => ({
  MediaInfoApi: class {
    mediaInfoApiDetail = api.detail;
    mediaInfoApiUpdate = api.update;
    mediaInfoApiDelete = api.remove;
  },
}));

// Форма подменяется захватом пропсов: настоящая форма не зовёт
// onFileSelected(null) (гард `if (file)`), поэтому null-ветка страницы
// достижима только через сам колбэк.
let capturedOnFileSelected: ((file: File | null) => void) | null = null;
let capturedPreviewUrl: string | null = null;

vi.mock("./MediaInfoFormSections", () => ({
  MediaInfoFormSections: (properties: {
    onFileSelected: (file: File | null) => void;
    previewUrl: string | null;
  }) => {
    capturedOnFileSelected = properties.onFileSelected;
    capturedPreviewUrl = properties.previewUrl;
    return <div data-testid="form-sections-stub">form</div>;
  },
}));

import { MediaInfoEditPage } from "./MediaInfoEditPage";

const stored = createDefaultMediaInfo({ id: "media-1" });

const renderPage = () =>
  render(
    <Providers>
      <MemoryRouter initialEntries={["/media-info/edit/media-1"]}>
        <Routes>
          <Route path="/media-info/edit/:id" element={<MediaInfoEditPage />} />
        </Routes>
      </MemoryRouter>
    </Providers>
  );

describe("MediaInfoEditPage handleFileSelected(null)", () => {
  beforeEach(() => {
    capturedOnFileSelected = null;
    api.detail.mockReset();
    api.detail.mockResolvedValue({ data: { success: true, data: stored } });
    api.update.mockReset();
    api.update.mockResolvedValue({
      data: { success: true, result: stored },
    });
    vi.stubGlobal("URL", {
      ...URL,
      createObjectURL: vi.fn(() => "blob:chosen"),
      revokeObjectURL: vi.fn(),
    });
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it("выбор файла создаёт preview, null — revoke и null preview", async () => {
    renderPage();
    await screen.findByTestId("form-sections-stub");
    await waitFor(() => expect(capturedOnFileSelected).toBeTruthy());

    fireEvent.click(
      // триггер через захваченный колбэк напрямую (см. комментарий выше)
      document.body
    );
    capturedOnFileSelected!(new File(["x"], "a.png", { type: "image/png" }));
    await waitFor(() => {
      expect(capturedPreviewUrl).toBe("blob:chosen");
    });

    capturedOnFileSelected!(null);
    await waitFor(() => {
      expect(capturedPreviewUrl).toBeNull();
    });
    expect(URL.revokeObjectURL).toHaveBeenCalledWith("blob:chosen");
  });
});
