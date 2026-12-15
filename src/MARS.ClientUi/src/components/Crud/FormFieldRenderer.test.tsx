import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";

import type { FormField, FormSchema } from "./types";
import FormFieldRenderer from "./FormFieldRenderer";

type Row = {
  title: string;
  note: string;
  count: number;
  when: string;
  active: boolean;
  kind: string;
  kindAsync: string;
  volume: number;
  upload: File | null;
  uploads: FileList | null;
  secret: string;
};

const fields: Array<FormField<Row>> = [
  {
    name: "title",
    label: "Название",
    type: "text",
    required: true,
    placeholder: "Введите название",
    helpText: "Подсказка",
  },
  { name: "note", label: "Заметка", type: "textarea" },
  { name: "count", label: "Количество", type: "number", min: 0, max: 10 },
  { name: "when", label: "Дата", type: "date" },
  { name: "active", label: "Активно", type: "boolean" },
  {
    name: "kind",
    label: "Вид",
    type: "select",
    options: [
      { label: "Первый", value: 1 },
      { label: "Второй", value: "two" },
    ],
  },
  {
    name: "kindAsync",
    label: "Вид асинхронный",
    type: "select",
    options: async () => [{ label: "Асинхронный вариант", value: "async-1" }],
  },
  { name: "volume", label: "Громкость", type: "slider", min: 0, max: 100 },
  { name: "upload", label: "Файл", type: "file", accept: ".png" },
  { name: "uploads", label: "Файлы", type: "file", multiple: true },
  { name: "secret", label: "Скрытое", type: "text", hidden: true },
];

const schema: FormSchema<Row> = { fields };

const values: Record<string, unknown> = {
  title: "Привет",
  note: "Текст",
  count: 3,
  when: "2026-01-02",
  active: true,
  kind: "two",
  kindAsync: "async-1",
  volume: 40,
};

function setup(
  overrides: Partial<React.ComponentProps<typeof FormFieldRenderer<Row>>> = {}
) {
  const onChange = vi.fn();
  const utils = render(
    <FormFieldRenderer<Row>
      schema={schema}
      values={values}
      onChange={onChange}
      errors={{ title: "Обязательное поле" }}
      {...overrides}
    />
  );
  return { onChange, ...utils };
}

describe("FormFieldRenderer", () => {
  it("рендерит все типы полей, ошибку, подсказку и обязательность", async () => {
    setup();

    expect(screen.getByLabelText(/Название/)).toHaveValue("Привет");
    expect(screen.getByLabelText("Заметка")).toHaveValue("Текст");
    expect(screen.getByLabelText("Количество")).toHaveValue(3);
    expect(screen.getByLabelText("Дата")).toHaveValue("2026-01-02");
    expect(screen.getByLabelText("Активно")).toBeChecked();
    expect((screen.getByLabelText("Громкость") as HTMLInputElement).value).toBe(
      "40"
    );
    expect(screen.getByText("Обязательное поле")).toBeTruthy();
    expect(screen.getByText("Подсказка")).toBeTruthy();
    expect(screen.getByText(/Название/)).toBeTruthy();
    // Скрытое поле: лейбл есть, инпута нет.
    expect(screen.queryByLabelText("Скрытое")).toBeNull();

    // Асинхронные опции подгружаются в select.
    const asyncSelect =
      screen.getByLabelText<HTMLSelectElement>("Вид асинхронный");
    await waitFor(() => {
      expect(asyncSelect.querySelectorAll("option")).toHaveLength(2);
    });
    expect(asyncSelect.options[1].textContent).toBe("Асинхронный вариант");
  });

  it("передаёт onChange: текст, число числом, boolean, select, slider", () => {
    const { onChange } = setup();

    fireEvent.change(screen.getByLabelText(/Название/), {
      target: { value: "Новое" },
    });
    expect(onChange).toHaveBeenCalledWith("title", "Новое");

    fireEvent.change(screen.getByLabelText("Количество"), {
      target: { value: "7" },
    });
    expect(onChange).toHaveBeenCalledWith("count", 7);

    fireEvent.click(screen.getByLabelText("Активно"));
    expect(onChange).toHaveBeenCalledWith("active", false);

    fireEvent.change(screen.getByLabelText("Вид"), {
      target: { value: "1" },
    });
    expect(onChange).toHaveBeenCalledWith("kind", "1");

    fireEvent.change(screen.getByLabelText("Громкость"), {
      target: { value: "55" },
    });
    expect(onChange).toHaveBeenCalledWith("volume", 55);
  });

  it("передаёт выбранный файл (один и несколько)", () => {
    const { onChange } = setup();
    const file = new File(["x"], "pic.png", { type: "image/png" });

    fireEvent.change(screen.getByLabelText("Файл"), {
      target: { files: [file] },
    });
    expect(onChange).toHaveBeenCalledWith("upload", file);

    fireEvent.change(screen.getByLabelText("Файлы"), {
      target: { files: [file] },
    });
    const [, passed] = onChange.mock.calls.at(-1) ?? [];
    // В браузере это FileList, в jsdom fireEvent кладёт массив файлов.
    expect(Array.from(passed as ArrayLike<File>)).toEqual([file]);
  });

  it("readOnly отключает поля", () => {
    setup({ readOnly: true });

    expect(screen.getByLabelText(/Название/)).toBeDisabled();
    expect(screen.getByLabelText("Активно")).toBeDisabled();
    expect(screen.getByLabelText("Громкость")).toBeDisabled();
  });

  it("не падает, если асинхронные опции отклоняются", async () => {
    const onChange = vi.fn();
    const badSchema: FormSchema<Row> = {
      fields: [
        {
          name: "kindAsync",
          label: "Битый select",
          type: "select",
          options: async () => {
            throw new Error("network");
          },
        },
      ],
    };
    render(
      <FormFieldRenderer<Row>
        schema={badSchema}
        values={{}}
        onChange={onChange}
      />
    );

    expect(await screen.findByLabelText("Битый select")).toBeTruthy();
    expect(
      screen.getByLabelText<HTMLSelectElement>("Битый select").options
    ).toHaveLength(1);
  });
});
