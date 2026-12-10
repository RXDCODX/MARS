import {
  Alert,
  Button,
  Checkbox,
  Col,
  Input,
  InputNumber,
  Row,
  Space,
  Spin,
  Tabs,
} from "antd";
import { ArrowLeft, Play, Search, XCircle } from "lucide-react";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";

import {
  BaseCommand,
  CommandParameterInfo,
  Commands,
  Platform,
} from "@/shared/api";
import { defaultApiConfig } from "@/shared/api/api-config";
import { useToastModal } from "@/shared/utils/ToastModal";

import styles from "./CommandsPage.module.scss";

interface CommandsPageState {
  userCommands: BaseCommand[];
  adminCommands: BaseCommand[];
  selectedCommand: BaseCommand | null;
  commandParameters: CommandParameterInfo[];
  parameterValues: Record<string, string>;
  isExecuting: boolean;
  error: string;
  isLoading: boolean;
  activeTab: "user" | "admin";
  displayMode: "list" | "grid";
  searchQuery: string;
  showParameters: boolean;
}

const CommandCard: React.FC<{
  command: BaseCommand;
  selected: boolean;
  layout: "list" | "grid";
  onSelect: (command: BaseCommand) => void;
}> = ({ command, selected, layout, onSelect }) => (
  <article
    className={`${styles.commandCard} ${layout === "grid" ? styles.grid : ""} ${selected ? styles.selectedCommand : ""}`}
    onClick={() => onSelect(command)}
  >
    <div className={styles.commandBody}>
      <div className={styles.commandTitleRow}>
        <span className={styles.commandName}>/{command.commandName}</span>
        {command.isAdminCommand && (
          <span className={styles.adminMark}>Админ</span>
        )}
      </div>
      <p className={styles.commandDescription}>{command.description}</p>
    </div>
    <div className={styles.commandFooter}>
      <span className={styles.commandMeta}>
        {command.availablePlatforms.length} платформ
      </span>
      <Button size="small" type="text" icon={<Play size={14} />}>
        Выполнить
      </Button>
    </div>
  </article>
);

const ListView: React.FC<{
  commands: BaseCommand[];
  selectedCommand: BaseCommand | null;
  onCommandSelect: (command: BaseCommand) => void;
}> = ({ commands, selectedCommand, onCommandSelect }) => (
  <div className={styles.commandList}>
    {commands.map(command => (
      <CommandCard
        key={command.commandName}
        command={command}
        layout="list"
        selected={selectedCommand?.commandName === command.commandName}
        onSelect={onCommandSelect}
      />
    ))}
  </div>
);

const GridView: React.FC<{
  commands: BaseCommand[];
  selectedCommand: BaseCommand | null;
  onCommandSelect: (command: BaseCommand) => void;
}> = ({ commands, selectedCommand, onCommandSelect }) => (
  <Row gutter={[12, 12]}>
    {commands.map(command => (
      <Col key={command.commandName} xs={24} sm={12} lg={8}>
        <CommandCard
          command={command}
          layout="grid"
          selected={selectedCommand?.commandName === command.commandName}
          onSelect={onCommandSelect}
        />
      </Col>
    ))}
  </Row>
);

