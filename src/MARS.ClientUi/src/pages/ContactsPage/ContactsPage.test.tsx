import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { Providers } from "@/tests/renderWithProviders";

import ContactsPage from "./ContactsPage";

const renderPage = () =>
  render(
    <Providers>
      <ContactsPage />
    </Providers>
  );

describe("ContactsPage", () => {
  it("renders labelled contact form controls", () => {
    renderPage();

    expect(screen.getByLabelText("Имя *")).toBeTruthy();
    expect(screen.getByLabelText("Email *")).toBeTruthy();
    expect(screen.getByLabelText("Тема *")).toBeTruthy();
    expect(screen.getByLabelText("Сообщение *")).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Отправить сообщение" })
    ).toBeTruthy();
  });

  it("exposes a polite live region for the submit status", () => {
    const { container } = renderPage();

    const liveRegion = container.querySelector('[aria-live="polite"]');
    expect(liveRegion).not.toBeNull();
    expect(
      screen.getByRole("button", { name: "Отправить сообщение" })
    ).toBeTruthy();
  });

  it("renders all contact channels and FAQ entries", () => {
    renderPage();

    expect(
      screen.getByRole("link", { name: "Email: support@marsclient.com" })
    ).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Discord: MARS Client Community" })
    ).toBeTruthy();

    expect(
      screen.getByRole("heading", { name: "Часто задаваемые вопросы" })
    ).toBeTruthy();

    const faqItems = screen.getAllByRole("listitem");
    expect(faqItems).toHaveLength(4);
    expect(
      screen.getByRole("heading", {
        name: "Как начать использовать MARS Client?",
        level: 3,
      })
    ).toBeTruthy();
  });
});
