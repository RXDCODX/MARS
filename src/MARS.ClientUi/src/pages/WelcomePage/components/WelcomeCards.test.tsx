import { fireEvent, render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { describe, expect, it, vi } from "vitest";

import ActivityPreviewCard from "./ActivityPreviewCard";
import MetricModal from "./MetricModal";
import RandomMemCard from "./RandomMemCard";
import StatCard from "./StatCard";
import WeddingAnniversaryCard from "./WeddingAnniversaryCard";

describe("StatCard", () => {
  it("рендерит значение и прогресс, клик и Enter зовут onClick", () => {
    const onClick = vi.fn();
    render(
      <StatCard
        title="CPU"
        value="42%"
        subtitle="load"
        icon="cpu"
        progress={42}
        dataTestId="stat-cpu"
        onClick={onClick}
      />
    );
    expect(screen.getByTestId("stat-cpu")).toBeTruthy();
    fireEvent.click(screen.getByTestId("stat-cpu"));
    fireEvent.keyDown(screen.getByTestId("stat-cpu"), { key: "Enter" });
    expect(onClick).toHaveBeenCalledTimes(2);
  });

  it("без onClick и без прогресса — неинтерактивная карточка", () => {
    render(
      <StatCard
        title="Mem"
        value="1 GB"
        subtitle="used"
        icon="mem"
        dataTestId="stat-mem"
      />
    );
    const card = screen.getByTestId("stat-mem");
    expect(card.getAttribute("role")).toBeNull();
    expect(screen.getByText("Mem")).toBeTruthy();
  });
});

describe("WeddingAnniversaryCard", () => {
  it("показывает пользователя, имя и отформатированную дату", () => {
    render(
      <WeddingAnniversaryCard
        user="pyro"
        name="Rem"
        date="2026-01-02T00:00:00.000Z"
      />
    );
    expect(screen.getByText("@pyro")).toBeTruthy();
    expect(screen.getByText("Rem")).toBeTruthy();
    expect(screen.getByTestId("card-wedding-anniversary")).toBeTruthy();
  });

  it("без данных показывает прочерки", () => {
    render(<WeddingAnniversaryCard />);
    expect(screen.getByText("@—")).toBeTruthy();
  });
});

describe("ActivityPreviewCard", () => {
  const items = [
    {
      service: "MARS.Twitch",
      message: "alert shown",
      level: "information",
      occurredAtUtc: "2026-01-01T00:00:00.000Z",
    },
  ] as never[];

  it("ошибка без данных показывает текст ошибки", () => {
    render(
      <MemoryRouter>
        <ActivityPreviewCard items={[]} error="кеш недоступен" />
      </MemoryRouter>
    );
    expect(screen.getByText("кеш недоступен")).toBeTruthy();
  });

  it("показывает счётчик, последнее событие, stale-плашку и открывает модалку", async () => {
    render(
      <MemoryRouter>
        <ActivityPreviewCard items={items} stale />
      </MemoryRouter>
    );
    expect(screen.getByText("MARS.Twitch: alert shown")).toBeTruthy();
    expect(screen.getByText(/Данные из кеша/)).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Последние 10" }));
    expect((await screen.findAllByText("alert shown")).length).toBeGreaterThan(
      0
    );
  });

  it("модалка закрывается по Close (onCancel)", async () => {
    render(
      <MemoryRouter>
        <ActivityPreviewCard items={items} />
      </MemoryRouter>
    );
    fireEvent.click(screen.getByRole("button", { name: "Последние 10" }));
    expect((await screen.findAllByText("alert shown")).length).toBeGreaterThan(
      0
    );
    fireEvent.click(screen.getByRole("button", { name: "Close" }));
    expect(screen.queryByText("alert shown")).toBeNull();
  });

  it("loading показывает многоточие и отключает кнопку", () => {
    render(
      <MemoryRouter>
        <ActivityPreviewCard items={[]} loading />
      </MemoryRouter>
    );
    expect(screen.getByText("Событий пока нет")).toBeTruthy();
    expect(
      (
        screen.getByRole("button", {
          name: "Последние 10",
        }) as HTMLButtonElement
      ).disabled
    ).toBe(true);
  });
});

describe("RandomMemCard", () => {
  it("показывает total и открывает разбивку по типам", async () => {
    render(
      <MemoryRouter>
        <RandomMemCard
          total={7}
          types={[{ id: "1", name: "Memes", count: 7 } as never]}
        />
      </MemoryRouter>
    );
    expect(screen.getByText("7")).toBeTruthy();
    fireEvent.click(screen.getByText("Разбивка по типам"));
    expect(await screen.findByText("Memes")).toBeTruthy();
  });

  it("ошибка заменяет подпись, loading отключает кнопку", () => {
    render(
      <MemoryRouter>
        <RandomMemCard total={0} types={[]} error="нет данных" loading />
      </MemoryRouter>
    );
    expect(screen.getByText("нет данных")).toBeTruthy();
    expect(
      (screen.getByText("Разбивка по типам") as HTMLButtonElement).disabled
    ).toBe(true);
  });

  it("модалка разбивки закрывается по Close (onCancel)", async () => {
    render(
      <MemoryRouter>
        <RandomMemCard total={1} types={[]} />
      </MemoryRouter>
    );
    fireEvent.click(screen.getByText("Разбивка по типам"));
    expect(await screen.findByText("Типы не настроены")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Close" }));
    expect(screen.queryByText("Типы не настроены")).toBeNull();
  });
});

describe("MetricModal", () => {
  const services = [
    {
      name: "svc-a",
      displayName: "Сервис A",
      status: "running",
      cpuPercent: 42.5,
      memoryBytes: 2048,
      gcHeapBytes: 1024,
      threadsCount: 12,
      uptimeSeconds: 3665,
    },
    {
      name: "svc-b",
      displayName: "",
      status: "error",
      cpuPercent: null,
      memoryBytes: null,
      gcHeapBytes: null,
      threadsCount: null,
      uptimeSeconds: null,
    },
    {
      name: "svc-c",
      displayName: "Сервис C",
      status: "starting",
      cpuPercent: 0,
      memoryBytes: 0,
      gcHeapBytes: 0,
      threadsCount: 0,
      uptimeSeconds: 0,
    },
    {
      name: "svc-d",
      displayName: "Сервис D",
      status: "online",
      cpuPercent: 99.9,
      memoryBytes: 1048576,
      gcHeapBytes: 2048,
      threadsCount: 3,
      uptimeSeconds: 65,
    },
    {
      name: "svc-e",
      displayName: "Сервис E",
      status: "stopped",
      cpuPercent: 1,
      memoryBytes: 1,
      gcHeapBytes: 1,
      threadsCount: 1,
      uptimeSeconds: 5,
    },
    {
      name: "svc-f",
      displayName: "Сервис F",
      status: "weird-status",
      cpuPercent: 2,
      memoryBytes: 2,
      gcHeapBytes: 2,
      threadsCount: 2,
      uptimeSeconds: 9,
    },
  ] as never[];

  it("рендерит таблицу сервисов по всем статусам и закрывается по Close", async () => {
    const onClose = vi.fn();
    render(
      <MetricModal
        open
        title="CPU"
        services={services}
        generatedAtUtc="2026-01-01T00:00:00.000Z"
        onClose={onClose}
      />
    );
    expect(await screen.findByText("Сервис A")).toBeTruthy();
    expect(screen.getByText("Работает")).toBeTruthy();
    expect(screen.getByText("Ошибка")).toBeTruthy();
    expect(screen.getByText("Запуск")).toBeTruthy();
    expect(screen.getByText("Онлайн")).toBeTruthy();
    expect(screen.getByText("Остановлен")).toBeTruthy();
    expect(screen.getByText("weird-status")).toBeTruthy();
    expect(screen.getByText("42.5%")).toBeTruthy();
    expect(screen.getAllByText("—").length).toBeGreaterThan(0);

    fireEvent.click(screen.getByRole("button", { name: "Close" }));
    expect(onClose).toHaveBeenCalled();
  });

  it("без generatedAt показывает «обновляются автоматически»", async () => {
    render(<MetricModal open title="RAM" services={[]} onClose={vi.fn()} />);
    expect(
      await screen.findByText("Данные обновляются автоматически")
    ).toBeTruthy();
  });
});
