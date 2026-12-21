import { runInNewContext } from "node:vm";

import { describe, expect, it, vi } from "vitest";

import type { MediaCookieProvider } from "@/shared/api/manual/youtubeCookies";

import { MEDIA_COOKIE_CONSOLE_SCRIPTS } from "./mediaCookieConsoleScripts";

interface RunOptions {
  provider: MediaCookieProvider;
  hostname: string;
  cookie: string;
  protocol?: string;
}

const runConsoleScript = ({
  provider,
  hostname,
  cookie,
  protocol = "https:",
}: RunOptions) => {
  const copied: string[] = [];
  const errors: string[] = [];
  const logs: string[] = [];
  const link = {
    href: "",
    download: "",
    click: vi.fn(),
    remove: vi.fn(),
  };
  const appended: unknown[] = [];
  const createObjectURL = vi.fn(() => "blob:mock");
  const revokeObjectURL = vi.fn();
  const writeText = vi.fn(async (value: string) => {
    copied.push(value);
  });

  class FakeBlob {
    constructor(public readonly parts: string[]) {}
  }

  runInNewContext(MEDIA_COOKIE_CONSOLE_SCRIPTS[provider].code, {
    location: { hostname, protocol },
    document: {
      cookie,
      createElement: vi.fn(() => link),
      body: {
        appendChild: vi.fn((element: unknown) => {
          appended.push(element);
        }),
      },
    },
    navigator: { clipboard: { writeText } },
    Blob: FakeBlob,
    URL: { createObjectURL, revokeObjectURL },
    console: {
      log: (value: string) => logs.push(value),
      error: (value: string) => errors.push(value),
    },
    setTimeout: (callback: () => void) => {
      callback();
      return 0;
    },
  });

  return {
    appended,
    copied,
    createObjectURL,
    errors,
    link,
    logs,
    revokeObjectURL,
    writeText,
  };
};

const cookieLines = (text: string): string[] => {
  const lines = text.trimEnd().split("\n");

  expect(lines[0]).toBe("# Netscape HTTP Cookie File");

  return lines.slice(1);
};

describe("mediaCookieConsoleScripts", () => {
  it("YouTube: собирает document.cookie в Netscape-формат для .youtube.com", () => {
    const result = runConsoleScript({
      provider: "youtube",
      hostname: "www.youtube.com",
      cookie: "SID=abc; HSID=def=ghi; malformed; =empty; __Secure-1PSID=xyz",
    });

    expect(result.errors).toEqual([]);
    expect(result.writeText).toHaveBeenCalledTimes(1);

    const lines = cookieLines(result.copied[0]);

    expect(lines).toEqual([
      ".youtube.com\tTRUE\t/\tTRUE\t0\tSID\tabc",
      ".youtube.com\tTRUE\t/\tTRUE\t0\tHSID\tdef=ghi",
      ".youtube.com\tTRUE\t/\tTRUE\t0\t__Secure-1PSID\txyz",
    ]);

    for (const line of lines) {
      expect(line.split("\t")).toHaveLength(7);
    }

    expect(result.link.download).toBe("cookies-youtube.txt");
    expect(result.link.href).toBe("blob:mock");
    expect(result.createObjectURL).toHaveBeenCalledTimes(1);
    expect(result.link.click).toHaveBeenCalledTimes(1);
    expect(result.appended).toEqual([result.link]);
    expect(result.revokeObjectURL).toHaveBeenCalledWith("blob:mock");
  });

  it("Яндекс.Музыка: использует .yandex.ru и своё имя файла", () => {
    const result = runConsoleScript({
      provider: "yandex-music",
      hostname: "music.yandex.ru",
      cookie: "Session_id=s1; yandexuid=u1; Session_id=s2",
    });

    expect(result.errors).toEqual([]);
    expect(cookieLines(result.copied[0])).toEqual([
      ".yandex.ru\tTRUE\t/\tTRUE\t0\tSession_id\ts2",
      ".yandex.ru\tTRUE\t/\tTRUE\t0\tyandexuid\tu1",
    ]);
    expect(result.link.download).toBe("cookies-yandex-music.txt");
  });

  it("Яндекс.Музыка: поддерживает зеркала из allowlist сервера", () => {
    const result = runConsoleScript({
      provider: "yandex-music",
      hostname: "music.yandex.com",
      cookie: "Session_id=s1",
    });

    expect(cookieLines(result.copied[0])[0]).toContain(".yandex.com\t");
  });

  it("пропускает cookies с управляющими символами и ставит secure по протоколу", () => {
    const result = runConsoleScript({
      provider: "youtube",
      hostname: "youtube.com",
      cookie: "A=1; BAD=\u0001; OK=2",
      protocol: "http:",
    });

    expect(result.copied[0]).toContain(".youtube.com\tTRUE\t/\tFALSE\t0\tA\t1");
    expect(result.copied[0]).toContain(
      ".youtube.com\tTRUE\t/\tFALSE\t0\tOK\t2"
    );
    expect(result.copied[0]).not.toContain("BAD");
  });

  it("не запускается на чужом домене и сообщает, где его открыть", () => {
    const result = runConsoleScript({
      provider: "youtube",
      hostname: "example.com",
      cookie: "SID=abc",
    });

    expect(result.errors[0]).toContain("https://www.youtube.com");
    expect(result.writeText).not.toHaveBeenCalled();
    expect(result.link.click).not.toHaveBeenCalled();
  });

  it("не создаёт файл, если document.cookie пуст", () => {
    const result = runConsoleScript({
      provider: "yandex-music",
      hostname: "music.yandex.ru",
      cookie: "",
    });

    expect(result.errors[0]).toContain("нет доступных cookies");
    expect(result.writeText).not.toHaveBeenCalled();
    expect(result.link.click).not.toHaveBeenCalled();
  });
});
