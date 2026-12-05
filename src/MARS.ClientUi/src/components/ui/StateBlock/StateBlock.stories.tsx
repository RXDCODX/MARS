import type { Meta, StoryObj } from "@storybook/react-vite";

import StateBlock from "./StateBlock";

const meta: Meta<typeof StateBlock> = {
  title: "Components/StateBlock",
  component: StateBlock,
  parameters: {
    layout: "centered",
  },
  tags: ["autodocs"],
};

export default meta;
type Story = StoryObj<typeof meta>;

export const Loading: Story = {
  render: () => <StateBlock.Loading message="Загрузка..." />,
};

export const Empty: Story = {
  render: () => <StateBlock.Empty description="Нет данных" />,
};

export const Error: Story = {
  render: () => (
    <StateBlock.Error title="Ошибка" subTitle="Не удалось загрузить данные" />
  ),
};
