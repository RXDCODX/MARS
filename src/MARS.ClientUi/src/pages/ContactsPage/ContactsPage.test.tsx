import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";

import ContactsPage from "./ContactsPage";

describe("ContactsPage", () => {
  it("renders labelled contact form controls", () => {
    const html = renderToStaticMarkup(createElement(ContactsPage));

    expect(html).toContain('for="contact-name"');
    expect(html).toContain('for="contact-email"');
    expect(html).toContain('for="contact-subject"');
    expect(html).toContain('for="contact-message"');
    expect(html).toContain('type="email"');
  });

  it("exposes a polite live region for the submit status", () => {
    const html = renderToStaticMarkup(createElement(ContactsPage));

    expect(html).toContain('aria-live="polite"');
    expect(html).toContain("Отправить сообщение");
  });

  it("renders all contact channels and FAQ entries", () => {
    const html = renderToStaticMarkup(createElement(ContactsPage));

    expect(html).toContain("support@marsclient.com");
    expect(html).toContain("Часто задаваемые вопросы");

    const faqCount = (html.match(/<li class="rounded-\[15px\]/g) ?? []).length;
    expect(faqCount).toBe(4);
  });
});
