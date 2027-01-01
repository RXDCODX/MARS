---
name: obs-widget-design
description: Design, build and review UI components that are embedded into OBS as browser-source widgets on the stream canvas - corner widgets (current track, chat chip, HUD), full-frame overlays (alerts, AFK screen) and stream alerts. Use whenever a component, overlay, alert or widget will be shown by OBS or on a stream on top of gameplay, even if the user does not say "OBS", "widget" or "browser source": the component must fill its source canvas, survive arbitrary resizing and stretching, and use fonts large enough to read after OBS scales it down.
---

# OBS widget design

A component embedded into OBS as a browser source is not a page. OBS gives the source a
size (typically 400×400 for a corner widget, 1920×1080 for a full-frame overlay); the
streamer places and scales it over the game. The viewer sees it at the stream's
resolution, usually shrunk to a fraction of the pixels you render, over a moving
background. Every rule below follows from that.

## Rules

1. **Fill the whole source.** The root element is
   `position: absolute; inset: 0; width: 100%; height: 100%; overflow: hidden; background: transparent`.
   No centred page card and no outer margins: OBS crops to the source rectangle, so a
   page layout wastes the widget and shows dead bands. In MARS the wrapper already
   clears the body background; do not bring an opaque page background back.

2. **Size from the widget, not from the desktop.** Put `container-type: inline-size`
   (or `size` when you need `cqh`) on the root and express sizes and fonts in
   `cqw`/`cqh` through `clamp(min, Ncqw, max)`. Container units survive Storybook
   previews and nested containers; `vw`/`vh` only work when the viewport happens to
   equal the source. Never ship a fixed `transform: scale()` layout.

3. **Fonts are oversized by design.** Reference values from the MARS reference card
   (`_card.scss`, 400×400 corner widget): title `clamp(18px, 5cqw, 22px)`, meta
   `clamp(11px, 3cqw, 13px)`, time `clamp(10px, 2.8cqw, 12px)`. Body text stays at or
   above ~3cqw; 14px desktop defaults are invisible on stream. Check by shrinking a
   screenshot to the widget's real share of the stream frame (~25–50%): if the text
   is not instantly readable there, the size is wrong.

4. **Survive arbitrary size and stretch.** The streamer may resize the source to any
   aspect ratio. Use flex/grid with `min-width: 0`, ellipsis or line-clamp on long
   text, no fixed heights on text blocks, no scrollbars. Content must not overflow or
   clip at extreme proportions (e.g. 1000×300).

5. **Disappear when there is nothing to show.** Return `null` rather than rendering an
   empty card or an error box: viewers should only ever see the live widget.

6. **No interaction.** The mouse belongs to the game and the browser source is not
   interactive by default. No hover-only information, no clickable controls, no
   tooltips — everything a viewer needs is visible without input.

7. **Readable over any gameplay.** Contrast comes from the widget itself (dark plate,
   `backdrop-filter: blur`, shadow, text-shadow), not from the page behind it. The
   background under the widget can be bright or dark at any moment.

8. **Stay cheap.** A browser source is a live Chromium page running next to the game.
   Avoid permanent heavy canvas/WebGL loops and full-size video unless the widget is
   the point.

## Archetypes

| Archetype | Source size (typical) | Content | Safe area |
| --- | --- | --- | --- |
| Full-frame overlay — alerts, AFK screen, big events | 1920×1080 | centred composition filling the frame | keep ~5% margin inside so scaling or cropping by OBS does not cut text |
| Corner widget — current track, chat chip, HUD | 320–520 px square, whatever the streamer made; often 400×400 | content anchored to one corner or edge, edge-to-edge on its own source | inner padding only, no outer margins |

Both archetypes follow rules 1–8.

## Verify before calling it done

- Render at several source sizes: 320×320, 400×400, 800×800, 1920×1080 and a stretched
  rectangle (e.g. 1000×300).
- No scrollbar, no clipped or overflowing text, root background transparent.
- A screenshot scaled to ~25–50% is still readable.
- The Storybook story wraps the component in a fixed-size frame (e.g. 400×400 and
  1920×1080 wrappers) so these sizes can be checked.

## Anti-patterns

- Desktop page typography: 14–16px body text and fixed widths vanish after OBS scales
  the source down.
- Centred card with margins around it — dead bands inside the source rectangle.
- Scrollable lists, hover tooltips, clickable controls — nobody can click on stream.
- Opaque page background or a light-theme assumption — browser source is transparent
  over gameplay.
- `vw`/`vh` units — the viewport equals the source only inside OBS, not in Storybook
  or a nested preview.
- Empty or error states rendered to viewers — hide the widget instead.

## MARS

- Overlays live in `src/MARS.ClientUi/src/overlays/<Name>/`. Read
  `src/MARS.ClientUi/src/overlays/SoundRequest/StreamOverlay/variants/player/_card.scss`
  first: it is the reference implementation (root mixin, `cqw` + `clamp` typography,
  plate mixin); `CornerCard/CornerCardOverlay.tsx` shows a 400×400 widget built on it.
- Wrap the component with `OBSComponentWrapper` (or `OBSComponentWrapperNoHub` when it
  consumes no overlay-hub events) from `src/MARS.ClientUi/src/overlays/wrapper.tsx`:
  it makes the body background transparent, and `.obs-component` in
  `src/MARS.ClientUi/src/app/global.scss` already hides overflow.
- Register the screen in `src/MARS.ClientUi/src/routes/config/obsComponentRoutes.tsx`
  and add its lazy loader to `registerPrefetchComponents`.
- Add a Storybook story (see `overlays/__storybook__/OverlayStoryStage.tsx`);
  `OBSComponentsSmokeCoverage.test.ts` and `overlayStoriesCoverage.test.ts` fail when a
  route or story is missing.
- Frontend stack and command rules: skill `mars-clientui-frontend`.
