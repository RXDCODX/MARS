import { Button, Input } from "antd";
import { ArrowUpDown, Edit3, HeartOff, Trash2, User } from "lucide-react";
import { memo, useMemo } from "react";

import { StateBlock } from "@/components/ui";

import { useWaifuRollStore } from "../store/useWaifuRollStore";
import styles from "../WaifuRollPage.module.scss";
import CardImage from "./CardImage";

const HusbandList: React.FC = () => {
  const husbands = useWaifuRollStore(s => s.husbands);
  const waifus = useWaifuRollStore(s => s.waifus);
  const twitchUsers = useWaifuRollStore(s => s.twitchUsers);
  const isLoading = useWaifuRollStore(s => s.isLoading);
  const searchQuery = useWaifuRollStore(s => s.searchQuery);
  const sortDirection = useWaifuRollStore(s => s.sortDirection);
  const setSearchQuery = useWaifuRollStore(s => s.setSearchQuery);
  const toggleSortDirection = useWaifuRollStore(s => s.toggleSortDirection);
  const startEditHusband = useWaifuRollStore(s => s.startEditHusband);
  const confirmDelete = useWaifuRollStore(s => s.confirmDelete);
  const confirmUnmerge = useWaifuRollStore(s => s.confirmUnmerge);

  const filteredHusbands = useMemo(() => {
    const normalizedQuery = searchQuery.trim().toLowerCase();
    const sorted = [...husbands].toSorted((a, b) =>
      sortDirection === "asc"
        ? a.twitchId.localeCompare(b.twitchId)
        : b.twitchId.localeCompare(a.twitchId)
    );

    if (!normalizedQuery) {
      return sorted;
    }

    return sorted.filter(h => {
      const displayName = twitchUsers?.[h.twitchId]?.displayName;

      return (
        h.twitchId.toLowerCase().includes(normalizedQuery) ||
        (displayName?.toLowerCase().includes(normalizedQuery) ?? false)
      );
    });
  }, [husbands, searchQuery, sortDirection, twitchUsers]);

  const findWaifuForHusband = (waifuBrideId?: string | null) => {
    if (!waifuBrideId) {
      return;
    }
    return waifus.find(w => w.shikiId === waifuBrideId);
  };

  if (isLoading) {
    return (
      <div className={styles.loadingBox} data-testid="loading-spinner">
        <StateBlock.Loading description="Загрузка мужей..." />
      </div>
    );
  }

  return (
    <div data-testid="husband-list">
      <div className={styles.toolbar}>
        <Input.Search
          placeholder="Поиск по имени..."
          value={searchQuery}
          onChange={e => setSearchQuery(e.target.value)}
          className={styles.searchInput}
          data-testid="input-search"
          allowClear
        />
        <Button
          icon={<ArrowUpDown size={14} />}
          onClick={toggleSortDirection}
          data-testid="button-sort"
        >
          {sortDirection === "asc" ? "А-Я" : "Я-А"}
        </Button>
      </div>

      {filteredHusbands.length === 0 ? (
        <StateBlock.Empty
          description="Мужи не найдены"
          data-testid="empty-state"
        />
      ) : (
        <div className={styles.cardGrid}>
          {filteredHusbands.map(husband => {
            const waifu = findWaifuForHusband(husband.waifuBrideId);
            const twitchUser = twitchUsers?.[husband.twitchId];
            const displayName = twitchUser?.displayName || husband.twitchId;

            return (
              <div
                key={husband.twitchId}
                className={styles.card}
                data-testid={`card-husband-${husband.twitchId}`}
              >
                <CardImage
                  src={twitchUser?.profileImageUrl}
                  alt={displayName}
                  fallback={<User size={48} aria-hidden="true" />}
                  testId={`card-husband-image-${husband.twitchId}`}
                />
                <div className={styles.cardBody}>
                  <div className={styles.cardName}>{displayName}</div>
                  <div className={styles.cardStats}>
                    <span>Роулов: {husband.orderCount}</span>
                  </div>
                  <div className={styles.cardStatus}>
                    {husband.isPrivated && waifu ? (
                      <span className={styles.badgePrivated}>
                        В браке с {waifu.name}
                      </span>
                    ) : (
                      <span className={styles.badgeAvailable}>Свободен</span>
                    )}
                  </div>
                  {husband.whenOrdered && (
                    <div className={styles.cardMeta}>
                      Последний роул:{" "}
                      {new Date(husband.whenOrdered).toLocaleDateString(
                        "ru-RU"
                      )}
                    </div>
                  )}
                </div>
                <div className={styles.cardActions}>
                  <Button
                    type="text"
                    size="small"
                    icon={<Edit3 size={14} />}
                    onClick={() => startEditHusband(husband)}
                    data-testid={`button-edit-${husband.twitchId}`}
                  >
                    Изменить
                  </Button>
                  {husband.isPrivated && (
                    <Button
                      type="text"
                      size="small"
                      icon={<HeartOff size={14} />}
                      onClick={() => confirmUnmerge(husband.twitchId)}
                      data-testid={`button-unmerge-${husband.twitchId}`}
                    >
                      Развод
                    </Button>
                  )}
                  <Button
                    type="text"
                    size="small"
                    danger
                    icon={<Trash2 size={14} />}
                    onClick={() => confirmDelete(husband.twitchId)}
                    data-testid={`button-delete-${husband.twitchId}`}
                  >
                    Удалить
                  </Button>
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
};

export default memo(HusbandList);
