import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import { useWaifuRollStore } from "../store/useWaifuRollStore";
import HusbandForm from "./HusbandForm";

const actions = {
  setHusbandFormValues: vi.fn(),
  submitHusband: vi.fn(
    async (): Promise<{ success: boolean; message: string } | null> => ({
      success: true,
      message: "Муж сохранён",
    })
  ),
  cancelForm: vi.fn(),
};

function seed(overrides: Record<string, unknown> = {}) {
  useWaifuRollStore.setState({
    showForm: true,
    isSubmitting: false,
    husbandFormValues: {
      waifuBrideId: "111",
      waifuRollId: "222",
      isPrivated: false,
      whenPrivated: "",
      lastWeddingCongratulatedMonths: 3,
    },
    ...actions,
    ...overrides,
  } as never);
}

const renderForm = () =>
  render(
    <Providers>
      <HusbandForm />
    </Providers>
  );

describe("HusbandForm", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    actions.submitHusband.mockResolvedValue({
      success: true,
      message: "Муж сохранён",
    });
    seed();
  });

  it("не рендерится при showForm=false", () => {
    seed({ showForm: false });
    renderForm();

    expect(screen.queryByTestId("husband-form")).toBeNull();
  });

  it("рендерит форму с текущими значениями стора", () => {
    renderForm();

    expect(screen.getByTestId("husband-form-overlay")).toBeTruthy();
    expect(screen.getByText("Редактировать мужа")).toBeTruthy();
    expect(screen.getByTestId("input-waifu-bride-id")).toHaveValue("111");
    expect(screen.getByTestId("input-waifu-roll-id")).toHaveValue("222");
    // antd InputNumber вешает data-testid на обёртку, значение — во вложенном input.
    const monthsWrapper = screen.getByTestId("input-last-congratulated");
    const monthsInput =
      monthsWrapper.tagName === "INPUT"
        ? (monthsWrapper as HTMLInputElement)
        : monthsWrapper.querySelector<HTMLInputElement>("input");
    expect(monthsInput?.value).toBe("3");
  });

  it("изменение текстовых полей передаёт новый объект в стор", () => {
    renderForm();

    fireEvent.change(screen.getByTestId("input-waifu-bride-id"), {
      target: { value: "999" },
    });

    expect(actions.setHusbandFormValues).toHaveBeenCalledWith(
      expect.objectContaining({ waifuBrideId: "999", waifuRollId: "222" })
    );
  });

  it("Сохранить вызывает submitHusband из стора", async () => {
    renderForm();

    fireEvent.click(screen.getByTestId("button-save"));

    await waitFor(() => {
      expect(actions.submitHusband).toHaveBeenCalledTimes(1);
    });
  });

  it("Отмена вызывает cancelForm стора", () => {
    renderForm();

    fireEvent.click(screen.getByTestId("button-cancel"));

    expect(actions.cancelForm).toHaveBeenCalledTimes(1);
  });

  it("при isSubmitting кнопка сохранения в состоянии загрузки", () => {
    seed({ isSubmitting: true });
    renderForm();

    expect(screen.getByTestId("button-save")).toBeTruthy();
    expect(screen.getByTestId("button-save").className).toContain(
      "ant-btn-loading"
    );
  });
});
