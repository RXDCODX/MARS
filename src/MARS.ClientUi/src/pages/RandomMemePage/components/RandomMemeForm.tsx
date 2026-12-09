import {
  Alert,
  Button,
  Flex,
  Form,
  Input,
  InputNumber,
  Select,
  Spin,
} from "antd";
import { ArrowLeft, Save } from "lucide-react";
import { useEffect, useState } from "react";
import { memo } from "react";

import {
  MemeFormData,
  MemeOrderFormData,
  MemeTypeFormData,
  RandomMemeFormProps as RandomMemeFormProperties,
} from "../RandomMemePage.types";
import styles from "../RandomMemePage.module.scss";

const RandomMemeForm: React.FC<RandomMemeFormProperties> = ({
  memeType,
  memeOrder,
  memeTypes = [],
  isSubmitting,
  mode,
  onSubmit,
  onCancel,
}) => {
  const isType = !!memeType;
  const isEdit = mode === "edit";

  const [formData, setFormData] = useState<MemeFormData>(
    isType
      ? {
          name: memeType?.name || "",
          folderPath: memeType?.folderPath || "",
        }
      : {
          filePath: memeOrder?.filePath || "",
          memeTypeId: memeOrder?.memeTypeId || 0,
          order: memeOrder?.order || 1,
        }
  );

  const [errors, setErrors] = useState<Record<string, string>>({});
  const [submitError, setSubmitError] = useState<string>("");

  useEffect(() => {
    if (isType && memeType) {
      setFormData({
        name: memeType.name,
        folderPath: memeType.folderPath,
      });
    } else if (!isType && memeOrder) {
      setFormData({
        filePath: memeOrder.filePath,
        memeTypeId: memeOrder.memeTypeId || 0,
        order: memeOrder.order,
      });
    }
  }, [memeType, memeOrder, isType]);

  const handleInputChange = (field: string, value: string | number) => {
    setFormData(previous => ({
      ...previous,
      [field]: value,
    }));

    if (errors[field]) {
      setErrors(previous => ({
        ...previous,
        [field]: "",
      }));
    }
  };

  const validateForm = (): boolean => {
    const newErrors: Record<string, string> = {};

    if (isType) {
      const typeData = formData as MemeTypeFormData;
      if (!typeData.name.trim()) {
        newErrors.name = "Название типа обязательно";
      } else if (typeData.name.length > 50) {
        newErrors.name = "Название не может быть длиннее 50 символов";
      }

      if (!typeData.folderPath.trim()) {
        newErrors.folderPath = "Путь к папке обязателен";
      }
    } else {
      const orderData = formData as MemeOrderFormData;
      if (!orderData.filePath.trim()) {
        newErrors.filePath = "Путь к файлу обязателен";
      }

      if (!orderData.memeTypeId || orderData.memeTypeId <= 0) {
        newErrors.memeTypeId = "Необходимо выбрать тип мема";
      }

      if (orderData.order < 1) {
        newErrors.order = "Порядок должен быть положительным числом";
      }
    }

    setErrors(newErrors);
    return Object.keys(newErrors).length === 0;
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitError("");

    if (!validateForm()) {
      return;
    }

    try {
      await onSubmit(formData as unknown as Record<string, unknown>);
    } catch (error) {
      setSubmitError(
        error instanceof Error
          ? error.message
          : `Ошибка ${isEdit ? "обновления" : "создания"} ${isType ? "типа" : "заказа"}`
      );
    }
  };

  const renderTypeForm = () => {
    const data = formData as MemeTypeFormData;

    return (
      <Flex vertical gap={12}>
        <Form.Item
          label="Название типа"
          required
          validateStatus={errors.name ? "error" : undefined}
          help={errors.name || "Максимум 50 символов"}
        >
          <Input
            value={data.name}
            onChange={e => handleInputChange("name", e.target.value)}
            placeholder="Введите название типа мема"
            maxLength={50}
            status={errors.name ? "error" : undefined}
          />
        </Form.Item>

        <Form.Item
          label="Путь к папке"
          required
          validateStatus={errors.folderPath ? "error" : undefined}
          help={
            errors.folderPath || "Абсолютный или относительный путь к папке"
          }
        >
          <Input
            value={data.folderPath}
            onChange={e => handleInputChange("folderPath", e.target.value)}
            placeholder="Введите путь к папке с мемами"
            status={errors.folderPath ? "error" : undefined}
          />
        </Form.Item>
      </Flex>
    );
  };

  const renderOrderForm = () => {
    const data = formData as MemeOrderFormData;

    return (
      <Flex vertical gap={12}>
        <Form.Item
          label="Путь к файлу"
          required
          validateStatus={errors.filePath ? "error" : undefined}
          help={errors.filePath || "Полный путь к файлу мема"}
        >
          <Input
            value={data.filePath}
            onChange={e => handleInputChange("filePath", e.target.value)}
            placeholder="Введите путь к файлу мема"
            status={errors.filePath ? "error" : undefined}
          />
        </Form.Item>

        <Flex gap={12} wrap="wrap">
          <Form.Item
            label="Тип мема"
            required
            style={{ flex: 1, minWidth: 200 }}
            validateStatus={errors.memeTypeId ? "error" : undefined}
            help={errors.memeTypeId}
          >
            <Select
              value={data.memeTypeId || undefined}
              onChange={value => handleInputChange("memeTypeId", value)}
              placeholder="Выберите тип мема"
              status={errors.memeTypeId ? "error" : undefined}
              options={[
                { label: "Выберите тип мема", value: 0, disabled: true },
                ...memeTypes.map(type => ({
                  label: `${type.name} (ID: ${type.id})`,
                  value: type.id,
                })),
              ]}
            />
          </Form.Item>

          <Form.Item
            label="Порядок"
            required
            style={{ flex: 1, minWidth: 200 }}
            validateStatus={errors.order ? "error" : undefined}
            help={errors.order || "Порядок отображения в рандомизации"}
          >
            <InputNumber
              min={1}
              value={data.order}
              onChange={value => handleInputChange("order", value || 1)}
              placeholder="1"
              style={{ width: "100%" }}
              status={errors.order ? "error" : undefined}
            />
          </Form.Item>
        </Flex>
      </Flex>
    );
  };

  return (
    <div>
      <header className={styles.pageHeader}>
        <div>
          <h1 className={styles.pageTitle}>
            {isEdit ? "Редактирование" : "Создание"}{" "}
            {isType ? "типа мема" : "заказа мема"}
          </h1>
          <p className={styles.headerNote}>
            {isEdit
              ? `Изменения для ${isType ? "типа мема" : "заказа мема"}`
              : `Новый ${isType ? "тип мема" : "заказ мема"}`}
          </p>
        </div>

        <Button onClick={onCancel} icon={<ArrowLeft size={14} />}>
          Отмена
        </Button>
      </header>

      {submitError && (
        <Alert
          type="error"
          showIcon
          message="Ошибка сохранения"
          description={submitError}
          className={styles.alert}
        />
      )}

      <section className={styles.panel}>
        <h2 className={styles.panelTitle}>
          {isType ? "Параметры типа мема" : "Параметры заказа мема"}
        </h2>
        <Form onSubmitCapture={handleSubmit}>
          {isType ? renderTypeForm() : renderOrderForm()}

          <Flex justify="flex-end" gap={12} className={styles.formActions}>
            <Button onClick={onCancel} disabled={isSubmitting}>
              Отмена
            </Button>
            <Button
              type="primary"
              htmlType="submit"
              disabled={isSubmitting}
              icon={isSubmitting ? undefined : <Save size={14} />}
            >
              {isSubmitting ? (
                <>
                  <Spin size="small" />
                  Сохранение...
                </>
              ) : isEdit ? (
                "Сохранить изменения"
              ) : (
                "Создать"
              )}
            </Button>
          </Flex>
        </Form>
      </section>
    </div>
  );
};

export default memo(RandomMemeForm);
