import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{n as t,t as n}from"./AutoMessageBillboard-C7IS4PHM.js";var r,i,a,o,s,c,l,u;function d(){return(d=e((()=>{t(),r={title:`Stream Components/AutoMessageBillboard`,component:n,parameters:{layout:`fullscreen`},tags:[`autodocs`,`overlay`],argTypes:{}},i=[`Привет всем! Как дела?`,`Не забудьте подписаться на канал!`,`Спасибо за поддержку!`,`Сегодня отличный день для стрима!`,`Донатеры - вы лучшие!`],a={args:{messages:i},parameters:{docs:{description:{story:`Компонент показывает сообщения по одному с задержкой 2 секунды между ними. Сообщения вылетают справа по центру экрана.`}}}},o={args:{messages:i},parameters:{docs:{description:{story:`Компонент для отображения автоматических сообщений в виде билборда, вылетающего справа по центру экрана. Показывает только одно сообщение за раз с очередью.`}}}},s={args:{messages:[`Kappa это круто!`,`PogChamp момент!`,`FeelsGoodMan`,`monkaS`,`LUL`,`PepeHands`]},parameters:{docs:{description:{story:`Демонстрация работы компонента с поддержкой эмодзи 7TV, BTTV, FFZ и Twitch. Эмодзи отображаются как изображения.`}}}},c={args:{messages:[`Это очень длинное сообщение, которое может содержать много текста и проверяет, как компонент обрабатывает перенос строк`,`Короткое сообщение`,`Еще одно длинное сообщение с множеством слов и деталей, чтобы проверить адаптивность компонента`,`Финальное сообщение`]},parameters:{docs:{description:{story:`Демонстрация работы с длинными сообщениями. Компонент автоматически переносит текст и адаптируется под размер.`}}}},l={args:{},parameters:{docs:{description:{story:`Режим для реального использования через SignalR. Сообщения будут приходить с сервера.`}}}},a.parameters={...a.parameters,docs:{...a.parameters?.docs,source:{originalSource:`{
  args: {
    messages: mockMessages
  },
  parameters: {
    docs: {
      description: {
        story: "Компонент показывает сообщения по одному с задержкой 2 секунды между ними. Сообщения вылетают справа по центру экрана."
      }
    }
  }
}`,...a.parameters?.docs?.source}}},o.parameters={...o.parameters,docs:{...o.parameters?.docs,source:{originalSource:`{
  args: {
    messages: mockMessages
  },
  parameters: {
    docs: {
      description: {
        story: "Компонент для отображения автоматических сообщений в виде билборда, вылетающего справа по центру экрана. Показывает только одно сообщение за раз с очередью."
      }
    }
  }
}`,...o.parameters?.docs?.source}}},s.parameters={...s.parameters,docs:{...s.parameters?.docs,source:{originalSource:`{
  args: {
    messages: ["Kappa это круто!", "PogChamp момент!", "FeelsGoodMan", "monkaS", "LUL", "PepeHands"]
  },
  parameters: {
    docs: {
      description: {
        story: "Демонстрация работы компонента с поддержкой эмодзи 7TV, BTTV, FFZ и Twitch. Эмодзи отображаются как изображения."
      }
    }
  }
}`,...s.parameters?.docs?.source}}},c.parameters={...c.parameters,docs:{...c.parameters?.docs,source:{originalSource:`{
  args: {
    messages: ["Это очень длинное сообщение, которое может содержать много текста и проверяет, как компонент обрабатывает перенос строк", "Короткое сообщение", "Еще одно длинное сообщение с множеством слов и деталей, чтобы проверить адаптивность компонента", "Финальное сообщение"]
  },
  parameters: {
    docs: {
      description: {
        story: "Демонстрация работы с длинными сообщениями. Компонент автоматически переносит текст и адаптируется под размер."
      }
    }
  }
}`,...c.parameters?.docs?.source}}},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {},
  parameters: {
    docs: {
      description: {
        story: "Режим для реального использования через SignalR. Сообщения будут приходить с сервера."
      }
    }
  }
}`,...l.parameters?.docs?.source}}},u=[`Default`,`WithMockMessages`,`WithEmotes`,`LongMessages`,`SignalRMode`]})))()}d();export{a as Default,c as LongMessages,l as SignalRMode,s as WithEmotes,o as WithMockMessages,u as __namedExportsOrder,r as default};