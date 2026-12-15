import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import { renderWithProviders } from "@/tests/renderWithProviders";

import RandomMemeTypesList from "./RandomMemeTypesList";

const type = {
  id: 1,
  name: "Котики",
  folderPath: "/memes/cats",
  count: 3,
} as never;

const baseProps = () => ({
  memeTypes: [type],
  isLoading: false,
  error: "",
  onRefresh: vi.fn(),
  onViewDetails: vi.fn(),
  onEdit: vi.fn(),
  onDelete: vi.fn(),
  onCreate: vi.fn(),
});

describe("RandomMemeTypesList", () => {
  it("loading без типов показывает спиннер", () => {
    renderWithProviders(
      <RandomMemeTypesList {...baseProps()} memeTypes={[]} isLoading />
    );
    expect(screen.getByText("Загрузка типов мемов...")).toBeTruthy();
  });

  it("ошибка показывает Alert, пустой список — empty-state", () => {
    const { rerender } = render(
      <RandomMemeTypesList {...baseProps()} memeTypes={[]} error="boom" />
    );
    expect(screen.getByText("Ошибка загрузки")).toBeTruthy();
    expect(screen.getByText("boom")).toBeTruthy();
    expect(screen.getByText("Типы мемов не найдены")).toBeTruthy();

    rerender(<RandomMemeTypesList {...baseProps()} memeTypes={[]} />);
    expect(screen.queryByText("Ошибка загрузки")).toBeNull();
  });

  it("клик по карточке и кнопкам зовёт callbacks; Обновить/Добавить", () => {
    const props = baseProps();
    renderWithProviders(<RandomMemeTypesList {...props} />);
    expect(screen.getByText("Котики")).toBeTruthy();

    fireEvent.click(screen.getByText("Котики"));
    expect(props.onViewDetails).toHaveBeenCalledWith(type);

    fireEvent.click(screen.getByTitle("Просмотр"));
    expect(props.onViewDetails).toHaveBeenCalledTimes(2);

    fireEvent.click(screen.getByTitle("Редактировать"));
    expect(props.onEdit).toHaveBeenCalledWith(type);

    fireEvent.click(screen.getByTitle("Удалить"));
    expect(props.onDelete).toHaveBeenCalledWith(type);

    fireEvent.click(screen.getByRole("button", { name: /Обновить/ }));
    expect(props.onRefresh).toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: /Добавить тип/ }));
    expect(props.onCreate).toHaveBeenCalled();
  });
});
