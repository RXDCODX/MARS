import { Button, Flex, Form, Input, InputNumber, Select, Switch } from "antd";
import {
  cloneElement,
  type CSSProperties,
  type ReactElement,
  type ReactNode,
} from "react";

import { ApiMediaInfo, MediaAlertPriority } from "@/shared/api";

import type { MediaInfoFieldErrors } from "./mediaInfoPageHelpers";
import {
  mediaInfoFileTypes,
  mediaInfoPriorities,
} from "./mediaInfoPageHelpers";
import { mediaInfoSectionIds } from "./mediaInfoSections";

type Properties = {
  formData: ApiMediaInfo;
  onChange: (path: string, value: unknown) => void;
  onGenerateRewardId: () => void;
  onClearRewardId: () => void;
  onFileSelected: (file: File | null) => void;
  helpText?: string;
  fieldErrors?: MediaInfoFieldErrors;
};

interface FormFieldProperties {
  id: string;
  label: string;
  required?: boolean;
  error?: string;
  help?: ReactNode;
  style?: CSSProperties;
  children: ReactElement;
}

const FormField: React.FC<FormFieldProperties> = ({
  id,
  label,
  required = false,
  error,
  help,
  style,
  children,
}) => {
  const a11yProps = {
    id,
    "aria-invalid": error ? true : undefined,
    "aria-describedby": error ? `${id}-error` : undefined,
    "aria-required": required || undefined,
  };

  return (
    <Form.Item
      label={label}
      htmlFor={id}
      layout="vertical"
      style={style}
      required={required}
      validateStatus={error ? "error" : undefined}
      help={error ? <span id={`${id}-error`}>{error}</span> : help}
    >
      {cloneElement(
        children as unknown as ReactElement<Record<string, unknown>>,
        a11yProps
      )}
    </Form.Item>
  );
};

