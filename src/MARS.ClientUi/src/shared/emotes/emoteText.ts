export interface EmoteCatalogItem {
  provider: string;
  scope: string;
  emoteId: string;
  name: string;
  flags?: number;
  animated?: boolean;
  zeroWidth?: boolean;
  width?: number | null;
  height?: number | null;
  imageUrl: string;
}

export interface ResolvedEmote {
  provider: string;
  scope: string;
  emoteId: string;
  name: string;
  flags: number;
  animated: boolean;
  zeroWidth: boolean;
  width: number | null;
  height: number | null;
  imageUrl: string;
}

export type EmoteMap = ReadonlyMap<string, ResolvedEmote>;

export type EmoteTextSegment =
  | { type: "text"; content: string }
  | { type: "emote"; emote: ResolvedEmote };

const PROVIDER_PRIORITY: Record<string, number> = {
  "7tv": 4,
  bttv: 3,
  ffz: 2,
  twitch: 1,
};

function providerPriority(provider: string): number {
  return PROVIDER_PRIORITY[provider.toLowerCase()] ?? 0;
}

function normalizeImageUrl(
  imageUrl: string,
  apiBaseUrl: string
): string | null {
  const base = apiBaseUrl.replace(/\/$/, "");

  if (imageUrl.startsWith("/")) {
    return `${base}${imageUrl}`;
  }

  if (base && imageUrl.startsWith(`${base}/`)) {
    return imageUrl;
  }

  return null;
}

export function resolveEmoteMap(
  items: readonly EmoteCatalogItem[],
  apiBaseUrl: string
): Map<string, ResolvedEmote> {
  const resolved = new Map<string, ResolvedEmote & { rank: number }>();

  for (const item of items) {
    if (!item?.name || !item?.imageUrl) {
      continue;
    }

    const imageUrl = normalizeImageUrl(item.imageUrl, apiBaseUrl);
    if (!imageUrl) {
      continue;
    }

    const rank =
      (item.scope === "channel" ? 10 : 0) + providerPriority(item.provider);
    const existing = resolved.get(item.name);
    if (existing && existing.rank >= rank) {
      continue;
    }

    resolved.set(item.name, {
      provider: item.provider,
      scope: item.scope,
      emoteId: item.emoteId,
      name: item.name,
      flags: item.flags ?? 0,
      animated: item.animated ?? false,
      zeroWidth: item.zeroWidth ?? false,
      width: item.width ?? null,
      height: item.height ?? null,
      imageUrl,
      rank,
    });
  }

  const result = new Map<string, ResolvedEmote>();
  for (const [name, emote] of resolved) {
    result.set(name, {
      provider: emote.provider,
      scope: emote.scope,
      emoteId: emote.emoteId,
      name: emote.name,
      flags: emote.flags,
      animated: emote.animated,
      zeroWidth: emote.zeroWidth,
      width: emote.width,
      height: emote.height,
      imageUrl: emote.imageUrl,
    });
  }

  return result;
}

export function findEmote(
  token: string,
  emotes: EmoteMap
): ResolvedEmote | undefined {
  const exact = emotes.get(token);
  if (exact) {
    return exact;
  }

  if (token.length > 2 && token.startsWith(":") && token.endsWith(":")) {
    return emotes.get(token.slice(1, -1));
  }

  return undefined;
}

export function parseEmoteSegments(
  text: string,
  emotes: EmoteMap
): EmoteTextSegment[] {
  if (!text) {
    return [];
  }

  const segments: EmoteTextSegment[] = [];
  const appendText = (content: string) => {
    const last = segments.at(-1);
    if (last?.type === "text") {
      last.content += content;
    } else {
      segments.push({ type: "text", content });
    }
  };

  for (const token of text.split(/(\s+)/)) {
    if (!token) {
      continue;
    }

    if (/^\s+$/.test(token)) {
      appendText(token);
      continue;
    }

    const emote = findEmote(token, emotes);
    if (emote) {
      segments.push({ type: "emote", emote });
    } else {
      appendText(token);
    }
  }

  return segments;
}

export function getEmoteUrlsFromText(text: string, emotes: EmoteMap): string[] {
  return parseEmoteSegments(text, emotes)
    .filter(
      (segment): segment is Extract<EmoteTextSegment, { type: "emote" }> =>
        segment.type === "emote"
    )
    .map(segment => segment.emote.imageUrl);
}
