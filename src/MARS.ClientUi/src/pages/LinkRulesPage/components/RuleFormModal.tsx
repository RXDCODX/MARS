import {
  Alert,
  Badge,
  Button,
  Checkbox,
  Input,
  InputNumber,
  Modal,
  Radio,
  Select,
  Switch,
} from "antd";
import { Plus, X } from "lucide-react";
import { useCallback, useMemo, useState } from "react";

import type {
  LinkRuleAction,
  LinkRuleChatRefDto,
  LinkRuleChatScope,
  LinkRuleDto,
  LinkRulePlatform,
  LinkRuleSaveRequest,
  VariableDto,
} from "@/shared/api/manual/linkRules";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";

import {
  ACTION_OPTIONS,
  CHAT_SCOPE_LABELS,
  CHAT_SCOPE_OPTIONS,
  type LinkRulesClients,
  PLATFORM_LABELS,
  PLATFORM_OPTIONS,
} from "../linkRulesUi";
import { ChatPickerModal } from "./ChatPickerModal";
import { ReplacementField } from "./ReplacementField";

interface RuleFormModalProperties {
  rule?: LinkRuleDto;
  defaultOrder: number;
  clients: LinkRulesClients;
  onClose: () => void;
  /**
   * Отказ сохранения приходит исключением: страница не показывает его тостом,
   * а модалка рендерит текст у формы — одно сообщение на одно действие.
   */
  onSubmit: (request: LinkRuleSaveRequest) => Promise<void>;
}

interface PreviewResult {
  platform: LinkRulePlatform;
  links: string[];
  changed: boolean;
}

type VariableCatalog = Partial<Record<LinkRulePlatform, VariableDto[]>>;

