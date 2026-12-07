import type { Meta, StoryObj } from "@storybook/react-vite";
import { expect } from "storybook/test";

import { normalizeChatMessage } from "@/shared/api/realtime/chatMessage";

import ChatVertical from "../ChatVertical";

const messages = [
  normalizeChatMessage(
    {
      userId: "1001",
      userName: "viewer",
      displayName: "Viewer",
      message: "Привет из вертикального чата",
      chatColor: "#FF7F50",
      isModerator: false,
      isVip: false,
      isBroadcaster: false,
    },
    "message-1"
  ),
  normalizeChatMessage(
    {
      userId: "1002",
      userName: "moderator",
      displayName: "Moderator",
      message: "Второе сообщение для проверки очереди",
      chatColor: "#51cf66",
      isModerator: true,
      isVip: false,
      isBroadcaster: false,
    },
    "message-2"
  ),
].filter((message): message is NonNullable<typeof message> => message !== null);

const meta: Meta<typeof ChatVertical> = {
  title: "Stream Components/ChatVertical",
  component: ChatVertical,
  parameters: {
    layout: "fullscreen",
    docs: {
      description: {
        component:
          "Вертикальный чат: сообщения появляются снизу и исчезают сверху. Стори передаёт сообщения пропом, как это делает менеджер чата.",
      },
    },
  },
  tags: ["autodocs", "overlay"],
  decorators: [
    Story => (
      <div
        style={{
          width: "100vw",
          height: "100vh",
          background: "linear-gradient(135deg, #667eea 0%, #764ba2 100%)",
          position: "relative",
          overflow: "hidden",
        }}
      >
        <Story />
      </div>
    ),
  ],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Default: Story = {
  render: () => <ChatVertical messages={messages} />,
  play: async ({ canvasElement }) => {
    await new Promise(resolve => setTimeout(resolve, 100));

    expect(canvasElement).toBeInTheDocument();
    expect(canvasElement.textContent).toContain("Привет из вертикального чата");
  },
};
