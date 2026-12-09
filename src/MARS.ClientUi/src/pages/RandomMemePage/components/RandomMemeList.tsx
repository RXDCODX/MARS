import { Alert, Button, Flex, Input, Select, Spin } from "antd";
import { Copy, Edit, Eye, Plus, RefreshCw, Trash2, X } from "lucide-react";
import { useEffect, useMemo, useState } from "react";
import { memo } from "react";
import { useSearchParams } from "react-router-dom";

import { RandomMemeOrdersListProps as RandomMemeOrdersListProperties } from "../RandomMemePage.types";
import styles from "../RandomMemePage.module.scss";

const RandomMemeList: React.FC<RandomMemeOrdersListProperties> = ({
  memeOrders,
  memeTypes,
  isLoading,
  error,
  onRefresh,
  onViewDetails,
  onEdit,
  onDelete,
  onCreate,
  showToast,
}) => {
  const [searchParameters, setSearchParameters] = useSearchParams();

  const getInitialTypeId = (): number | "all" | "no-type" => {
    const typeParameter = searchParameters.get("type");
    if (typeParameter === "no-type") return "no-type";
    if (typeParameter && !Number.isNaN(Number(typeParameter)))
      return Number(typeParameter);
    return "all";
  };

  const getInitialSearchTerm = (): string =>
    searchParameters.get("search") || "";

  const [selectedTypeId, setSelectedTypeId] = useState<
    number | "all" | "no-type"
  >(getInitialTypeId);
  const [searchTerm, setSearchTerm] = useState<string>(getInitialSearchTerm);
  const [searchInput, setSearchInput] = useState<string>(getInitialSearchTerm);

  const updateTypeFilter = (typeId: number | "all" | "no-type") => {
    setSelectedTypeId(typeId);
    const newSearchParameters = new URLSearchParams(searchParameters);

    if (typeId === "all") {
      newSearchParameters.delete("type");
    } else if (typeId === "no-type") {
      newSearchParameters.set("type", "no-type");
    } else {
      newSearchParameters.set("type", typeId.toString());
    }

    setSearchParameters(newSearchParameters, { replace: true });
  };

  const updateSearchFilter = (search: string) => {
    setSearchTerm(search);
    const newSearchParameters = new URLSearchParams(searchParameters);

    if (search.trim()) {
      newSearchParameters.set("search", search.trim());
    } else {
      newSearchParameters.delete("search");
    }

    setSearchParameters(newSearchParameters, { replace: true });
  };

  const resetFilters = () => {
    setSelectedTypeId("all");
    setSearchTerm("");
    setSearchInput("");
    setSearchParameters({}, { replace: true });
  };

  const copyFilteredLink = async () => {
    const currentUrl = location.href;
    try {
      await navigator.clipboard.writeText(currentUrl);
      showToast?.({
        success: true,
        message: "Ссылка с примененными фильтрами скопирована в буфер обмена",
      });
    } catch (error_) {
      console.error("Ошибка копирования ссылки:", error_);
      showToast?.({
        success: false,
        message: "Не удалось скопировать ссылку в буфер обмена",
      });
    }
  };

  const hasActiveFilters = selectedTypeId !== "all" || searchTerm.trim() !== "";

  useEffect(() => {
    const timer = setTimeout(() => {
      if (searchInput !== searchTerm) {
        updateSearchFilter(searchInput);
      }
    }, 500);

    return () => clearTimeout(timer);
  }, [searchInput]);

  useEffect(() => {
    const typeParameter = searchParameters.get("type");
    const searchParameter = searchParameters.get("search");

    if (typeParameter !== null) {
      const newTypeId =
        typeParameter === "no-type"
          ? "no-type"
          : Number.isNaN(Number(typeParameter))
            ? "all"
            : Number(typeParameter);
      if (newTypeId !== selectedTypeId) {
        setSelectedTypeId(newTypeId);
      }
    } else if (selectedTypeId !== "all") {
      setSelectedTypeId("all");
    }

    if (searchParameter !== null && searchParameter !== searchTerm) {
      setSearchTerm(searchParameter);
      setSearchInput(searchParameter);
    } else if (searchParameter === null && searchTerm !== "") {
      setSearchTerm("");
      setSearchInput("");
    }
  }, [searchParameters, selectedTypeId, searchTerm]);

  const filteredOrders = useMemo(() => {
    let filtered = memeOrders;

    if (selectedTypeId !== "all") {
      filtered =
        selectedTypeId === "no-type"
          ? filtered.filter(
              order => !order.memeTypeId || order.memeTypeId === 0
            )
          : filtered.filter(order => order.memeTypeId === selectedTypeId);
    }

    if (searchTerm.trim()) {
      const search = searchTerm.toLowerCase();
      filtered = filtered.filter(
        order =>
          order.filePath.toLowerCase().includes(search) ||
          order.type?.name?.toLowerCase().includes(search) ||
          order.order.toString().includes(search)
      );
    }

    return filtered;
  }, [memeOrders, selectedTypeId, searchTerm]);

  const ordersWithoutType = useMemo(
    () =>
      memeOrders.filter(order => !order.memeTypeId || order.memeTypeId === 0)
        .length,
    [memeOrders]
  );
  const getFileName = (filePath: string) => {
    const parts = filePath.split(/[/\\]/);
    return parts.at(-1) || filePath;
  };

  const typeFilterOptions = [
    { label: "Все типы", value: "all" },
    {
      label: `Без типа (${ordersWithoutType})`,
      value: "no-type",
    },
    ...memeTypes.map(type => {
      const typeCount = memeOrders.filter(
        order => order.memeTypeId === type.id
      ).length;
      return { label: `${type.name} (${typeCount})`, value: type.id };
    }),
  ];

  if (isLoading && memeOrders.length === 0) {
    return (
      <div className={styles.loadingBox}>
        <Spin size="large" />
        <p className={styles.loadingText}>Загрузка очереди...</p>
      </div>
    );
  }

  return (
    <div>
      <div className={styles.pageHeader}>
        <div>
          <h1 className={styles.pageTitle}>
            Очередь заказов
            <span className={styles.titleCount}>{filteredOrders.length}</span>
          </h1>
          {hasActiveFilters && (
            <p className={styles.headerNote}>
              Фильтры активны
              {selectedTypeId !== "all" && (
                <span>
                  {" · "}
                  {selectedTypeId === "no-type"
                    ? "Без типа"
                    : memeTypes.find(t => t.id === selectedTypeId)?.name ||
                      selectedTypeId}
                </span>
              )}
              {searchTerm.trim() && (
                <span>
                  {" · "}«{searchTerm}»
                </span>
              )}
            </p>
          )}
        </div>
        <Flex gap={8} wrap="wrap">
          {hasActiveFilters && (
            <Button
              size="small"
              onClick={copyFilteredLink}
              icon={<Copy size={14} />}
              aria-label="Копировать ссылку с фильтрами"
            >
              Ссылка
            </Button>
          )}
          <Button
            size="small"
            onClick={onRefresh}
            disabled={isLoading}
            icon={<RefreshCw size={14} />}
          >
            Обновить
          </Button>
          <Button
            type="primary"
            size="small"
            onClick={onCreate}
            icon={<Plus size={14} />}
          >
            Добавить заказ
          </Button>
        </Flex>
      </div>

      <div className={styles.filters}>
        <div className={styles.filterField}>
          <span className={styles.filterLabel}>Тип</span>
          <Select
            value={selectedTypeId}
            onChange={value => {
              if (value === "all") {
                updateTypeFilter("all");
              } else if (value === "no-type") {
                updateTypeFilter("no-type");
              } else {
                updateTypeFilter(value);
              }
            }}
            options={typeFilterOptions}
            style={{ width: "100%" }}
            aria-label="Фильтр по типу"
          />
        </div>
        <div className={styles.filterFieldGrow}>
          <span className={styles.filterLabel}>Поиск</span>
          <Input
            placeholder="Файл, тип или номер заказа"
            value={searchInput}
            onChange={e => setSearchInput(e.target.value)}
            aria-label="Поиск по заказам"
          />
        </div>
        <Button
          onClick={resetFilters}
          icon={<X size={14} />}
          disabled={selectedTypeId === "all" && !searchInput.trim()}
        >
          Сбросить
        </Button>
      </div>

      {error && (
        <Alert
          type="error"
          showIcon
          message="Ошибка загрузки"
          description={error}
          className={styles.alert}
        />
      )}

      {filteredOrders.length === 0 ? (
        <div className={styles.emptyState}>
          <p className={styles.emptyTitle}>
            {memeOrders.length === 0 ? "Очередь пуста" : "Ничего не найдено"}
          </p>
          <p className={styles.emptyText}>
            {memeOrders.length === 0
              ? "Нет элементов в очереди"
              : "Измените фильтры или поисковый запрос"}
          </p>
          {memeOrders.length > 0 && (
            <Button size="small" onClick={resetFilters}>
              Сбросить фильтры
            </Button>
          )}
        </div>
      ) : (
        <div className={styles.grid}>
          {[...filteredOrders]
            .sort((a, b) => (a.order ?? 0) - (b.order ?? 0))
            .map(order => (
              <article
                key={order.id}
                className={styles.itemCard}
                onClick={() => onViewDetails(order)}
              >
                <div className={styles.itemHead}>
                  <span className={styles.itemTitle} title={order.filePath}>
                    {getFileName(order.filePath)}
                  </span>
                  <span className={styles.itemMeta}>
                    {order.type?.name ?? "Без типа"} · #{order.order}
                  </span>
                </div>
                <Flex gap={4} className={styles.itemActions}>
                  <Button
                    size="small"
                    onClick={e => {
                      e.stopPropagation();
                      onViewDetails(order);
                    }}
                    icon={<Eye size={14} />}
                    aria-label="Просмотр"
                    title="Просмотр"
                  />
                  <Button
                    size="small"
                    onClick={e => {
                      e.stopPropagation();
                      onEdit(order);
                    }}
                    icon={<Edit size={14} />}
                    aria-label="Редактировать"
                    title="Редактировать"
                  />
                  <Button
                    danger
                    size="small"
                    onClick={e => {
                      e.stopPropagation();
                      onDelete(order);
                    }}
                    icon={<Trash2 size={14} />}
                    aria-label="Удалить"
                    title="Удалить"
                  />
                </Flex>
              </article>
            ))}
        </div>
      )}
    </div>
  );
};

export default memo(RandomMemeList);
