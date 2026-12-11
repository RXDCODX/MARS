import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{n as t,t as n}from"./manual-Qa6KzpC-.js";import{t as r}from"./api-CSSySrKf.js";import{n as i,t as a}from"./Message-B2VI_Rli.js";var o,s,c,l,u,d,f,p;function m(){return(m=e((()=>{r(),i(),{expect:o}=__STORYBOOK_MODULE_TEST__,s={title:`Stream Components/ChatHorizontal/Message`,component:a,parameters:{layout:`centered`,docs:{description:{component:`Отдельное сообщение чата с анимацией движения по экрану.`}}},tags:[`autodocs`],argTypes:{message:{control:`object`},callback:{action:`message removed`}}},c={id:`1`,message:`Привет всем! 👋`,displayName:`TestUser`,hexColor:`#ff0000`,isBroadcaster:!1,badgeInfo:[],badges:[],bits:0,bitsInDollars:0,botUsername:``,channel:``,chatReply:void 0,cheerBadge:void 0,customRewardId:void 0,emoteReplacedMessage:void 0,emoteSet:{emotes:[]},isFirstMessage:!1,isHighlighted:!1,isMe:!1,isSkippingSubMode:!1,noisy:n.False,rawIrcMessage:``,roomId:``,subscribedMonthCount:0,tmiSent:new Date(0).toISOString(),undocumentedTags:{},userDetail:{hasTurbo:!1,isModerator:!1,isPartner:!1,isStaff:!1,isSubscriber:!1,isVip:!1},userId:``,userType:t.Viewer,username:``},l={args:{message:c,callback:()=>console.log(`Message removed`)},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),o(e).toBeInTheDocument();let t=e.querySelector(`[class*="message"]`);o(t).toBeInTheDocument();let n=t?.querySelector(`[class*="nickname"]`);o(n).toBeInTheDocument(),o(n).toHaveTextContent(`TestUser:`);let r=t?.querySelector(`[class*="text"]`);o(r).toBeInTheDocument(),o(r).toHaveTextContent(`Привет всем! 👋`);let i=globalThis.getComputedStyle(t);o(i.position).toBe(`absolute`),o(i.fontSize).toBeDefined()}},u={args:{message:{...c,displayName:`VIPUser`,hexColor:`#00ff00`,userDetail:{...c.userDetail,isVip:!0},message:`VIP сообщение! 💎`},callback:()=>console.log(`VIP message removed`)},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100));let t=e.querySelector(`[class*="message"]`);o(t).toBeInTheDocument();let n=t?.querySelector(`[class*="nickname"]`);o(n).toHaveTextContent(`VIPUser:`);let r=globalThis.getComputedStyle(n);o(r.color).toBe(`rgb(0, 255, 0)`);let i=t?.querySelector(`[class*="text"]`);o(i).toHaveTextContent(`VIP сообщение! 💎`);let a=globalThis.getComputedStyle(t);o(a.background).toContain(`linear-gradient`)}},d={args:{message:{...c,displayName:`Moderator`,hexColor:`#0000ff`,userDetail:{...c.userDetail,isModerator:!0},message:`Модераторское сообщение! 🛡️`},callback:()=>console.log(`Moderator message removed`)},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100));let t=e.querySelector(`[class*="message"]`);o(t).toBeInTheDocument();let n=t?.querySelector(`[class*="nickname"]`);o(n).toHaveTextContent(`Moderator:`);let r=globalThis.getComputedStyle(n);o(r.color).toBe(`rgb(0, 0, 255)`);let i=t?.querySelector(`[class*="text"]`);o(i).toHaveTextContent(`Модераторское сообщение! 🛡️`);let a=globalThis.getComputedStyle(t);o(a.background).toContain(`linear-gradient`)}},f={args:{message:{...c,displayName:`Broadcaster`,hexColor:`#ffff00`,isBroadcaster:!0,message:`Сообщение от стримера! 🎮`},callback:()=>console.log(`Broadcaster message removed`)},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100));let t=e.querySelector(`[class*="message"]`);o(t).toBeInTheDocument();let n=t?.querySelector(`[class*="nickname"]`);o(n).toHaveTextContent(`Broadcaster:`);let r=globalThis.getComputedStyle(n);o(r.color).toBe(`rgb(255, 255, 0)`);let i=t?.querySelector(`[class*="text"]`);o(i).toHaveTextContent(`Сообщение от стримера! 🎮`);let a=globalThis.getComputedStyle(t);o(a.background).toContain(`linear-gradient`)}},l.parameters={...l.parameters,docs:{...l.parameters?.docs,source:{originalSource:`{
  args: {
    message: defaultMessage,
    callback: () => console.log("Message removed")
  },
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();

    // Проверяем структуру сообщения
    const messageElement = canvasElement.querySelector('[class*="message"]');
    expect(messageElement).toBeInTheDocument();

    // Проверяем никнейм
    const nickname = messageElement?.querySelector('[class*="nickname"]');
    expect(nickname).toBeInTheDocument();
    expect(nickname).toHaveTextContent("TestUser:");

    // Проверяем текст сообщения
    const text = messageElement?.querySelector('[class*="text"]');
    expect(text).toBeInTheDocument();
    expect(text).toHaveTextContent("Привет всем! 👋");

    // Проверяем стили анимации
    const computedStyle = globalThis.getComputedStyle(messageElement!);
    expect(computedStyle.position).toBe("absolute");
    expect(computedStyle.fontSize).toBeDefined();
  }
}`,...l.parameters?.docs?.source}}},u.parameters={...u.parameters,docs:{...u.parameters?.docs,source:{originalSource:`{
  args: {
    message: {
      ...defaultMessage,
      displayName: "VIPUser",
      hexColor: "#00ff00",
      userDetail: {
        ...defaultMessage.userDetail,
        isVip: true
      },
      message: "VIP сообщение! 💎"
    },
    callback: () => console.log("VIP message removed")
  },
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем VIP статус
    const messageElement = canvasElement.querySelector('[class*="message"]');
    expect(messageElement).toBeInTheDocument();

    // Проверяем никнейм VIP пользователя
    const nickname = messageElement?.querySelector('[class*="nickname"]');
    expect(nickname).toHaveTextContent("VIPUser:");

    // Проверяем цвет VIP пользователя
    const nicknameStyle = globalThis.getComputedStyle(nickname!);
    expect(nicknameStyle.color).toBe("rgb(0, 255, 0)");

    // Проверяем текст VIP сообщения
    const text = messageElement?.querySelector('[class*="text"]');
    expect(text).toHaveTextContent("VIP сообщение! 💎");

    // Проверяем фон для VIP пользователя
    const messageStyle = globalThis.getComputedStyle(messageElement!);
    expect(messageStyle.background).toContain("linear-gradient");
  }
}`,...u.parameters?.docs?.source}}},d.parameters={...d.parameters,docs:{...d.parameters?.docs,source:{originalSource:`{
  args: {
    message: {
      ...defaultMessage,
      displayName: "Moderator",
      hexColor: "#0000ff",
      userDetail: {
        ...defaultMessage.userDetail,
        isModerator: true
      },
      message: "Модераторское сообщение! 🛡️"
    },
    callback: () => console.log("Moderator message removed")
  },
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем модераторский статус
    const messageElement = canvasElement.querySelector('[class*="message"]');
    expect(messageElement).toBeInTheDocument();

    // Проверяем никнейм модератора
    const nickname = messageElement?.querySelector('[class*="nickname"]');
    expect(nickname).toHaveTextContent("Moderator:");

    // Проверяем цвет модератора
    const nicknameStyle = globalThis.getComputedStyle(nickname!);
    expect(nicknameStyle.color).toBe("rgb(0, 0, 255)");

    // Проверяем текст модераторского сообщения
    const text = messageElement?.querySelector('[class*="text"]');
    expect(text).toHaveTextContent("Модераторское сообщение! 🛡️");

    // Проверяем фон для модератора
    const messageStyle = globalThis.getComputedStyle(messageElement!);
    expect(messageStyle.background).toContain("linear-gradient");
  }
}`,...d.parameters?.docs?.source}}},f.parameters={...f.parameters,docs:{...f.parameters?.docs,source:{originalSource:`{
  args: {
    message: {
      ...defaultMessage,
      displayName: "Broadcaster",
      hexColor: "#ffff00",
      isBroadcaster: true,
      message: "Сообщение от стримера! 🎮"
    },
    callback: () => console.log("Broadcaster message removed")
  },
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем статус стримера
    const messageElement = canvasElement.querySelector('[class*="message"]');
    expect(messageElement).toBeInTheDocument();

    // Проверяем никнейм стримера
    const nickname = messageElement?.querySelector('[class*="nickname"]');
    expect(nickname).toHaveTextContent("Broadcaster:");

    // Проверяем цвет стримера
    const nicknameStyle = globalThis.getComputedStyle(nickname!);
    expect(nicknameStyle.color).toBe("rgb(255, 255, 0)");

    // Проверяем текст сообщения стримера
    const text = messageElement?.querySelector('[class*="text"]');
    expect(text).toHaveTextContent("Сообщение от стримера! 🎮");

    // Проверяем фон для стримера
    const messageStyle = globalThis.getComputedStyle(messageElement!);
    expect(messageStyle.background).toContain("linear-gradient");
  }
}`,...f.parameters?.docs?.source}}},p=[`Default`,`VIPUser`,`Moderator`,`Broadcaster`]})))()}m();export{f as Broadcaster,l as Default,d as Moderator,u as VIPUser,p as __namedExportsOrder,s as default};