export const RuleFormModal = ({
  rule,
  defaultOrder,
  clients,
  onClose,
  onSubmit,
}: RuleFormModalProperties) => {
  const [name, setName] = useState(rule?.name ?? "");
  const [order, setOrder] = useState(rule?.order ?? defaultOrder);
  const [pattern, setPattern] = useState(rule?.pattern ?? "");
  const [replacement, setReplacement] = useState(rule?.replacement ?? "");
  const [action, setAction] = useState<LinkRuleAction>(rule?.action ?? "Reply");
  const [platforms, setPlatforms] = useState<LinkRulePlatform[]>(
    rule ? [...rule.platforms] : ["Telegram"]
  );
  const [chatScope, setChatScope] = useState<LinkRuleChatScope>(
    rule?.chatScope ?? "All"
  );
  const [ignoreBots, setIgnoreBots] = useState(rule?.ignoreBots ?? false);
  const [chats, setChats] = useState<LinkRuleChatRefDto[]>(
    rule ? rule.chats.map(chat => ({ ...chat })) : []
  );

  const [saving, setSaving] = useState(false);
  const [formError, setFormError] = useState("");
  const [validationErrors, setValidationErrors] = useState<string[]>([]);
  const [pickerOpen, setPickerOpen] = useState(false);

  const [previewText, setPreviewText] = useState("");
  const [previewing, setPreviewing] = useState(false);
  const [previewError, setPreviewError] = useState("");
  const [previewResults, setPreviewResults] = useState<PreviewResult[]>([]);

  const {
    data: variableCatalog,
    loading: variablesLoading,
    error: variablesError,
  } = useAsyncResource<VariableCatalog>(
    async signal => {
      const [telegram, discord] = await Promise.all([
        clients.telegram.telegramLinkRulesVariablesList({ signal }),
        clients.discord.discordLinkRulesVariablesList({ signal }),
      ]);

      return {
        Telegram: telegram.data.data ?? [],
        Discord: discord.data.data ?? [],
      };
    },
    [clients]
  );

  const variableEntries = useMemo(
    () =>
      platforms.flatMap(platform =>
        (variableCatalog?.[platform] ?? []).map(variable => ({
          ...variable,
          platform,
        }))
      ),
    [platforms, variableCatalog]
  );

  const knownVariables = useMemo(() => {
    // Пересечение каталогов: обработчик молча пропустит правило на платформе,
    // которой переменная не известна, поэтому «зелёной» она быть не должна.
    const [first, ...rest] = platforms.map(
      platform =>
        new Set(
          (variableCatalog?.[platform] ?? []).map(variable => variable.name)
        )
    );

    if (!first) {
      return new Set<string>();
    }

    return new Set(
      [...first].filter(name => rest.every(names => names.has(name)))
    );
  }, [platforms, variableCatalog]);

  const foreignVariableWarnings = useMemo(() => {
    const warnings = new Map<string, string>();
    if (!variableCatalog) {
      return warnings;
    }

    const owners = new Map<string, LinkRulePlatform[]>();
    for (const variable of variableEntries) {
      owners.set(variable.name, [
        ...(owners.get(variable.name) ?? []),
        variable.platform,
      ]);
    }

    for (const [variableName, available] of owners) {
      const missing = platforms.filter(
        platform => !available.includes(platform)
      );
      if (missing.length === 0) {
        continue;
      }

      const knownPlatform = PLATFORM_LABELS[available[0]];
      const missingPlatforms = missing
        .map(platform => PLATFORM_LABELS[platform])
        .join(", ");
      warnings.set(
        variableName,
        `{${variableName}} есть только у ${knownPlatform} — на ${missingPlatforms} правило будет пропущено`
      );
    }

    return warnings;
  }, [platforms, variableCatalog, variableEntries]);

  const handlePlatformsChange = useCallback((next: LinkRulePlatform[]) => {
    setPlatforms(next);
    setChats(previous => previous.filter(chat => next.includes(chat.platform)));
  }, []);

  const handleInsertVariable = useCallback((variableName: string) => {
    const token = `{${variableName}}`;
    setReplacement(previous =>
      previous.length === 0 ? token : `${previous} ${token}`
    );
  }, []);

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    setFormError("");
    setValidationErrors([]);

    const trimmedName = name.trim();

    if (!trimmedName) {
      setFormError("Укажите название правила");
      return;
    }

    if (!pattern.trim()) {
      setValidationErrors(["Укажите regex-шаблон ссылки"]);
      return;
    }

    if (platforms.length === 0) {
      setFormError("Выберите хотя бы одну платформу");
      return;
    }

    setSaving(true);
    try {
      const validation = await clients.rules.linkRulesValidate({
        pattern,
        replacement,
      });
      const result = validation.data.data;

      if (!result || !result.isValid) {
        setValidationErrors(
          result && result.errors.length > 0
            ? result.errors
            : ["Шаблон не прошёл проверку"]
        );
        return;
      }

      await onSubmit({
        name: trimmedName,
        order,
        isEnabled: rule?.isEnabled ?? true,
        pattern,
        replacement,
        action,
        platforms,
        chatScope,
        ignoreBots,
        chats,
      });
    } catch (error_) {
      setFormError(messageOf(error_, "Не удалось сохранить правило"));
    } finally {
      setSaving(false);
    }
  };

  const handlePreview = async () => {
    setPreviewError("");
    setPreviewResults([]);

    if (!previewText.trim()) {
      setPreviewError("Введите пример сообщения");
      return;
    }

    if (!pattern.trim()) {
      setPreviewError("Сначала укажите regex-шаблон");
      return;
    }

    if (platforms.length === 0) {
      setPreviewError("Выберите хотя бы одну платформу");
      return;
    }

    setPreviewing(true);
    try {
      const request = { pattern, replacement, text: previewText };
      const responses = await Promise.all(
        platforms.map(platform =>
          platform === "Telegram"
            ? clients.telegram.telegramLinkRulesPreviewCreate(request)
            : clients.discord.discordLinkRulesPreviewCreate(request)
        )
      );

      setPreviewResults(
        platforms.map((platform, index) => {
          const payload = responses[index].data.data ?? {
            links: [],
            changed: false,
          };
          return { platform, links: payload.links, changed: payload.changed };
        })
      );
    } catch (error_) {
      setPreviewError(
        messageOf(error_, "Не удалось проверить пример сообщения")
      );
    } finally {
      setPreviewing(false);
    }
  };

  return (
    <Modal
      open
      onCancel={onClose}
      title={rule ? "Изменить правило" : "Новое правило"}
      // eslint-disable-next-line unicorn/no-null -- AntD: null убирает кнопки футера
      footer={null}
      centered
      width={720}
      data-testid="rule-form-modal"
    >
      {formError && <Alert type="error" className="mb-3" message={formError} />}

      <form onSubmit={handleSubmit}>
        <div className="grid grid-cols-[repeat(auto-fit,minmax(220px,1fr))] gap-3">
          <div>
            <label
              htmlFor="link-rule-name"
              className="mb-1 block text-sm font-medium"
            >
              Название
            </label>
            <Input
              id="link-rule-name"
              value={name}
              onChange={event => setName(event.target.value)}
              placeholder="Например: YouTube-ссылки"
            />
          </div>

          <div>
            <label
              htmlFor="link-rule-order"
              className="mb-1 block text-sm font-medium"
            >
              Порядок
            </label>
            <InputNumber
              id="link-rule-order"
              value={order}
              min={0}
              className="w-full"
              onChange={value => setOrder(value ?? 0)}
            />
          </div>
        </div>

        <div className="mt-3">
          <label
            htmlFor="link-rule-pattern"
            className="mb-1 block text-sm font-medium"
          >
            Regex-шаблон ссылки
          </label>
          <Input
            id="link-rule-pattern"
            value={pattern}
            spellCheck={false}
            className="font-mono"
            aria-invalid={validationErrors.length > 0}
            aria-describedby={
              validationErrors.length > 0
                ? "link-rule-pattern-errors"
                : undefined
            }
            onChange={event => setPattern(event.target.value)}
            placeholder="https?://(?:www\.)?example\.com/\S+"
          />
          {validationErrors.length > 0 && (
            <ul
              id="link-rule-pattern-errors"
              role="alert"
              className="mt-1 list-disc pl-5 text-xs text-red-600"
            >
              {validationErrors.map(error => (
                <li key={error}>{error}</li>
              ))}
            </ul>
          )}
        </div>

        <div className="mt-3">
          <label
            htmlFor="link-rule-replacement"
            className="mb-1 block text-sm font-medium"
          >
            Замена
          </label>
          <ReplacementField
            id="link-rule-replacement"
            value={replacement}
            knownVariables={knownVariables}
            foreignWarnings={foreignVariableWarnings}
            placeholder="Текст с {переменными}, например {url}"
            describedBy="link-rule-variables-hint"
            onChange={setReplacement}
          />
          <div
            id="link-rule-variables-hint"
            className="mt-2 text-xs text-[var(--site-text-secondary)]"
          >
            {variablesLoading ? (
              "Загрузка переменных..."
            ) : variablesError ? (
              `Список переменных недоступен: ${messageOf(variablesError, "ошибка загрузки")}`
            ) : variableEntries.length === 0 ? (
              "Для выбранных платформ переменных нет."
            ) : (
              <ul className="max-h-40 space-y-1 overflow-y-auto">
                {variableEntries.map(variable => (
                  <li
                    key={`${variable.platform}:${variable.name}`}
                    className="flex flex-wrap items-baseline gap-x-2 gap-y-0.5"
                  >
                    <code className="rounded bg-[var(--site-hover-bg)] px-1 font-mono">
                      {`{${variable.name}}`}
                    </code>
                    <span className="text-[var(--site-text-tertiary)]">
                      {PLATFORM_LABELS[variable.platform]}
                    </span>
                    <span>{variable.description}</span>
                    <span className="text-[var(--site-text-tertiary)]">
                      пример: {variable.example}
                    </span>
                    <Button
                      size="small"
                      type="link"
                      aria-label={`Вставить переменную ${variable.name}`}
                      onClick={() => handleInsertVariable(variable.name)}
                    >
                      Вставить
                    </Button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>

        <div className="mt-3 grid grid-cols-[repeat(auto-fit,minmax(220px,1fr))] gap-3">
          <div>
            <label
              htmlFor="link-rule-action"
              className="mb-1 block text-sm font-medium"
            >
              Действие
            </label>
            <Select<LinkRuleAction>
              id="link-rule-action"
              className="w-full"
              value={action}
              options={ACTION_OPTIONS}
              onChange={setAction}
            />
          </div>

          <div>
            <span className="mb-1 flex items-center gap-2 text-sm font-medium">
              Игнорировать ботов
              <Switch
                checked={ignoreBots}
                aria-label="Игнорировать ботов"
                onChange={setIgnoreBots}
              />
            </span>
            <p className="m-0 text-xs text-[var(--site-text-tertiary)]">
              Правило не сработает на сообщения ботов.
            </p>
          </div>
        </div>

        <fieldset className="mt-3 border-0 p-0">
          <legend className="mb-1 text-sm font-medium">Платформы</legend>
          <Checkbox.Group
            options={PLATFORM_OPTIONS}
            value={platforms}
            onChange={values =>
              handlePlatformsChange(values as LinkRulePlatform[])
            }
          />
        </fieldset>

        <fieldset className="mt-3 border-0 p-0">
          <legend className="mb-1 text-sm font-medium">Область чатов</legend>
          <Radio.Group
            value={chatScope}
            options={CHAT_SCOPE_OPTIONS}
            onChange={event =>
              setChatScope(event.target.value as LinkRuleChatScope)
            }
          />
        </fieldset>

        {chatScope !== "All" && (
          <div className="mt-3 rounded-lg border border-[var(--site-border-primary)] p-3">
            <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
              <span className="text-sm font-medium">
                {CHAT_SCOPE_LABELS[chatScope]}: выбрано {chats.length}
              </span>
              <Button
                size="small"
                icon={<Plus size={14} aria-hidden="true" />}
                disabled={platforms.length === 0}
                onClick={() => setPickerOpen(true)}
              >
                Добавить чат
              </Button>
            </div>

            {platforms.length === 0 ? (
              <p className="m-0 text-xs text-[var(--site-text-tertiary)]">
                Сначала выберите платформу.
              </p>
            ) : chats.length === 0 ? (
              <p className="m-0 text-xs text-[var(--site-text-tertiary)]">
                Чаты не выбраны — правило не сработает ни в одном чате.
              </p>
            ) : (
              <ul className="m-0 flex list-none flex-col gap-1 p-0">
                {chats.map(chat => (
                  <li
                    key={`${chat.platform}:${chat.externalId}`}
                    className="flex items-center gap-2 text-sm"
                  >
                    <Badge
                      color={chat.platform === "Telegram" ? "blue" : "purple"}
                    >
                      {PLATFORM_LABELS[chat.platform]}
                    </Badge>
                    <span className="min-w-0 flex-1 truncate">
                      {chat.title}
                    </span>
                    <Button
                      size="small"
                      type="text"
                      aria-label={`Убрать чат ${chat.title}`}
                      icon={<X size={14} aria-hidden="true" />}
                      onClick={() =>
                        setChats(previous =>
                          previous.filter(
                            item =>
                              !(
                                item.platform === chat.platform &&
                                item.externalId === chat.externalId
                              )
                          )
                        )
                      }
                    />
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}

        <section
          aria-labelledby="link-rule-preview-title"
          className="mt-4 border-t border-[var(--site-border-primary)] pt-3"
        >
          <h4
            id="link-rule-preview-title"
            className="mt-0 mb-2 text-[15px] font-semibold"
          >
            Предпросмотр
          </h4>

          <label
            htmlFor="link-rule-preview-text"
            className="mb-1 block text-sm font-medium"
          >
            Пример сообщения
          </label>
          <Input.TextArea
            id="link-rule-preview-text"
            rows={2}
            value={previewText}
            onChange={event => setPreviewText(event.target.value)}
            placeholder="Сообщение со ссылкой, которое отправит зритель"
          />

          <div className="mt-2">
            <Button onClick={() => void handlePreview()} loading={previewing}>
              Проверить
            </Button>
          </div>

          {previewError && (
            <Alert type="error" className="mt-2" message={previewError} />
          )}

          {previewResults.map(result => (
            <div key={result.platform} className="mt-2 text-sm">
              <div className="flex items-center gap-2">
                <strong>{PLATFORM_LABELS[result.platform]}</strong>
                <Badge color={result.changed ? "green" : "default"}>
                  {result.changed ? "Изменено" : "Без изменений"}
                </Badge>
              </div>
              {result.links.length === 0 ? (
                <p className="m-0 text-xs text-[var(--site-text-tertiary)]">
                  Ссылок не найдено
                </p>
              ) : (
                <ul className="mt-1 mb-0 list-disc pl-5">
                  {result.links.map(link => (
                    <li key={link}>
                      <code className="font-mono text-xs">{link}</code>
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ))}
        </section>

        <div className="mt-4 flex justify-end gap-2">
          <Button type="default" onClick={onClose} disabled={saving}>
            Отмена
          </Button>
          <Button type="primary" htmlType="submit" loading={saving}>
            Сохранить
          </Button>
        </div>
      </form>

      {pickerOpen && (
        <ChatPickerModal
          platforms={platforms}
          selected={chats}
          clients={clients}
          onClose={() => setPickerOpen(false)}
          onConfirm={nextChats => {
            setChats(nextChats);
            setPickerOpen(false);
          }}
        />
      )}
    </Modal>
  );
};
