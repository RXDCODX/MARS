import {
  Alert,
  Button,
  Checkbox,
  Input,
  InputNumber,
  Popconfirm,
  Switch,
} from "antd";
import { Save } from "lucide-react";
import { useId } from "react";

import type { ChannelRewardRecord } from "@/shared/api";

import type { RewardDraft } from "../rewardsState";
import {
  DEFAULT_REWARD_COLOR,
  formatCost,
  isValidRewardColor,
  isValidRewardTitle,
  REWARD_PROMPT_MAX_LENGTH,
  REWARD_TITLE_MAX_LENGTH,
} from "../rewardsState";
import styles from "../TwitchRewardsPage.module.scss";

interface RewardSettingsPanelProperties {
  reward: ChannelRewardRecord;
  dirty: boolean;
  isSaving: boolean;
  isBusy: boolean;
  error: string;
  isOutOfFilter: boolean;
  onChange: (patch: RewardDraft) => void;
  onSave: () => void;
  onDisable: () => void;
  onReset: () => void;
  onShowInFilter: () => void;
}

const RewardSettingsPanel: React.FC<RewardSettingsPanelProperties> = ({
  reward,
  dirty,
  isSaving,
  isBusy,
  error,
  isOutOfFilter,
  onChange,
  onSave,
  onDisable,
  onReset,
  onShowInFilter,
}) => {
  const headingId = useId();
  const enabledId = useId();
  const titleId = useId();
  const promptId = useId();
  const colorId = useId();
  const titleErrorId = useId();
  const colorErrorId = useId();

  const titleValid = isValidRewardTitle(reward.title);
  const colorValue = reward.backgroundColor ?? DEFAULT_REWARD_COLOR;
  const colorValid = isValidRewardColor(colorValue);
  const colorInputValue = isValidRewardColor(colorValue)
    ? colorValue
    : DEFAULT_REWARD_COLOR;
  const isValid = titleValid && colorValid;

  return (
    <section className={styles.panel} aria-labelledby={headingId}>
      <div className={styles.panelBody}>
        <header className={styles.panelHeader}>
          <h2 id={headingId} className={styles.panelTitle} title={reward.title}>
            {reward.title}
          </h2>
          <span
            className={styles.stateTag}
            data-state={reward.isEnabled ? "on" : "off"}
          >
            <span className={styles.statusDot} aria-hidden="true" />
            {reward.isEnabled ? "Включена" : "Выключена"}
          </span>
        </header>

        {reward.prompt ? (
          <p className={styles.prompt}>{reward.prompt}</p>
        ) : (
          <p className={styles.promptMuted}>Без промпта</p>
        )}

        <dl className={styles.details}>
          <div>
            <dt>Стоимость</dt>
            <dd>{formatCost(reward.cost)} баллов</dd>
          </div>
          <div>
            <dt>Ввод от зрителя</dt>
            <dd>{reward.isUserInputRequired ? "Требуется" : "Не требуется"}</dd>
          </div>
          <div className={styles.detailWide}>
            <dt>ID на Twitch</dt>
            <dd className={styles.mono}>{reward.twitchRewardId || "—"}</dd>
          </div>
        </dl>

        {isOutOfFilter ? (
          <Alert
            type="info"
            showIcon
            title="Награда не входит в текущую выборку"
            description="Поиск или фильтр скрывают её из списка, но изменения можно сохранить."
            action={
              <Button size="small" onClick={onShowInFilter}>
                Показать
              </Button>
            }
          />
        ) : undefined}

        {error ? (
          <Alert
            type="error"
            showIcon
            title={error}
            className={styles.panelAlert}
          />
        ) : undefined}

        <div className={styles.field}>
          <label htmlFor={titleId} className={styles.fieldLabel}>
            Название
          </label>
          <Input
            id={titleId}
            value={reward.title}
            maxLength={REWARD_TITLE_MAX_LENGTH}
            showCount
            status={titleValid ? undefined : "error"}
            aria-invalid={!titleValid}
            aria-describedby={titleValid ? undefined : titleErrorId}
            onChange={event => onChange({ title: event.target.value })}
          />
          {titleValid ? undefined : (
            <p id={titleErrorId} className={styles.fieldError} role="alert">
              Название не может быть пустым или длиннее{" "}
              {REWARD_TITLE_MAX_LENGTH} символов.
            </p>
          )}
        </div>

        <div className={styles.field}>
          <label htmlFor={promptId} className={styles.fieldLabel}>
            Описание
          </label>
          <Input.TextArea
            id={promptId}
            value={reward.prompt ?? ""}
            maxLength={REWARD_PROMPT_MAX_LENGTH}
            showCount
            rows={3}
            onChange={event => onChange({ prompt: event.target.value })}
          />
        </div>

        <div className={styles.field}>
          <label htmlFor={colorId} className={styles.fieldLabel}>
            Цвет награды
          </label>
          <div className={styles.colorRow}>
            <input
              id={colorId}
              type="color"
              className={styles.colorInput}
              value={colorInputValue}
              aria-invalid={!colorValid}
              aria-describedby={colorValid ? undefined : colorErrorId}
              onChange={event =>
                onChange({ backgroundColor: event.target.value.toUpperCase() })
              }
            />
            <span className={styles.colorValue} aria-hidden="true">
              {colorValue.toUpperCase()}
            </span>
          </div>
          {colorValid ? undefined : (
            <p id={colorErrorId} className={styles.fieldError} role="alert">
              Цвет должен быть в формате #RRGGBB.
            </p>
          )}
        </div>

        <div className={styles.switchRow}>
          <label htmlFor={enabledId}>Награда включена</label>
          <Switch
            id={enabledId}
            checked={reward.isEnabled}
            onChange={checked => onChange({ isEnabled: checked })}
          />
        </div>

        <fieldset className={styles.fieldset}>
          <legend>Ограничения</legend>

          <div className={styles.limitRow}>
            <Checkbox
              checked={reward.isMaxPerStreamEnabled}
              onChange={event =>
                onChange({ isMaxPerStreamEnabled: event.target.checked })
              }
            >
              Лимит на стрим
            </Checkbox>
            <InputNumber
              value={reward.maxPerStream}
              onChange={value => onChange({ maxPerStream: value })}
              disabled={!reward.isMaxPerStreamEnabled}
              min={1}
              placeholder="Без ограничения"
              aria-label="Максимум наград за стрим"
            />
          </div>

          <div className={styles.limitRow}>
            <Checkbox
              checked={reward.isMaxPerUserPerStreamEnabled}
              onChange={event =>
                onChange({
                  isMaxPerUserPerStreamEnabled: event.target.checked,
                })
              }
            >
              Лимит на пользователя
            </Checkbox>
            <InputNumber
              value={reward.maxPerUserPerStream}
              onChange={value => onChange({ maxPerUserPerStream: value })}
              disabled={!reward.isMaxPerUserPerStreamEnabled}
              min={1}
              placeholder="Без ограничения"
              aria-label="Максимум наград на пользователя за стрим"
            />
          </div>

          <div className={styles.limitRow}>
            <Checkbox
              checked={reward.isGlobalCooldownEnabled}
              onChange={event =>
                onChange({
                  isGlobalCooldownEnabled: event.target.checked,
                })
              }
            >
              Cooldown между выдачами
            </Checkbox>
            <InputNumber
              value={reward.globalCooldownSeconds}
              onChange={value => onChange({ globalCooldownSeconds: value })}
              disabled={!reward.isGlobalCooldownEnabled}
              min={0}
              placeholder="0"
              suffix="сек"
              aria-label="Cooldown в секундах"
            />
          </div>

          <Checkbox
            checked={reward.shouldRedemptionsSkipRequestQueue}
            onChange={event =>
              onChange({
                shouldRedemptionsSkipRequestQueue: event.target.checked,
              })
            }
          >
            Пропускать очередь запросов
          </Checkbox>
        </fieldset>
      </div>

      <footer className={styles.panelFooter}>
        <span className={styles.dirtyNote} aria-live="polite">
          {dirty ? "Есть несохранённые изменения" : ""}
        </span>
        <div className={styles.panelActions}>
          <Button onClick={onReset} disabled={!dirty || isBusy}>
            Сбросить
          </Button>
          <Popconfirm
            title="Отключить награду?"
            description={`«${reward.title}» перестанет выдаваться зрителям после синхронизации.`}
            okText="Отключить"
            cancelText="Отмена"
            okButtonProps={{ danger: true }}
            onConfirm={onDisable}
            disabled={!reward.isEnabled || isBusy}
          >
            <Button danger disabled={!reward.isEnabled || isBusy}>
              Отключить
            </Button>
          </Popconfirm>
          <Button
            type="primary"
            onClick={onSave}
            loading={isSaving}
            disabled={!dirty || isBusy || !isValid}
          >
            <Save size={16} aria-hidden="true" />
            Сохранить
          </Button>
        </div>
      </footer>
    </section>
  );
};

export default RewardSettingsPanel;
