import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

const mediaData = vi.hoisted(() => ({
  items: [] as Array<Record<string, unknown>>,
}));

vi.mock("@/shared/api/http-clients/MediaInfoApi", () => ({
  MediaInfoApi: class {
    mediaInfoApiList = async () => ({
      data: { success: true, data: mediaData.items },
    });
    mediaInfoApiDelete = vi.fn();
  },
}));

import { MediaInfoListPage } from "./MediaInfoListPage";

const renderPage = () =>
  render(
    <Providers>
      <MemoryRouter>
        <MediaInfoListPage />
      </MemoryRouter>
    </Providers>
  );

const mediaItem = {
  id: "media-1",
  textInfo: { triggerWord: "!test" },
  fileInfo: {
    type: "Image",
    filePath: "/media/test.png",
    isLocalFile: true,
    fileName: "test.png",
    extension: "png",
    isFileNotConvertable: false,
  },
  positionInfo: {
    isProportion: false,
    isResizeRequires: false,
    height: 100,
    width: 100,
    isRotated: false,
    rotation: 0,
    xCoordinate: 0,
    yCoordinate: 0,
    randomCoordinates: false,
    isVerticallCenter: false,
    isHorizontalCenter: false,
    isUseOriginalWidthAndHeight: false,
  },
  metaInfo: {
    twitchPointsCost: 10,
    twitchGuid: null,
    vip: false,
    displayName: "Тестовое медиа",
    isLooped: false,
    isFreezeRequired: false,
    duration: 0,
    priority: "Normal",
    volume: 100,
    isEnabled: true,
  },
  stylesInfo: { isBorder: false, isShowLetterbox: false },
};

describe("MediaInfoListPage", () => {
  beforeEach(() => {
    mediaData.items = [];
  });

  it("renders the page heading without crashing", async () => {
    renderPage();

    expect(
      await screen.findByRole("heading", {
        name: "Медиа-алерты и кастомные награды",
        level: 1,
      })
    ).toBeTruthy();
    expect(screen.getByTestId("button-create")).toBeTruthy();
  });

  it("renders loaded media rows", async () => {
    mediaData.items = [mediaItem];

    renderPage();

    expect(await screen.findByText("Тестовое медиа")).toBeTruthy();
    expect(screen.getByText("test.png")).toBeTruthy();
    expect(screen.getByTestId("cell-title-media-1")).toBeTruthy();
  });
});
