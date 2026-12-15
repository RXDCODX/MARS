import { describe, expect, it } from "vitest";

import { addMimeTypesToImgTags, MIME_Types } from "./MIME_types";

describe("addMimeTypesToImgTags", () => {
  it("добавляет type по известному расширению", () => {
    expect(addMimeTypesToImgTags('<img src="a.png" alt="x">')).toContain(
      'type="image/png"'
    );
    expect(addMimeTypesToImgTags("<img class=\"e\" src='b.JPG'>")).toContain(
      "image/jpeg"
    );
  });

  it("неизвестное расширение — octet-stream, query/hash отрезаются", () => {
    expect(addMimeTypesToImgTags('<img src="a.zzz?v=1">')).toContain(
      "application/octet-stream"
    );
    expect(addMimeTypesToImgTags('<img src="a.webp#frag">')).toContain(
      "image/webp"
    );
  });

  it("существующий type не перезаписывается", () => {
    const html = '<img src="a.png" type="image/custom">';
    expect(addMimeTypesToImgTags(html)).toBe(html);
  });

  it("без img — без изменений; MIME_Types содержит ключевые записи", () => {
    expect(addMimeTypesToImgTags("<p>hi</p>")).toBe("<p>hi</p>");
    expect(MIME_Types.png).toBe("image/png");
    expect(MIME_Types.mp4).toBe("video/mp4");
  });
});