const CommandParameters: React.FC<{
  command: BaseCommand;
  parameters: CommandParameterInfo[];
  parameterValues: Record<string, string>;
  onParameterChange: (name: string, value: string) => void;
  onExecute: () => void;
  onCancel: () => void;
  isExecuting: boolean;
}> = ({
  command,
  parameters,
  parameterValues,
  onParameterChange,
  onExecute,
  onCancel,
  isExecuting,
}) => {
  const renderParameterInput = (parameter: CommandParameterInfo) => {
    const value =
      parameterValues[parameter.name] || parameter.defaultValue || "";

    switch (parameter.type.toLowerCase()) {
      case "bool": {
        return (
          <Checkbox
            checked={value === "true"}
            onChange={e =>
              onParameterChange(parameter.name, e.target.checked.toString())
            }
          >
            {parameter.description || parameter.name}
          </Checkbox>
        );
      }
      case "int":
      case "long": {
        return (
          <InputNumber
            placeholder={parameter.description}
            value={value ? Number(value) : undefined}
            onChange={value_ =>
              onParameterChange(parameter.name, value_?.toString() ?? "")
            }
            style={{ width: "100%" }}
          />
        );
      }
      case "double": {
        return (
          <InputNumber
            step={0.1}
            placeholder={parameter.description}
            value={value ? Number(value) : undefined}
            onChange={value_ =>
              onParameterChange(parameter.name, value_?.toString() ?? "")
            }
            style={{ width: "100%" }}
          />
        );
      }
      default: {
        return (
          <Input
            placeholder={parameter.description}
            value={value}
            onChange={e => onParameterChange(parameter.name, e.target.value)}
          />
        );
      }
    }
  };

  return (
    <section className={styles.parametersPanel}>
      <div className={styles.parametersHeader}>
        <div>
          <h2 className={styles.parametersTitle}>/{command.commandName}</h2>
          <p className={styles.parametersSubtitle}>{command.description}</p>
        </div>
        <Button size="small" onClick={onCancel} icon={<ArrowLeft size={14} />}>
          Назад
        </Button>
      </div>

      <div className={styles.parametersBody}>
        {parameters.length > 0 ? (
          <>
            {parameters.map(parameter => (
              <div key={parameter.name} className={styles.parameterField}>
                <label className={styles.parameterLabel}>
                  {parameter.name}
                  {parameter.required && (
                    <span className={styles.required}>*</span>
                  )}
                  {parameter.defaultValue && (
                    <span className={styles.parameterDefault}>
                      по умолчанию: {parameter.defaultValue}
                    </span>
                  )}
                </label>
                {renderParameterInput(parameter)}
                <span className={styles.parameterHint}>
                  {parameter.description} · {parameter.type}
                </span>
              </div>
            ))}

            <div className={styles.parameterActions}>
              <Button
                type="primary"
                onClick={onExecute}
                disabled={isExecuting}
                icon={isExecuting ? undefined : <Play size={14} />}
              >
                {isExecuting ? (
                  <>
                    <Spin size="small" />
                    Выполняется...
                  </>
                ) : (
                  "Выполнить"
                )}
              </Button>
              <Button onClick={onCancel}>Отменить</Button>
            </div>
          </>
        ) : (
          <div className={styles.noParameters}>
            <p className={styles.noParametersText}>
              У команды нет параметров — её можно выполнить сразу.
            </p>
            <Button
              type="primary"
              onClick={onExecute}
              disabled={isExecuting}
              icon={isExecuting ? undefined : <Play size={14} />}
            >
              {isExecuting ? (
                <>
                  <Spin size="small" />
                  Выполняется...
                </>
              ) : (
                "Выполнить"
              )}
            </Button>
          </div>
        )}
      </div>
    </section>
  );
};

const CommandSearch: React.FC<{
  searchQuery: string;
  onSearchChange: (query: string) => void;
  onClear: () => void;
  resultCount: number;
}> = ({ searchQuery, onSearchChange, onClear, resultCount }) => (
  <div className={styles.searchRow}>
    <Input
      prefix={<Search size={16} className={styles.searchIcon} />}
      placeholder="Поиск по названию или описанию"
      value={searchQuery}
      onChange={e => onSearchChange(e.target.value)}
      allowClear
      aria-label="Поиск команд"
    />
    {searchQuery && (
      <Button size="small" onClick={onClear} icon={<XCircle size={14} />}>
        Очистить
      </Button>
    )}
    {searchQuery && (
      <span className={styles.searchCount}>Найдено: {resultCount}</span>
    )}
  </div>
);

const DisplayModeToggle: React.FC<{
  displayMode: "list" | "grid";
  onModeChange: (mode: "list" | "grid") => void;
}> = ({ displayMode, onModeChange }) => (
  <Space.Compact>
    <Button
      type={displayMode === "list" ? "primary" : "default"}
      size="small"
      onClick={() => onModeChange("list")}
    >
      Список
    </Button>
    <Button
      type={displayMode === "grid" ? "primary" : "default"}
      size="small"
      onClick={() => onModeChange("grid")}
    >
      Сетка
    </Button>
  </Space.Compact>
);

