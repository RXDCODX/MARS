import { fireEvent, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import { useWaifuRollStore } from "../store/useWaifuRollStore";
import WaifuForm from "./WaifuForm";

describe("WaifuForm", () => {
  beforeEach(() => {
    useWaifuRollStore.setState({
      showForm: false,
      audios: [{ id: "a1", name: "theme", fileExtension: "mp3" } as never],
    });
  });

  it("не рендерится при закрытой форме", () => {
    renderWithProviders(<WaifuForm />);
    expect(screen.queryByPlaceholderText("Имя персонажа")).toBeNull();
  });

  it("рендерит поля и обновляет значения формы", () => {
    useWaifuRollStore.setState({ showForm: true });
    renderWithProviders(<WaifuForm />);
    const nameInput = screen.getByPlaceholderText("Имя персонажа");
    fireEvent.change(nameInput, { target: { value: "Rem" } });
    expect(useWaifuRollStore.getState().waifuFormValues.name).toBe("Rem");

    const animeInput = screen.getByPlaceholderText("Название аниме");
    fireEvent.change(animeInput, { target: { value: "Re:Zero" } });
    expect(useWaifuRollStore.getState().waifuFormValues.anime).toBe("Re:Zero");
  });

  it("отмена закрывает форму", () => {
    useWaifuRollStore.setState({ showForm: true });
    renderWithProviders(<WaifuForm />);
    fireEvent.click(screen.getByRole("button", { name: /отмен/i }));
    expect(useWaifuRollStore.getState().showForm).toBe(false);
  });
});
