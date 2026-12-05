import { Alert, Button } from "antd";
import { ArrowLeft } from "lucide-react";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";

import { StateBlock } from "@/components/ui";
import { RandomMeme } from "@/shared/api";
import { MemeOrderDto, MemeTypeDto } from "@/shared/api";
import { useAsyncResource } from "@/shared/hooks";
import { useToastModal } from "@/shared/utils/ToastModal";

import { RandomMemeForm } from "./components";
import styles from "./RandomMemePage.module.scss";

const RandomMemeEditPage: React.FC = () => {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const api = useMemo(() => new RandomMeme(), []);
  const { showToast } = useToastModal();

  const [memeOrder, setMemeOrder] = useState<MemeOrderDto | null>(null);
  const [memeTypes, setMemeTypes] = useState<MemeTypeDto[]>([]);
  const [isSubmitting, setIsSubmitting] = useState<boolean>(false);
  const [error, setError] = useState<string>("");

  const {
    data: loadedData,
    loading: isLoading,
    error: loadError,
    retry: reloadData,
  } = useAsyncResource<{
    order: MemeOrderDto | null;
    types: MemeTypeDto[];
  }>(async () => {
    if (!id) {
      throw new Error("ID мема не указан");
    }

    const [orderResponse, typesResponse] = await Promise.all([
      api.randomMemeOrdersDetail(id),
      api.randomMemeTypesList(),
    ]);

    const order = orderResponse.data.data ?? null;
    if (!order) {
      throw new Error("Мем с указанным ID не найден");
    }

    return { order, types: typesResponse.data.data ?? [] };
  }, [id, api]);

  useEffect(() => {
    if (!loadedData) {
      return;
    }

    setMemeOrder(loadedData.order);
    setMemeTypes(loadedData.types);
    setError("");
  }, [loadedData]);

  useEffect(() => {
    if (!loadError) {
      return;
    }

    const errorMessage = loadError.message;
    setError(errorMessage);
    showToast({ success: false, message: errorMessage });
  }, [loadError, showToast]);

  const handleBack = useCallback(() => {
    if (memeOrder) {
      navigate(`/random-meme/${memeOrder.id}`);
    } else {
      navigate("/random-meme");
    }
  }, [navigate, memeOrder]);

  const handleSubmit = useCallback(
    async (data: Record<string, unknown>) => {
      if (!memeOrder) return;

      try {
        setIsSubmitting(true);

        const orderData = data as unknown as {
          filePath: string;
          memeTypeId: number;
          order: number;
        };

        const result = await api.randomMemeOrdersUpdate(
          memeOrder.id,
          orderData
        );

        showToast(result.data);

        navigate(`/random-meme/${memeOrder.id}`);
      } catch (error_) {
        console.error("Ошибка сохранения:", error_);
        showToast({
          success: false,
          message: "Ошибка сохранения данных",
        });
      } finally {
        setIsSubmitting(false);
      }
    },
    [memeOrder, api, showToast, navigate]
  );

  if (isLoading) {
    return (
      <div className={styles.randomMemePage}>
        <StateBlock.Loading
          size="large"
          message="Загрузка данных для редактирования..."
        />
      </div>
    );
  }

  if (error || !memeOrder) {
    return (
      <div className={styles.randomMemePage}>
        <Alert
          type="error"
          showIcon
          message="Ошибка загрузки"
          description={
            <div>
              <p style={{ marginBottom: 12 }}>{error || "Мем не найден"}</p>
              <div style={{ display: "flex", gap: 8 }}>
                <Button
                  onClick={handleBack}
                  style={{ display: "flex", alignItems: "center", gap: 4 }}
                >
                  <ArrowLeft size={16} />
                  Вернуться
                </Button>
                <Button onClick={reloadData}>Попробовать снова</Button>
              </div>
            </div>
          }
        />
      </div>
    );
  }

  return (
    <div className={styles.randomMemePage}>
      <RandomMemeForm
        memeOrder={memeOrder}
        memeTypes={memeTypes}
        isSubmitting={isSubmitting}
        mode="edit"
        onSubmit={handleSubmit}
        onCancel={handleBack}
      />
    </div>
  );
};

export default RandomMemeEditPage;
