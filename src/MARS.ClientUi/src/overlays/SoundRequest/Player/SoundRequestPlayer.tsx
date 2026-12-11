import { useIsMobile } from "@/shared/hooks/useMediaQuery";

import { LiquidChrome } from "./Background";
import { SoundRequestLayoutHost } from "./layouts";
import { SoundRequestPlayerMobile } from "./Mobile/SoundRequestPlayerMobile";
import { SoundRequestPlayerInitializer } from "./SoundRequestPlayerInitializer";

/**
 * Адаптивный плеер для управления SoundRequest.
 *
 * Инициализация SignalR и actions одна на всю страницу: переключение темы меняет
 * только раскладку, а не соединение. На мобильном остаётся единственная
 * мобильная раскладка — варианты спроектированы под кадр 16:9.
 */
export function SoundRequestPlayer() {
  const isMobile = useIsMobile();

  return (
    <>
      <SoundRequestPlayerInitializer>
        {isMobile ? <SoundRequestPlayerMobile /> : <SoundRequestLayoutHost />}
      </SoundRequestPlayerInitializer>
      <LiquidChrome key={1} />
    </>
  );
}
