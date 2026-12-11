import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{n,t as r}from"./manual-Qa6KzpC-.js";import{t as i}from"./api-CSSySrKf.js";import{t as a}from"./jsx-runtime-CA2T8_y1.js";import{n as o,t as s}from"./Message-D5HA0V3O.js";function c(e,t){return Math.floor(Math.random()*(t-e+1))+e}function l(e){return Array.from({length:e},(e,t)=>{let r=Math.random()<.2,i=!r&&Math.random()<.2,a=!r&&!i&&Math.random()<.1,o=h[c(0,h.length-1)],s=g[c(0,g.length-1)]+(t+1),l=_[c(0,_.length-1)];return{...m,id:`${Date.now()}_${t}_${Math.random().toString(36).slice(2,8)}`,message:l,displayName:s,hexColor:o,isBroadcaster:a,userDetail:{...m.userDetail,isVip:r,isModerator:i},userType:a?n.Broadcaster:i?n.Moderator:n.Viewer}})}var u,d,f,p,m,h,g,_,v,y,b;function x(){return(x=e((()=>{u=t(),i(),o(),d=a(),{expect:f}=__STORYBOOK_MODULE_TEST__,p={title:`Stream Components/ChatVertical/Message`,component:s,parameters:{layout:`centered`,docs:{description:{component:`Отдельное сообщение вертикального чата с анимацией появления.`}}},tags:[`autodocs`],argTypes:{message:{control:`object`},onRemove:{action:`message removed`}}},m={id:`1`,message:`Привет всем! 👋`,displayName:`TestUser`,hexColor:`#ff0000`,isBroadcaster:!1,badgeInfo:[],badges:[],bits:0,bitsInDollars:0,botUsername:``,channel:``,chatReply:void 0,cheerBadge:void 0,customRewardId:void 0,emoteReplacedMessage:void 0,emoteSet:{emotes:[]},isFirstMessage:!1,isHighlighted:!1,isMe:!1,isSkippingSubMode:!1,noisy:r.False,rawIrcMessage:``,roomId:``,subscribedMonthCount:0,tmiSent:new Date(0).toISOString(),undocumentedTags:{},userDetail:{hasTurbo:!1,isModerator:!1,isPartner:!1,isStaff:!1,isSubscriber:!1,isVip:!1},userId:``,userType:n.Viewer,username:``},h=[`#ff0000`,`#00ff00`,`#0000ff`,`#ffff00`,`#ff00ff`,`#00ffff`,`#ffa500`,`#800080`,`#008000`,`#000000`],g=[`Alice`,`Bob`,`Charlie`,`Diana`,`Eve`,`Frank`,`Grace`,`Heidi`,`Ivan`,`Judy`,`Mallory`,`Niaj`,`Olivia`,`Peggy`,`Rupert`,`Sybil`,`Trent`,`Victor`,`Walter`,`Zara`],_=[`Привет!`,`Как дела?`,`Это тестовое сообщение.`,`Всем хорошего дня!`,`Проверка связи.`,`Случайный текст.`,`Вау, круто!`,`Что нового?`,`Погода отличная!`,`Ура!`,`Тестируем чат.`,`Смайлик 😊`,`Ссылка: https://twitch.tv/rxdcodx`,`VIP тут!`,`Модератор на месте.`,`Бот активен.`,`Пользователь подключился.`,`Проверка цвета.`,`Случайный ник.`,`Рандомный текст.`,`Последнее сообщение!`],v={args:{message:m,onRemove:()=>console.log(`Message removed`)},play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),f(e).toBeInTheDocument();let t=e.querySelector(`[class*="container"]`);f(t).toBeInTheDocument();let n=t?.querySelector(`[class*="left"]`);f(n).toBeInTheDocument();let r=t?.querySelector(`[class*="right"]`);f(r).toBeInTheDocument();let i=t?.querySelector(`[class*="nickname"]`);f(i).toBeInTheDocument(),f(i).toHaveTextContent(`TestUser`);let a=globalThis.getComputedStyle(i);f(a.color).toBe(`rgb(255, 0, 0)`);let o=globalThis.getComputedStyle(t);f(o.display).toBe(`flex`),f(o.minHeight).toBe(`60px`),f(t.className).toContain(`container`),f(t.className).toContain(`animated`)}},y={render:()=>{let[e,t]=(0,u.useState)([]),n=()=>{t(l(20))},r=e=>{t(t=>t.filter(t=>t.id!==e))};return(0,d.jsxs)(`div`,{style:{width:`100%`,minHeight:`100vh`,paddingTop:72},children:[(0,d.jsx)(`button`,{style:{position:`fixed`,top:20,right:20,zIndex:1e3,padding:`10px 20px`,backgroundColor:`#4CAF50`,color:`white`,border:`none`,borderRadius:`5px`,cursor:`pointer`,fontSize:`16px`},onClick:n,children:`Сгенерировать 20 сообщений`}),(0,d.jsx)(`div`,{style:{display:`flex`,flexDirection:`column`,alignItems:`center`,gap:8,width:`100%`,paddingBottom:40},children:e.map(e=>(0,d.jsx)(s,{message:e,onRemove:()=>r(e.id)},e.id))})]})},parameters:{docs:{description:{story:`Генератор 20 случайных сообщений с разными параметрами. Кнопка в правом верхнем углу генерирует новые сообщения.`}}}},v.parameters={...v.parameters,docs:{...v.parameters?.docs,source:{originalSource:`{
  args: {
    message: defaultMessage,
    onRemove: () => console.log("Message removed")
  },
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();

    // Проверяем структуру сообщения
    const messageElement = canvasElement.querySelector('[class*="container"]');
    expect(messageElement).toBeInTheDocument();

    // Проверяем левую часть (никнейм и бейджи)
    const leftPart = messageElement?.querySelector('[class*="left"]');
    expect(leftPart).toBeInTheDocument();

    // Проверяем правую часть (текст сообщения)
    const rightPart = messageElement?.querySelector('[class*="right"]');
    expect(rightPart).toBeInTheDocument();

    // Проверяем никнейм
    const nickname = messageElement?.querySelector('[class*="nickname"]');
    expect(nickname).toBeInTheDocument();
    expect(nickname).toHaveTextContent("TestUser");

    // Проверяем цвет никнейма
    const nicknameStyle = globalThis.getComputedStyle(nickname!);
    expect(nicknameStyle.color).toBe("rgb(255, 0, 0)");

    // Проверяем стили контейнера
    const containerStyle = globalThis.getComputedStyle(messageElement!);
    expect(containerStyle.display).toBe("flex");
    expect(containerStyle.minHeight).toBe("60px");

    // Проверяем, что элемент имеет нужные классы
    expect(messageElement!.className).toContain("container");
    expect(messageElement!.className).toContain("animated");
  }
}`,...v.parameters?.docs?.source}}},y.parameters={...y.parameters,docs:{...y.parameters?.docs,source:{originalSource:`{
  render: () => {
    const [messages, setMessages] = useState<ChatMessage[]>([]);
    const handleGenerate = () => {
      setMessages(generateRandomMessages(20));
    };
    const handleRemove = (id: string) => {
      setMessages(previous => previous.filter(m => m.id !== id));
    };
    return <div style={{
      width: "100%",
      minHeight: "100vh",
      paddingTop: 72
    }}>
        <button style={{
        position: "fixed",
        top: 20,
        right: 20,
        zIndex: 1000,
        padding: "10px 20px",
        backgroundColor: "#4CAF50",
        color: "white",
        border: "none",
        borderRadius: "5px",
        cursor: "pointer",
        fontSize: "16px"
      }} onClick={handleGenerate}>
          Сгенерировать 20 сообщений
        </button>
        <div style={{
        display: "flex",
        flexDirection: "column",
        alignItems: "center",
        gap: 8,
        width: "100%",
        paddingBottom: 40
      }}>
          {messages.map(message => <Message key={message.id} message={message} onRemove={() => handleRemove(message.id!)} />)}
        </div>
      </div>;
  },
  parameters: {
    docs: {
      description: {
        story: "Генератор 20 случайных сообщений с разными параметрами. Кнопка в правом верхнем углу генерирует новые сообщения."
      }
    }
  }
}`,...y.parameters?.docs?.source}}},b=[`Default`,`Generator`]})))()}x();export{v as Default,y as Generator,b as __namedExportsOrder,p as default};