export const MediaInfoFormSections: React.FC<Properties> = ({
  formData,
  onChange,
  onGenerateRewardId,
  onClearRewardId,
  onFileSelected,
  helpText,
  fieldErrors = {},
}) => (
  <Flex vertical gap={18} data-testid="media-info-form-sections">
    <section
      className="form-section-card"
      id={mediaInfoSectionIds.basic}
      aria-labelledby={`${mediaInfoSectionIds.basic}-title`}
      tabIndex={-1}
    >
      <div className="section-heading">
        <h2 id={`${mediaInfoSectionIds.basic}-title`}>Основные данные</h2>
        <p>Название, триггер и сам текст алерта.</p>
      </div>

      <Flex gap={14} wrap="wrap">
        <FormField
          id="input-display-name"
          label="Отображаемое имя"
          required
          error={fieldErrors["metaInfo.displayName"]}
          style={{ flex: 1, minWidth: 200 }}
        >
          <Input
            value={formData.metaInfo.displayName}
            onChange={event =>
              onChange("metaInfo.displayName", event.target.value)
            }
            placeholder="Например: Welcome clip"
            data-testid="input-display-name"
          />
        </FormField>

        <FormField
          id="input-trigger-word"
          label="Триггер"
          style={{ flex: 1, minWidth: 200 }}
        >
          <Input
            value={formData.textInfo.triggerWord ?? ""}
            onChange={event =>
              onChange("textInfo.triggerWord", event.target.value)
            }
            placeholder="Команда или слово"
            data-testid="input-trigger-word"
          />
        </FormField>
      </Flex>

      <FormField id="input-alert-text" label="Текст алерта">
        <Input.TextArea
          value={formData.textInfo.text ?? ""}
          onChange={event => onChange("textInfo.text", event.target.value)}
          rows={4}
          placeholder="Текст, который увидит зритель"
          data-testid="input-alert-text"
        />
      </FormField>

      <Flex gap={14} wrap="wrap">
        <FormField
          id="input-text-color"
          label="Цвет текста"
          style={{ flex: 1, minWidth: 160 }}
        >
          <Input
            value={formData.textInfo.textColor ?? ""}
            onChange={event =>
              onChange("textInfo.textColor", event.target.value)
            }
            placeholder="#ffffff"
            data-testid="input-text-color"
          />
        </FormField>

        <FormField
          id="input-keywords-color"
          label="Цвет ключевых слов"
          style={{ flex: 1, minWidth: 160 }}
        >
          <Input
            value={formData.textInfo.keyWordsColor ?? ""}
            onChange={event =>
              onChange("textInfo.keyWordsColor", event.target.value)
            }
            placeholder="#f7c948"
            data-testid="input-keywords-color"
          />
        </FormField>

        <FormField
          id="input-keyword-delimiter"
          label="Разделитель ключевых слов"
          style={{ flex: 1, minWidth: 160 }}
        >
          <Input
            value={formData.textInfo.keyWordSybmolDelimiter ?? ""}
            onChange={event =>
              onChange("textInfo.keyWordSybmolDelimiter", event.target.value)
            }
            placeholder="#"
            maxLength={1}
            data-testid="input-keyword-delimiter"
          />
        </FormField>
      </Flex>
    </section>

    <section
      className="form-section-card reward-card"
      id={mediaInfoSectionIds.reward}
      aria-labelledby={`${mediaInfoSectionIds.reward}-title`}
    >
      <div className="section-heading">
        <h2 id={`${mediaInfoSectionIds.reward}-title`}>Своя награда</h2>
        <p>Привяжи Twitch reward или сгенерируй новый идентификатор.</p>
      </div>

      <div className="reward-state">
        <span
          className={`reward-pill ${formData.metaInfo.twitchGuid ? "linked" : "empty"}`}
        >
          {formData.metaInfo.twitchGuid
            ? "Награда привязана"
            : "Награда не привязана"}
        </span>
        <span className="reward-hint">
          {formData.metaInfo.twitchGuid
            ? formData.metaInfo.twitchGuid
            : "Сейчас можно добавить свой reward id"}
        </span>
      </div>

      <Flex gap={14} wrap="wrap">
        <FormField
          id="input-reward-id"
          label="Reward ID"
          style={{ flex: 1, minWidth: 200 }}
        >
          <Input
            value={formData.metaInfo.twitchGuid ?? ""}
            onChange={event =>
              onChange(
                "metaInfo.twitchGuid",
                event.target.value.trim() ? event.target.value : undefined
              )
            }
            placeholder="UUID кастомной награды"
            data-testid="input-reward-id"
          />
        </FormField>

        <FormField
          id="input-points-cost"
          label="Стоимость"
          style={{ flex: 1, minWidth: 200 }}
        >
          <InputNumber
            value={formData.metaInfo.twitchPointsCost}
            onChange={value => {
              if (value !== null) {
                onChange("metaInfo.twitchPointsCost", value);
              }
            }}
            style={{ width: "100%" }}
            data-testid="input-points-cost"
          />
        </FormField>
      </Flex>

      <Flex gap={12} wrap="wrap" className="reward-actions">
        <Button
          type="default"
          onClick={onGenerateRewardId}
          data-testid="button-new-reward"
        >
          Сгенерировать новый reward id
        </Button>
        <Button onClick={onClearRewardId} data-testid="button-clear-reward">
          Очистить привязку
        </Button>
      </Flex>
    </section>

    <section
      className="form-section-card"
      id={mediaInfoSectionIds.file}
      aria-labelledby={`${mediaInfoSectionIds.file}-title`}
    >
      <div className="section-heading">
        <h2 id={`${mediaInfoSectionIds.file}-title`}>Файл</h2>
      </div>

      <Flex gap={14} wrap="wrap">
        <FormField
          id="input-file-name"
          label="Имя файла"
          required
          error={fieldErrors["fileInfo.fileName"]}
          style={{ flex: 1, minWidth: 200 }}
        >
          <Input
            value={formData.fileInfo.fileName}
            onChange={event =>
              onChange("fileInfo.fileName", event.target.value)
            }
            data-testid="input-file-name"
          />
        </FormField>

        <FormField
          id="input-file-extension"
          label="Расширение"
          required
          error={fieldErrors["fileInfo.extension"]}
          style={{ flex: 1, minWidth: 200 }}
        >
          <Input
            value={formData.fileInfo.extension}
            onChange={event =>
              onChange("fileInfo.extension", event.target.value)
            }
            data-testid="input-file-extension"
          />
        </FormField>
      </Flex>

      <FormField
        id="input-file-path"
        label="Путь к файлу"
        required
        error={fieldErrors["fileInfo.filePath"]}
      >
        <Input
          value={formData.fileInfo.filePath}
          onChange={event => onChange("fileInfo.filePath", event.target.value)}
          placeholder="/Alerts/uploaded_mems/..."
          data-testid="input-file-path"
        />
      </FormField>

      <FormField id="input-file-upload" label="Загрузить файл" help={helpText}>
        <input
          type="file"
          data-testid="input-file-upload"
          onChange={event => {
            const file = event.target.files && event.target.files[0];
            if (file) {
              onFileSelected(file);
            }

            if (event.target) {
              event.target.value = "";
            }
          }}
        />
      </FormField>

      <Flex gap={14} wrap="wrap">
        <FormField
          id="select-file-type"
          label="Тип файла"
          style={{ flex: 1, minWidth: 160 }}
        >
          <Select
            value={formData.fileInfo.type}
            onChange={value => onChange("fileInfo.type", value)}
            options={mediaInfoFileTypes.map(type => ({
              label: type,
              value: type,
            }))}
            data-testid="select-file-type"
          />
        </FormField>

        <FormField
          id="select-local-file"
          label="Локальный файл"
          style={{ flex: 1, minWidth: 160 }}
        >
          <Select
            value={formData.fileInfo.isLocalFile ? "true" : "false"}
            onChange={value =>
              onChange("fileInfo.isLocalFile", value === "true")
            }
            options={[
              { label: "Да", value: "true" },
              { label: "Нет", value: "false" },
            ]}
            data-testid="select-local-file"
          />
        </FormField>
      </Flex>
    </section>

    <section
      className="form-section-card"
      id={mediaInfoSectionIds.position}
      aria-labelledby={`${mediaInfoSectionIds.position}-title`}
    >
      <div className="section-heading">
        <h2 id={`${mediaInfoSectionIds.position}-title`}>Позиция и размер</h2>
        <p>Координаты, масштаб и флаги поведения.</p>
      </div>

      <Flex gap={14} wrap="wrap">
        <FormField
          id="input-x-coordinate"
          label="X"
          style={{ flex: 1, minWidth: 120 }}
        >
          <InputNumber
            value={formData.positionInfo.xCoordinate}
            onChange={value => {
              if (value !== null) {
                onChange("positionInfo.xCoordinate", value);
              }
            }}
            style={{ width: "100%" }}
            data-testid="input-x-coordinate"
          />
        </FormField>

        <FormField
          id="input-y-coordinate"
          label="Y"
          style={{ flex: 1, minWidth: 120 }}
        >
          <InputNumber
            value={formData.positionInfo.yCoordinate}
            onChange={value => {
              if (value !== null) {
                onChange("positionInfo.yCoordinate", value);
              }
            }}
            style={{ width: "100%" }}
            data-testid="input-y-coordinate"
          />
        </FormField>

        <FormField
          id="input-width"
          label="Ширина"
          style={{ flex: 1, minWidth: 120 }}
        >
          <InputNumber
            value={formData.positionInfo.width}
            onChange={value => {
              if (value !== null) {
                onChange("positionInfo.width", value);
              }
            }}
            style={{ width: "100%" }}
            data-testid="input-width"
          />
        </FormField>

        <FormField
          id="input-height"
          label="Высота"
          style={{ flex: 1, minWidth: 120 }}
        >
          <InputNumber
            value={formData.positionInfo.height}
            onChange={value => {
              if (value !== null) {
                onChange("positionInfo.height", value);
              }
            }}
            style={{ width: "100%" }}
            data-testid="input-height"
          />
        </FormField>
      </Flex>

      <Flex gap={14} wrap="wrap">
        <FormField
          id="input-rotation"
          label="Поворот"
          style={{ flex: 1, minWidth: 160 }}
        >
          <InputNumber
            value={formData.positionInfo.rotation}
            onChange={value => {
              if (value !== null) {
                onChange("positionInfo.rotation", value);
              }
            }}
            style={{ width: "100%" }}
            data-testid="input-rotation"
          />
        </FormField>

        <FormField
          id="select-random-coordinates"
          label="Рандомные координаты"
          style={{ flex: 1, minWidth: 160 }}
        >
          <Select
            value={formData.positionInfo.randomCoordinates ? "true" : "false"}
            onChange={value =>
              onChange("positionInfo.randomCoordinates", value === "true")
            }
            options={[
              { label: "Да", value: "true" },
              { label: "Нет", value: "false" },
            ]}
            data-testid="select-random-coordinates"
          />
        </FormField>

        <FormField
          id="select-proportion"
          label="Пропорционально"
          style={{ flex: 1, minWidth: 160 }}
        >
          <Select
            value={formData.positionInfo.isProportion ? "true" : "false"}
            onChange={value =>
              onChange("positionInfo.isProportion", value === "true")
            }
            options={[
              { label: "Да", value: "true" },
              { label: "Нет", value: "false" },
            ]}
            data-testid="select-proportion"
          />
        </FormField>
      </Flex>

      <div className="toggle-grid">
        <label className="toggle-field">
          <Switch
            aria-label="Рандомный поворот"
            checked={formData.positionInfo.isRotated}
            onChange={checked => onChange("positionInfo.isRotated", checked)}
            data-testid="switch-rotated"
          />
          <span>Рандомный поворот</span>
        </label>

        <label className="toggle-field">
          <Switch
            aria-label="Требует ресайз"
            checked={formData.positionInfo.isResizeRequires}
            onChange={checked =>
              onChange("positionInfo.isResizeRequires", checked)
            }
            data-testid="switch-resize-requires"
          />
          <span>Требует ресайз</span>
        </label>

        <label className="toggle-field">
          <Switch
            aria-label="Центр по горизонтали"
            checked={formData.positionInfo.isHorizontalCenter}
            onChange={checked =>
              onChange("positionInfo.isHorizontalCenter", checked)
            }
            data-testid="switch-horizontal-center"
          />
          <span>Центр по горизонтали</span>
        </label>

        <label className="toggle-field">
          <Switch
            aria-label="Центр по вертикали"
            checked={formData.positionInfo.isVerticallCenter}
            onChange={checked =>
              onChange("positionInfo.isVerticallCenter", checked)
            }
            data-testid="switch-vertical-center"
          />
          <span>Центр по вертикали</span>
        </label>

        <label className="toggle-field">
          <Switch
            aria-label="Оригинальный размер"
            checked={formData.positionInfo.isUseOriginalWidthAndHeight}
            onChange={checked =>
              onChange("positionInfo.isUseOriginalWidthAndHeight", checked)
            }
            data-testid="switch-original-size"
          />
          <span>Оригинальный размер</span>
        </label>
      </div>
    </section>

    <section
      className="form-section-card"
      id={mediaInfoSectionIds.behavior}
      aria-labelledby={`${mediaInfoSectionIds.behavior}-title`}
    >
      <div className="section-heading">
        <h2 id={`${mediaInfoSectionIds.behavior}-title`}>Поведение</h2>
        <p>Длительность, приоритет, громкость и флаги отображения.</p>
      </div>

      <Flex gap={14} wrap="wrap">
        <FormField
          id="input-duration"
          label="Длительность, сек"
          style={{ flex: 1, minWidth: 160 }}
        >
          <InputNumber
            min={1}
            max={3600}
            value={formData.metaInfo.duration}
            onChange={value => {
              if (value !== null) {
                onChange("metaInfo.duration", value);
              }
            }}
            style={{ width: "100%" }}
            data-testid="input-duration"
          />
        </FormField>

        <FormField
          id="select-priority"
          label="Приоритет"
          style={{ flex: 1, minWidth: 160 }}
        >
          <Select
            value={formData.metaInfo.priority}
            onChange={value => onChange("metaInfo.priority", value)}
            options={mediaInfoPriorities.map(priority => ({
              label: priority,
              value: priority,
            }))}
            data-testid="select-priority"
          />
        </FormField>

        <FormField
          id="input-volume"
          label="Громкость"
          style={{ flex: 1, minWidth: 160 }}
        >
          <InputNumber
            min={0}
            max={400}
            value={formData.metaInfo.volume}
            onChange={value => {
              if (value !== null) {
                onChange("metaInfo.volume", value);
              }
            }}
            style={{ width: "100%" }}
            data-testid="input-volume"
          />
        </FormField>
      </Flex>

      <div className="toggle-grid">
        <label className="toggle-field">
          <Switch
            aria-label="Зациклить"
            checked={formData.metaInfo.isLooped}
            onChange={checked => onChange("metaInfo.isLooped", checked)}
            data-testid="switch-looped"
          />
          <span>Зациклить</span>
        </label>

        <label className="toggle-field">
          <Switch
            aria-label="Включено"
            checked={formData.metaInfo.isEnabled}
            onChange={checked => onChange("metaInfo.isEnabled", checked)}
            data-testid="switch-enabled"
          />
          <span>Включено</span>
        </label>

        <label className="toggle-field">
          <Switch
            aria-label="VIP"
            checked={formData.metaInfo.vip}
            onChange={checked => onChange("metaInfo.vip", checked)}
            data-testid="switch-vip"
          />
          <span>VIP</span>
        </label>

        <label className="toggle-field">
          <Switch
            aria-label="Голосовая активация"
            checked={formData.metaInfo.isVoiceActivationEnabled ?? true}
            onChange={checked =>
              onChange("metaInfo.isVoiceActivationEnabled", checked)
            }
            data-testid="switch-voice-activation-enabled"
          />
          <span>Голосовая активация</span>
        </label>

        <label className="toggle-field">
          <Switch
            aria-label="Заморозить OBS"
            checked={formData.metaInfo.isFreezeRequired}
            onChange={checked => onChange("metaInfo.isFreezeRequired", checked)}
            disabled={formData.metaInfo.priority !== MediaAlertPriority.High}
            data-testid="switch-freeze-required"
          />
          <span>Заморозить OBS</span>
        </label>
      </div>
    </section>

    <section
      className="form-section-card"
      id={mediaInfoSectionIds.styles}
      aria-labelledby={`${mediaInfoSectionIds.styles}-title`}
    >
      <div className="section-heading">
        <h2 id={`${mediaInfoSectionIds.styles}-title`}>Стили</h2>
        <p>Визуальные флаги для рамки и letterbox.</p>
      </div>

      <div className="toggle-grid">
        <label className="toggle-field">
          <Switch
            aria-label="Рамка"
            checked={formData.stylesInfo.isBorder}
            onChange={checked => onChange("stylesInfo.isBorder", checked)}
            data-testid="switch-border"
          />
          <span>Рамка</span>
        </label>

        <label className="toggle-field">
          <Switch
            aria-label="Letterbox"
            checked={formData.stylesInfo.isShowLetterbox}
            onChange={checked =>
              onChange("stylesInfo.isShowLetterbox", checked)
            }
            data-testid="switch-letterbox"
          />
          <span>Letterbox</span>
        </label>
      </div>
    </section>
  </Flex>
);
