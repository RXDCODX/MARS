import {
  type ReactNode,
  useCallback,
  useEffect,
  useRef,
  useState,
} from "react";

import type { OverlayEventName } from "@/shared/api/realtime/overlayEvents";

import { StoryControls } from "./StoryControls";
import { createStoryHub, resetStoryState, type StoryHub } from "./storyHub";

/**
 * Сцена стори оверлея: сам оверлей плюс панель с кнопкой активации.
 *
 * Оверлей не получает событие пропом — он подписан на шину хаба, как в
 * приложении. Поэтому кнопка выдаёт событие через фальшивый хаб, и проверяется
 * реальный путь «событие → шина → компонент», а не обходной вызов внутреннего
 * метода.
 */
export function OverlayStoryStage({
  event,
  variants,
  label,
  setup,
  teardown,
  children,
}: {
  event: OverlayEventName;
  /** Аргументы события для каждого варианта: `[[payload], [payload2]]`. */
  variants: unknown[][];
  label?: string;
  setup?: () => void | Promise<void>;
  teardown?: () => void;
  children: ReactNode;
}): ReactNode {
  const [variantIndex, setVariantIndex] = useState(0);
  const [resetKey, setResetKey] = useState(0);
  const hubReference = useRef<StoryHub | null>(null);

  const setupReference = useRef(setup);
  const teardownReference = useRef(teardown);

  useEffect(() => {
    setupReference.current = setup;
    teardownReference.current = teardown;
  }, [setup, teardown]);

  useEffect(() => {
    hubReference.current = createStoryHub();
    void setupReference.current?.();

    return () => {
      hubReference.current = null;
      teardownReference.current?.();
      resetStoryState();
    };
  }, [resetKey]);

  const activate = useCallback(
    (index: number) => {
      hubReference.current?.emit(event, variants[index] ?? []);
    },
    [event, variants]
  );

  const handleActivate = useCallback(() => {
    activate(variantIndex);
  }, [activate, variantIndex]);

  const handleNext = useCallback(() => {
    const next = (variantIndex + 1) % Math.max(variants.length, 1);

    setVariantIndex(next);
    activate(next);
  }, [activate, variantIndex, variants.length]);

  const handleClear = useCallback(() => {
    setVariantIndex(0);
    setResetKey(key => key + 1);
  }, []);

  return (
    <>
      <div key={resetKey}>{children}</div>
      <StoryControls
        label={label}
        onActivate={handleActivate}
        onNext={variants.length > 1 ? handleNext : undefined}
        onClear={handleClear}
      />
    </>
  );
}