const CommandsPage: React.FC = () => {
  const { showToast } = useToastModal();
  const [commandsService] = useState(() => new Commands(defaultApiConfig));
  const parametersPanelReference = useRef<HTMLDivElement>(null);

  const [state, setState] = useState<CommandsPageState>({
    userCommands: [],
    adminCommands: [],
    selectedCommand: null,
    commandParameters: [],
    parameterValues: {},
    isExecuting: false,
    error: "",
    isLoading: true,
    activeTab: "admin",
    displayMode: "grid",
    searchQuery: "",
    showParameters: false,
  });

  const updateState = useCallback((updates: Partial<CommandsPageState>) => {
    setState(previous => ({ ...previous, ...updates }));
  }, []);

  const [downloadJobId, setDownloadJobId] = useState("");
  const [downloadJobStatus, setDownloadJobStatus] = useState<any>(null);
  const [downloadJobError, setDownloadJobError] = useState("");
  const [isCheckingDownloadJob, setIsCheckingDownloadJob] = useState(false);

  const checkDownloadJob = async () => {
    if (!downloadJobId.trim()) return;
    setIsCheckingDownloadJob(true);
    setDownloadJobError("");
    try {
      const response = await fetch(
        `${defaultApiConfig.baseURL}/api/Commands/download-jobs/${encodeURIComponent(downloadJobId.trim())}`
      );
      const payload = await response.json();
      if (!payload?.success) {
        setDownloadJobStatus(null);
        setDownloadJobError(
          payload?.errorMessage ?? "Не удалось получить статус"
        );
        return;
      }
      setDownloadJobStatus(payload.data);
    } catch (error) {
      setDownloadJobStatus(null);
      setDownloadJobError("Ошибка при получении статуса");
    } finally {
      setIsCheckingDownloadJob(false);
    }
  };

  const cancelDownloadJob = async () => {
    if (!downloadJobId.trim()) return;
    setIsCheckingDownloadJob(true);
    setDownloadJobError("");
    try {
      const response = await fetch(
        `${defaultApiConfig.baseURL}/api/Commands/download-jobs/${encodeURIComponent(downloadJobId.trim())}/cancel`,
        { method: "POST" }
      );
      const payload = await response.json();
      if (!payload?.success) {
        setDownloadJobError(
          payload?.errorMessage ?? "Не удалось отменить задачу"
        );
        return;
      }
      setDownloadJobStatus(payload.data);
    } catch (error) {
      setDownloadJobError("Ошибка при отмене задачи");
    } finally {
      setIsCheckingDownloadJob(false);
    }
  };

  const loadCommands = useCallback(async () => {
    try {
      updateState({ isLoading: true, error: "" });

      const resultUser = await commandsService.commandsUserPlatformInfoList(
        Platform.Api
      );
      const adminResult = await commandsService.commandsAdminPlatformInfoList(
        Platform.Api
      );

      const userCommandsData = resultUser.data.data;
      const adminCommandsData = adminResult.data.data;

      updateState({
        userCommands: userCommandsData,
        adminCommands: adminCommandsData,
        isLoading: false,
      });
    } catch (error) {
      updateState({
        error: "Ошибка при загрузке команд: " + (error as Error).message,
        isLoading: false,
      });
    }
  }, [commandsService, updateState]);

  useEffect(() => {
    loadCommands();
  }, [loadCommands]);

  const filteredCommands = useMemo(() => {
    const allCommands =
      state.activeTab === "user" ? state.userCommands : state.adminCommands;

    if (!state.searchQuery) return allCommands;

    const query = state.searchQuery.toLowerCase();
    return allCommands.filter(
      command =>
        command.commandName.toLowerCase().includes(query) ||
        command.description.toLowerCase().includes(query)
    );
  }, [
    state.activeTab,
    state.userCommands,
    state.adminCommands,
    state.searchQuery,
  ]);

  const handleCommandSelect = async (command: BaseCommand) => {
    try {
      updateState({
        selectedCommand: command,
        parameterValues: {},
        error: "",
        showParameters: true,
      });

      const result = await commandsService.commandsParametersList(
        command.commandName
      );
      const parameters = result.data.data;
      updateState({ commandParameters: parameters });

      setTimeout(() => {
        if (!parametersPanelReference.current) {
          return;
        }

        const panelElement = parametersPanelReference.current;
        const panelRect = panelElement.getBoundingClientRect();
        const viewportHeight = window.innerHeight;

        if (panelRect.height > viewportHeight) {
          panelElement.scrollIntoView({
            behavior: "smooth",
            block: "start",
            inline: "nearest",
          });
        } else {
          panelElement.scrollIntoView({
            behavior: "smooth",
            block: "center",
            inline: "nearest",
          });
        }
      }, 100);
    } catch (error) {
      updateState({
        error:
          "Ошибка при загрузке параметров команды: " + (error as Error).message,
      });
    }
  };

  const handleParameterChange = (parameterName: string, value: string) => {
    updateState({
      parameterValues: {
        ...state.parameterValues,
        [parameterName]: value,
      },
    });
  };

  const buildCommandInput = (): string => {
    if (!state.selectedCommand || state.commandParameters.length === 0) {
      return "";
    }

    const inputParts: string[] = [];
    state.commandParameters.forEach(parameter => {
      const value =
        state.parameterValues[parameter.name] || parameter.defaultValue || "";
      if (value) {
        inputParts.push(value);
      }
    });

    return inputParts.join(" ");
  };

  const executeCommand = async () => {
    if (!state.selectedCommand) return;

    try {
      updateState({ isExecuting: true, error: "" });

      const input = buildCommandInput();
      const result = await commandsService.commandsExecuteCreate(
        state.selectedCommand.commandName,
        input
      );

      showToast(result.data);

      updateState({ isExecuting: false });
    } catch (error) {
      const errorMessage =
        "Ошибка при выполнении команды: " + (error as Error).message;

      showToast({ success: false, message: errorMessage });

      updateState({
        error: errorMessage,
        isExecuting: false,
      });
    }
  };

  const handleCancelCommand = () => {
    updateState({
      selectedCommand: null,
      parameterValues: {},
      commandParameters: [],
      showParameters: false,
    });
  };

  if (state.isLoading) {
    return (
      <div className={`page-container ${styles.page}`}>
        <div className={styles.loadingState}>
          <Spin size="large" />
          <p className={styles.mutedText}>Загрузка команд...</p>
        </div>
      </div>
    );
  }

  const currentCommands = filteredCommands;

  const tabItems = [
    {
      key: "user",
      label: `Пользовательские (${state.userCommands.length})`,
    },
    {
      key: "admin",
      label: `Админские (${state.adminCommands.length})`,
    },
  ];

  return (
    <div className={`page-container ${styles.page}`}>
      <header className={styles.header}>
        <div>
          <h1>Выполнение команд</h1>
          <p>Запуск команд MARS и просмотр их параметров.</p>
        </div>

        <DisplayModeToggle
          displayMode={state.displayMode}
          onModeChange={mode => updateState({ displayMode: mode })}
        />
      </header>

      {state.error && (
        <Alert type="error" message={state.error} className={styles.alert} />
      )}

      <Row gutter={16}>
        <Col lg={state.showParameters ? 16 : 24}>
          <CommandSearch
            searchQuery={state.searchQuery}
            onSearchChange={query => updateState({ searchQuery: query })}
            onClear={() => updateState({ searchQuery: "" })}
            resultCount={currentCommands.length}
          />

          <section className={styles.commandsPanel}>
            <Tabs
              activeKey={state.activeTab}
              onChange={key =>
                updateState({ activeTab: key as "user" | "admin" })
              }
              className={styles.tabs}
              items={tabItems}
            />

            {currentCommands.length > 0 ? (
              state.displayMode === "list" ? (
                <ListView
                  commands={currentCommands}
                  selectedCommand={state.selectedCommand}
                  onCommandSelect={handleCommandSelect}
                />
              ) : (
                <GridView
                  commands={currentCommands}
                  selectedCommand={state.selectedCommand}
                  onCommandSelect={handleCommandSelect}
                />
              )
            ) : (
              <div className={styles.emptyState}>
                <p className={styles.emptyTitle}>
                  {state.searchQuery
                    ? "Команды не найдены"
                    : "Нет доступных команд"}
                </p>
                <p className={styles.mutedText}>
                  {state.searchQuery
                    ? `По запросу «${state.searchQuery}» ничего не найдено.`
                    : `В данный момент нет ${state.activeTab === "user" ? "пользовательских" : "админских"} команд.`}
                </p>
              </div>
            )}
          </section>
        </Col>

        {state.showParameters && state.selectedCommand && (
          <Col lg={8}>
            <div
              ref={parametersPanelReference}
              className={styles.parametersSticky}
            >
              <CommandParameters
                command={state.selectedCommand}
                parameters={state.commandParameters}
                parameterValues={state.parameterValues}
                onParameterChange={handleParameterChange}
                onExecute={executeCommand}
                onCancel={handleCancelCommand}
                isExecuting={state.isExecuting}
              />
            </div>
          </Col>
        )}
      </Row>

      <section className={styles.jobPanel}>
        <h2 className={styles.jobTitle}>Download job</h2>
        <Space direction="vertical" style={{ width: "100%" }}>
          <Space.Compact style={{ width: "100%" }}>
            <Input
              placeholder="Job ID из стартового сообщения"
              value={downloadJobId}
              onChange={e => setDownloadJobId(e.target.value)}
              aria-label="Job ID"
            />
            <Button onClick={checkDownloadJob} loading={isCheckingDownloadJob}>
              Статус
            </Button>
            <Button
              danger
              onClick={cancelDownloadJob}
              loading={isCheckingDownloadJob}
            >
              Отмена
            </Button>
          </Space.Compact>
          {downloadJobError && (
            <Alert type="error" message={downloadJobError} />
          )}
          {downloadJobStatus && (
            <dl className={styles.jobStatus}>
              <div>
                <dt>Стадия</dt>
                <dd>{downloadJobStatus.stage}</dd>
              </div>
              <div>
                <dt>Статус</dt>
                <dd>{downloadJobStatus.status}</dd>
              </div>
              {downloadJobStatus.artifactSizeBytes > 0 && (
                <div>
                  <dt>Размер</dt>
                  <dd>
                    {(downloadJobStatus.artifactSizeBytes / 1000000).toFixed(2)}{" "}
                    МБ
                  </dd>
                </div>
              )}
              {downloadJobStatus.failureReason && (
                <div>
                  <dt>Ошибка</dt>
                  <dd>{downloadJobStatus.failureReason}</dd>
                </div>
              )}
            </dl>
          )}
        </Space>
      </section>
    </div>
  );
};

export default CommandsPage;
