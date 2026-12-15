import { fireEvent, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { useWaifuRollStore } from "../store/useWaifuRollStore";
import DeleteConfirmModal from "./DeleteConfirmModal";
import UnmergeConfirmModal from "./UnmergeConfirmModal";

describe("DeleteConfirmModal", () => {
  beforeEach(() => {
    useWaifuRollStore.setState({
      confirmDeleteId: undefined,
      confirmUnmergeId: undefined,
      mode: "waifu",
      isDeleting: false,
      waifus: [{ shikiId: "s1", name: "Rem" } as never],
      husbands: [{ twitchId: "t1" } as never],
      deleteWaifu: vi.fn().mockResolvedValue({ success: true }) as never,
      deleteHusband: vi.fn().mockResolvedValue({ success: true }) as never,
      cancelDelete: vi.fn() as never,
      unmergeHusband: vi
        .fn()
        .mockResolvedValue({ success: true, message: "Разведены" }) as never,
      cancelUnmerge: vi.fn() as never,
    });
  });

  it("не рендерится без confirmDeleteId", () => {
    renderWithProviders(<DeleteConfirmModal />);
    expect(screen.queryByTestId("modal-confirm-delete")).toBeNull();
  });

  it("вайфу: показывает имя и удаляет через deleteWaifu", async () => {
    useWaifuRollStore.setState({ confirmDeleteId: "s1" });
    renderWithProviders(<DeleteConfirmModal />);
    expect(screen.getByText("Rem")).toBeTruthy();

    fireEvent.click(screen.getByTestId("button-confirm-delete"));
    await waitFor(() =>
      expect(useWaifuRollStore.getState().deleteWaifu).toHaveBeenCalledWith(
        "s1"
      )
    );
  });

  it("муж: показывает twitchId и удаляет через deleteHusband, отмена зовёт cancelDelete", async () => {
    useWaifuRollStore.setState({ confirmDeleteId: "t1", mode: "husband" });
    renderWithProviders(<DeleteConfirmModal />);
    expect(screen.getByText("t1")).toBeTruthy();

    fireEvent.click(screen.getByTestId("button-cancel-delete"));
    expect(useWaifuRollStore.getState().cancelDelete).toHaveBeenCalled();

    fireEvent.click(screen.getByTestId("button-confirm-delete"));
    await waitFor(() =>
      expect(useWaifuRollStore.getState().deleteHusband).toHaveBeenCalledWith(
        "t1"
      )
    );
  });

  it("неизвестный id показывает сам id", () => {
    useWaifuRollStore.setState({ confirmDeleteId: "missing" });
    renderWithProviders(<DeleteConfirmModal />);
    expect(screen.getByText("missing")).toBeTruthy();
  });
});

describe("UnmergeConfirmModal", () => {
  beforeEach(() => {
    useWaifuRollStore.setState({
      confirmUnmergeId: undefined,
      husbands: [{ twitchId: "t1", waifuBrideId: "s1" } as never],
      waifus: [{ shikiId: "s1", name: "Rem" } as never],
      unmergeHusband: vi
        .fn()
        .mockResolvedValue({ success: true, message: "Разведены" }) as never,
      cancelUnmerge: vi.fn() as never,
    });
  });

  it("не рендерится без confirmUnmergeId", () => {
    renderWithProviders(<UnmergeConfirmModal />);
    expect(screen.queryByTestId("modal-confirm-unmerge")).toBeNull();
  });

  it("показывает пару и разводит по подтверждению", async () => {
    useWaifuRollStore.setState({ confirmUnmergeId: "t1" });
    renderWithProviders(<UnmergeConfirmModal />);
    expect(screen.getByText("t1")).toBeTruthy();
    expect(screen.getByText("Rem")).toBeTruthy();

    fireEvent.click(screen.getByTestId("button-confirm-unmerge"));
    await waitFor(() =>
      expect(useWaifuRollStore.getState().unmergeHusband).toHaveBeenCalledWith(
        "t1"
      )
    );
  });

  it("отмена зовёт cancelUnmerge, неизвестный муж показывает fallback", () => {
    useWaifuRollStore.setState({ confirmUnmergeId: "ghost" });
    renderWithProviders(<UnmergeConfirmModal />);
    expect(screen.getByText("ghost")).toBeTruthy();
    expect(screen.getByText("вайфу")).toBeTruthy();

    fireEvent.click(screen.getByTestId("button-cancel-unmerge"));
    expect(useWaifuRollStore.getState().cancelUnmerge).toHaveBeenCalled();
  });
});
