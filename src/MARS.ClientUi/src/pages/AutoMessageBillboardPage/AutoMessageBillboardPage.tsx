import AutoMessageBillboardTest from "@/overlays/AutoMessageBillboard/AutoMessageBillboardTest";

import DemoControls from "./components/DemoControls";
import { useBillboardDemo } from "./useBillboardDemo";

const HOW_IT_WORKS = [
  'Компонент подписывается на SignalR событие "AutoMessage"',
  "При получении сообщения появляется билборд справа",
  "Билборд отображается 3 секунды с анимацией пульсации",
  "Затем плавно исчезает за пределы экрана",
  "Поддерживает эмодзи 7TV, BTTV, FFZ и Twitch",
] as const;

export default function AutoMessageBillboardPage() {
  const {
    testMessage,
    setTestMessage,
    feedback,
    sendTestMessage,
    sendRandomMessages,
    sendEmoteMessages,
  } = useBillboardDemo();

  return (
    <div className="min-h-screen bg-[var(--site-bg-primary)] p-5 text-[var(--site-text-primary)]">
      <div className="mx-auto max-w-3xl">
        <header className="mb-6 flex flex-col gap-1">
          <h1 className="m-0 text-[26px] leading-tight font-semibold tracking-tight">
            AutoMessageBillboard
          </h1>
          <p className="m-0 text-sm text-[var(--site-text-secondary)]">
            Демонстрация билборда автоматических сообщений.
          </p>
        </header>

        <section className="rounded-xl border border-[var(--site-border-primary)] bg-[var(--site-bg-card)] p-5">
          <DemoControls
            testMessage={testMessage}
            onTestMessageChange={setTestMessage}
            onSendTestMessage={sendTestMessage}
            onSendRandomMessages={sendRandomMessages}
            onSendEmoteMessages={sendEmoteMessages}
            feedback={feedback}
          />
        </section>

        <section className="mt-6 rounded-xl border border-[var(--site-border-primary)] bg-[var(--site-bg-card)] p-5">
          <h2 className="m-0 mb-3 text-[15px] font-semibold">
            Как это работает
          </h2>
          <ul className="m-0 list-disc space-y-1.5 pl-5 text-sm text-[var(--site-text-secondary)]">
            {HOW_IT_WORKS.map(item => (
              <li key={item}>{item}</li>
            ))}
          </ul>
        </section>
      </div>

      <AutoMessageBillboardTest />
    </div>
  );
}
