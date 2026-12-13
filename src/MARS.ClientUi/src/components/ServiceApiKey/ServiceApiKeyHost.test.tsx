import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import toast from "react-hot-toast";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it } from "vitest";

import { SERVICE_API_KEY_STORAGE_KEY } from "@/shared/api/serviceApiKey";
import { renderWithProviders } from "@/tests/renderWithProviders";

import ServiceApiKeyHost from "./ServiceApiKeyHost";
import { useServiceApiKeyModal } from "./serviceApiKeyModalStore";

const renderHost = (path = "/") =>
  renderWithProviders(
    <MemoryRouter initialEntries={[path]}>
      <ServiceApiKeyHost />
    </MemoryRouter>
  );

describe("ServiceApiKeyHost", () => {
  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    useServiceApiKeyModal.setState({ isOpen: false });
    // react-hot-toast хранит очередь тостов в модуле, поэтому неубранный
    // бесконечный тост предыдущего теста смонтировался бы в этом.
    toast.remove();
  });

  afterEach(() => {
    toast.remove();
  });

  it("prompts on the main page when no key is stored", async () => {
    renderHost("/");

    expect(
      await screen.findByText(/Сервисы приложения требуют ключ доступа/)
    ).toBeTruthy();
  });

  it("does not prompt when the key is already stored", async () => {
    localStorage.setItem(SERVICE_API_KEY_STORAGE_KEY, "secret");

    renderHost("/");

    await waitFor(
      () => {
        expect(
          screen.queryByText(/Сервисы приложения требуют ключ доступа/)
        ).toBeNull();
      },
      { timeout: 3000 }
    );
  });

  it("does not prompt away from the main page", async () => {
    renderHost("/commands");

    await waitFor(() => {
      expect(
        screen.queryByText(/Сервисы приложения требуют ключ доступа/)
      ).toBeNull();
    });
  });

  it("snoozes the prompt until the end of the session", async () => {
    const user = userEvent.setup();
    renderHost("/");

    await user.click(await screen.findByRole("button", { name: "Позже" }));

    expect(sessionStorage.getItem("mars:service-api-key-prompt-snoozed")).toBe(
      "1"
    );
    await waitFor(
      () => {
        expect(
          screen.queryByText(/Сервисы приложения требуют ключ доступа/)
        ).toBeNull();
      },
      { timeout: 3000 }
    );
  });

  it("saves the key from the modal and closes it", async () => {
    const user = userEvent.setup();
    renderHost("/");

    await user.click(
      await screen.findByRole("button", { name: /Указать ключ/ })
    );

    await screen.findByRole("dialog");

    await user.type(
      screen.getByTestId("service-api-key-input"),
      "  secret-key  "
    );
    await user.click(screen.getByRole("button", { name: "Сохранить" }));

    expect(localStorage.getItem(SERVICE_API_KEY_STORAGE_KEY)).toBe(
      "secret-key"
    );
    expect(await screen.findByText("Ключ доступа сохранён")).toBeTruthy();
    expect(useServiceApiKeyModal.getState().isOpen).toBe(false);
  });

  it("rejects an empty key and keeps the modal open", async () => {
    useServiceApiKeyModal.setState({ isOpen: true });
    const user = userEvent.setup();

    renderHost("/commands");

    await user.click(await screen.findByRole("button", { name: "Сохранить" }));

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "Введите ключ доступа."
    );
    expect(localStorage.getItem(SERVICE_API_KEY_STORAGE_KEY)).toBeNull();
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("removes a stored key", async () => {
    localStorage.setItem(SERVICE_API_KEY_STORAGE_KEY, "secret");
    useServiceApiKeyModal.setState({ isOpen: true });
    const user = userEvent.setup();

    renderHost("/commands");

    await user.click(
      await screen.findByRole("button", { name: "Удалить ключ" })
    );

    expect(localStorage.getItem(SERVICE_API_KEY_STORAGE_KEY)).toBeNull();
    expect(await screen.findByText("Ключ доступа удалён")).toBeTruthy();
  });
});
