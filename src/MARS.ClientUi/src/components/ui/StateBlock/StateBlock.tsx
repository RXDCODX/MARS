import type {
  EmptyProps as AntEmptyProps,
  ResultProps as AntResultProps,
  SpinProps as AntSpinProps,
} from "antd";
import { Empty as AntEmpty, Result as AntResult, Spin as AntSpin } from "antd";
import type { ReactElement, ReactNode } from "react";

export interface StateBlockLoadingProps extends Omit<
  AntSpinProps,
  "description" | "tip"
> {
  message?: ReactNode;
  description?: ReactNode;
}

function Loading({ message, description, ...rest }: StateBlockLoadingProps) {
  return (
    <div
      role="status"
      aria-live="polite"
      className="flex min-h-[120px] w-full items-center justify-center"
    >
      <AntSpin description={description ?? message} {...rest} />
    </div>
  );
}

export interface StateBlockEmptyProps extends AntEmptyProps {
  description?: ReactNode;
}

function EmptyState({ description, ...rest }: StateBlockEmptyProps) {
  return (
    <div
      role="status"
      aria-live="polite"
      className="flex min-h-[120px] w-full items-center justify-center"
    >
      <AntEmpty
        image={AntEmpty.PRESENTED_IMAGE_SIMPLE}
        description={description}
        {...rest}
      />
    </div>
  );
}

export interface StateBlockErrorProps extends Omit<AntResultProps, "status"> {
  title?: ReactNode;
  subTitle?: ReactNode;
}

function ErrorState({ title, subTitle, ...rest }: StateBlockErrorProps) {
  return (
    <div
      role="alert"
      aria-live="assertive"
      className="flex min-h-[120px] w-full items-center justify-center"
    >
      <AntResult status="error" title={title} subTitle={subTitle} {...rest} />
    </div>
  );
}

interface StateBlockProps {
  children?: ReactNode;
  className?: string;
}

function StateBlockBase({ children, className }: StateBlockProps) {
  return <div className={className}>{children}</div>;
}

type StateBlockComponent = ((props: StateBlockProps) => ReactElement | null) & {
  Loading: typeof Loading;
  Empty: typeof EmptyState;
  Error: typeof ErrorState;
};

const StateBlock = StateBlockBase as StateBlockComponent;

StateBlock.Loading = Loading;
StateBlock.Empty = EmptyState;
StateBlock.Error = ErrorState;

export {
  Loading as StateBlockLoading,
  EmptyState as StateBlockEmpty,
  ErrorState as StateBlockError,
};
export default StateBlock;
