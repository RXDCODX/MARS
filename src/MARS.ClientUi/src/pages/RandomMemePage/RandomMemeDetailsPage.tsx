import { Alert, Button } from "antd";
import { ArrowLeft } from "lucide-react";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useNavigate, useParams } from "react-router-dom";

import { StateBlock } from "@/components/ui";
import { RandomMeme } from "@/shared/api";
import { MemeOrderDto } from "@/shared/api";
import { useAsyncResource } from "@/shared/hooks";
import { messageOf } from "@/shared/types/OperationResult";
import { useToastModal } from "@/shared/utils/ToastModal";

import { RandomMemeDetails } from "./components";
import styles from "./RandomMemePage.module.scss";

const RandomMemeDetailsPage: React.FC = () => {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const api = useMemo(() => new RandomMeme(), []);
  const { showToast } = useToastModal();

  const [memeOrder, setMemeOrder] = useState<MemeOrderDto | null>(null);
  const [error, setError] = useState<string>("");

  const {
    data: loadedMeme,
    loading: isLoading,
    error: loadError,
    retry: reloadMeme,
  } = useAsyncResource<MemeOrderDto | null>(async () => {
    if (!id) {
      throw new Error("ID мема не указан");
    }

    const response = await api.randomMemeOrdersDetail(id);
    const data = response.data.data ?? null;

    if (!data) {
      throw new Error("Мем с указанным ID не найден");
    }

    return data;
  }, [id, api]);

  useEffect(() => {
    if (loadedMeme === undefined) {
      return;
    }

    setMemeOrder(loadedMeme);
    setError("");
  }, [loadedMeme]);

  useEffect(() => {
    if (!loadError) {
      return;
    }

    const errorMessage = loadError.message;
    setError(errorMessage);
    showToast({ success: false, message: errorMessage });
  }, [loadError, showToast]);

  const handleBack = useCallback(() => {
    navigate("/random-meme");
  }, [navigate]);

  const handleEdit = useCallback(() => {
    if (memeOrder) {
      navigate(`/random-meme/edit/${memeOrder.id}`);
    }
  }, [navigate, memeOrder]);

  const handleDelete = useCallback(async () => {
    if (!memeOrder) return;

    try {
      const result = await api.randomMemeOrdersDelete(memeOrder.id);
      showToast(result.data);
      navigate("/random-meme");
    } catch (error_) {
      console.error("Ошибка удаления заказа:", error_);
      showToast({
        success: false,
        message: messageOf(error_, "Ошибка удаления заказа мема"),
      });
    }
  }, [memeOrder, api, showToast, navigate]);

  const handleRefresh = useCallback(() => {
    reloadMeme();
  }, [reloadMeme]);

  if (isLoading) {
    return (
      <div className={styles.randomMemePage}>
        <StateBlock.Loading size="large" message="Загрузка деталей мема..." />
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
                  Вернуться к списку
                </Button>
                <Button onClick={handleRefresh}>Попробовать снова</Button>
              </div>
            </div>
          }
        />
      </div>
    );
  }

  return (
    <div className={styles.randomMemePage}>
      <RandomMemeDetails
        memeOrder={memeOrder}
        isLoading={isLoading}
        onBack={handleBack}
        onEdit={handleEdit}
        onDelete={handleDelete}
        onRefresh={handleRefresh}
      />
    </div>
  );
};

export default RandomMemeDetailsPage;
