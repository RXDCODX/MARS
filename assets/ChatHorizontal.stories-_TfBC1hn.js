import{n as e}from"./rolldown-runtime-C0FnF6B9.js";import{t}from"./react-IpA8Qn9U.js";import{t as n}from"./jsx-runtime-CA2T8_y1.js";import{n as r,r as i}from"./testMessageUtils--nT_hU4h.js";import{n as a,t as o}from"./ChatHorizontal-BluwgZCS.js";function s({children:e}){let[t,n]=(0,c.useState)([]),[i,a]=(0,c.useState)(0);return(0,l.jsxs)(`div`,{style:{position:`relative`,width:`100%`,height:`100%`},children:[(0,l.jsx)(`button`,{onClick:()=>{let e=r(`demo`,i);e.forEach((e,t)=>{setTimeout(()=>{n(t=>{for(;t.length>=50;)t.pop();return t.find(t=>t.id===e.id)?t:[e,...t]})},t*200)}),a(t=>t+e.length)},style:{position:`absolute`,top:`20px`,right:`20px`,zIndex:1e3,padding:`10px 20px`,backgroundColor:`#4CAF50`,color:`white`,border:`none`,borderRadius:`5px`,cursor:`pointer`,fontSize:`16px`},children:`Generate Messages`}),e(t,e=>{n(t=>t.filter(t=>t.id!==e))})]})}var c,l;function u(){return(u=e((()=>{c=t(),i(),l=n()})))()}var d,f,p,m,h,g;function _(){return(_=e((()=>{a(),u(),d=n(),{fireEvent:f}=__STORYBOOK_MODULE_TEST__,{expect:p}=__STORYBOOK_MODULE_TEST__,m={title:`Stream Components/ChatHorizontal`,component:o,parameters:{layout:`fullscreen`,docs:{description:{component:`Горизонтальный чат с анимированными сообщениями, которые проходят через экран.`}}},tags:[`autodocs`,`overlay`],decorators:[e=>(0,d.jsx)(`div`,{style:{width:`100vw`,height:`100vh`,background:`linear-gradient(135deg, #667eea 0%, #764ba2 100%)`,position:`relative`,overflow:`hidden`},children:(0,d.jsx)(e,{})})]},h={render:()=>(0,d.jsx)(s,{children:(e,t)=>(0,d.jsx)(o,{messages:e,onRemoveMessage:t})}),play:async({canvasElement:e})=>{await new Promise(e=>setTimeout(e,100)),p(e).toBeInTheDocument();let t=e.querySelector(`button`);p(t).toBeInTheDocument(),p(t).toHaveTextContent(`Generate Messages`);let n=e.querySelectorAll(`[class*="message"]`);p(n.length).toBe(0);let r=globalThis.getComputedStyle(t);p(r.display).not.toBe(`none`),p(r.visibility).not.toBe(`hidden`),t&&f.click(t),await new Promise(e=>setTimeout(e,1500));let i=e.querySelectorAll(`[class*="message"]`);i.length===0&&(await new Promise(e=>setTimeout(e,1e3)),i=e.querySelectorAll(`[class*="message"]`)),i.length===0&&(await new Promise(e=>setTimeout(e,1e3)),i=e.querySelectorAll(`[class*="message"]`)),p(i.length).toBeGreaterThan(0);let a=i[0];p(a.className).toContain(`message`);let o=e.querySelectorAll(`[class*="message"], [class*="container"]`);p(o.length).toBeGreaterThan(0);let s=a.querySelector(`[class*="nickname"]`);p(s).toBeInTheDocument();let c=a.querySelector(`[class*="text"]`);p(c).toBeInTheDocument();let l=globalThis.getComputedStyle(a);p(l.position).toBe(`absolute`)}},h.parameters={...h.parameters,docs:{...h.parameters?.docs,source:{originalSource:`{
  render: () => <MessageManager>
      {(messages, removeMessage) => <ChatHorizontal messages={messages} onRemoveMessage={removeMessage} />}
    </MessageManager>,
  play: async ({
    canvasElement
  }) => {
    // Ждем появления компонента
    await new Promise(resolve => setTimeout(resolve, 100));

    // Проверяем, что компонент отрендерился
    expect(canvasElement).toBeInTheDocument();

    // Проверяем наличие кнопки генерации
    const generateButton = canvasElement.querySelector("button");
    expect(generateButton).toBeInTheDocument();
    expect(generateButton).toHaveTextContent("Generate Messages");

    // Проверяем, что ChatHorizontal компонент отрендерился
    // ChatHorizontal не имеет контейнера, поэтому проверяем наличие кнопки и отсутствие сообщений изначально
    const initialMessages = canvasElement.querySelectorAll('[class*="message"]');
    expect(initialMessages.length).toBe(0);

    // Проверяем, что кнопка видима и кликабельна
    const buttonStyle = globalThis.getComputedStyle(generateButton!);
    expect(buttonStyle.display).not.toBe("none");
    expect(buttonStyle.visibility).not.toBe("hidden");

    // Нажимаем кнопку для генерации сообщений
    if (generateButton) {
      fireEvent.click(generateButton);
    }

    // Ждем появления сообщений (увеличиваем время ожидания)
    await new Promise(resolve => setTimeout(resolve, 1500));

    // Проверяем, что сообщения появились
    let messages = canvasElement.querySelectorAll('[class*="message"]');

    // Если сообщения еще не появились, ждем еще немного
    if (messages.length === 0) {
      await new Promise(resolve => setTimeout(resolve, 1000));
      messages = canvasElement.querySelectorAll('[class*="message"]');
    }

    // Если все еще нет сообщений, попробуем еще раз
    if (messages.length === 0) {
      await new Promise(resolve => setTimeout(resolve, 1000));
      messages = canvasElement.querySelectorAll('[class*="message"]');
    }
    expect(messages.length).toBeGreaterThan(0);

    // Проверяем структуру первого сообщения
    const firstMessage = messages[0];
    expect(firstMessage.className).toContain("message");

    // Дополнительная проверка - ищем сообщения по разным селекторам
    const allMessages = canvasElement.querySelectorAll('[class*="message"], [class*="container"]');
    expect(allMessages.length).toBeGreaterThan(0);

    // Проверяем наличие никнейма
    const nickname = firstMessage.querySelector('[class*="nickname"]');
    expect(nickname).toBeInTheDocument();

    // Проверяем наличие текста сообщения
    const text = firstMessage.querySelector('[class*="text"]');
    expect(text).toBeInTheDocument();

    // Проверяем анимацию сообщений
    const computedStyle = globalThis.getComputedStyle(firstMessage);
    expect(computedStyle.position).toBe("absolute");
  }
}`,...h.parameters?.docs?.source}}},g=[`Default`]})))()}_();export{h as Default,g as __namedExportsOrder,m as default};