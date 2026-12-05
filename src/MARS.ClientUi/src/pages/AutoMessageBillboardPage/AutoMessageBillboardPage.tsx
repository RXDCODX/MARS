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
    <div className="min-h-screen bg-gradient-to-br from-[#1e3c72] to-[#2a5298] p-5 text-white">
      <div className="mx-auto max-w-3xl rounded-2xl border border-white/20 bg-white/10 p-5 backdrop-blur-md">
        <h1 className="mb-2.5 text-center text-4xl font-bold drop-shadow-lg">
          AutoMessageBillboard Demo
        </h1>
        <p className="mb-8 text-center text-lg opacity-90">
          Демонстрация компонента для отображения автоматических сообщений
        </p>

        <DemoControls
          testMessage={testMessage}
          onTestMessageChange={setTestMessage}
          onSendTestMessage={sendTestMessage}
          onSendRandomMessages={sendRandomMessages}
          onSendEmoteMessages={sendEmoteMessages}
          feedback={feedback}
        />

        <section className="mt-8 rounded-xl border-l-4 border-[#667eea] bg-white/5 p-5">
          <h2 className="mb-4 text-xl font-semibold text-[var(--site-text-accent)]">
            Как это работает:
          </h2>
          <ul className="m-0 list-none space-y-2 p-0">
            {HOW_IT_WORKS.map(item => (
              <li key={item} className="relative pl-5">
                <span
                  aria-hidden="true"
                  className="absolute left-0 font-bold text-[#667eea]"
                >
                  →
                </span>
                {item}
              </li>
            ))}
          </ul>
        </section>
      </div>

      <AutoMessageBillboardTest />
    </div>
  );
}
