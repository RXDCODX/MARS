import { Alert, Button, Card, Input, Table, Tag } from "antd";
import type { ColumnsType } from "antd/es/table";
import { Plus, Search } from "lucide-react";
import { useCallback, useEffect, useMemo, useState } from "react";

import { StateBlock } from "@/components/ui";
import {
  framedataApi,
  type FramedataCharacterDetail,
  type FramedataCharacterSummary,
  type FramedataMove,
  type FramedataSearchResponse,
} from "@/shared/api/framedata";
import { messageOf } from "@/shared/types/OperationResult";

import styles from "./FramedataPanel.module.scss";

const listMoveTags = (move: FramedataMove): string[] => {
  const tags: string[] = [];

  if (move.stanceCode) {
    tags.push(`${move.stanceName ?? move.stanceCode} (${move.stanceCode})`);
  }

  if (move.heatEngage) tags.push("Heat Engager");
  if (move.heatSmash) tags.push("Heat Smash");
  if (move.heatBurst) tags.push("Heat Burst");
  if (move.powerCrush) tags.push("Power Crush");
  if (move.tornado) tags.push("Tornado");
  if (move.homing) tags.push("Homing");
  if (move.throw) tags.push("Throw");
  if (move.requiresHeat) tags.push("Heat");

  return tags;
};

const MoveDetails = ({ move }: { move: FramedataMove }) => (
  <div className={styles.moveDetails}>
    {move.notes && move.notes.length > 0 && (
      <div>
        <strong>Notes</strong>
        <ul>
          {move.notes.map(note => (
            <li key={note}>{note}</li>
          ))}
        </ul>
      </div>
    )}
    {move.videoUrl && (
      <a href={move.videoUrl} target="_blank" rel="noreferrer">
        Открыть на Okizeme
      </a>
    )}
  </div>
);

const FramedataPanel: React.FC = () => {
  const [characters, setCharacters] = useState<FramedataCharacterSummary[]>([]);
  const [charactersLoading, setCharactersLoading] = useState(true);
  const [charactersError, setCharactersError] = useState<string | null>(null);
  const [reloadToken, setReloadToken] = useState(0);

  const [selectedSlug, setSelectedSlug] = useState<string | null>(null);
  const [detail, setDetail] = useState<FramedataCharacterDetail | null>(null);
  const [detailLoading, setDetailLoading] = useState(false);
  const [detailError, setDetailError] = useState<string | null>(null);
  const [highlightedCommand, setHighlightedCommand] = useState<string | null>(
    null
  );

  const [query, setQuery] = useState("");
  const [searchResult, setSearchResult] =
    useState<FramedataSearchResponse | null>(null);
  const [searchLoading, setSearchLoading] = useState(false);
  const [searchError, setSearchError] = useState<string | null>(null);

  const [aliasInput, setAliasInput] = useState("");
  const [aliasBusy, setAliasBusy] = useState(false);
  const [aliasError, setAliasError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    setCharactersLoading(true);
    setCharactersError(null);

    void framedataApi
      .getCharacters()
      .then(list => {
        if (cancelled) return;
        setCharacters(list);
        setSelectedSlug(current => current ?? list[0]?.slug ?? null);
      })
      .catch(error => {
        if (!cancelled) {
          setCharactersError(
            messageOf(error, "Не удалось загрузить персонажей фреймдаты")
          );
        }
      })
      .finally(() => {
        if (!cancelled) setCharactersLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, [reloadToken]);

  useEffect(() => {
    if (!selectedSlug) {
      setDetail(null);
      return;
    }

    let cancelled = false;
    setDetailLoading(true);
    setDetailError(null);
    setAliasError(null);

    void framedataApi
      .getCharacter(selectedSlug)
      .then(result => {
        if (!cancelled) setDetail(result);
      })
      .catch(error => {
        if (!cancelled) {
          setDetailError(
            messageOf(error, "Не удалось загрузить удары персонажа")
          );
        }
      })
      .finally(() => {
        if (!cancelled) setDetailLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, [selectedSlug]);

  useEffect(() => {
    const normalized = query.trim();

    if (!normalized) {
      setSearchResult(null);
      setSearchError(null);
      setSearchLoading(false);
      return;
    }

    let cancelled = false;
    setSearchLoading(true);
    setSearchError(null);

    const timer = window.setTimeout(() => {
      void framedataApi
        .search(normalized, { limit: 100 })
        .then(result => {
          if (!cancelled) setSearchResult(result);
        })
        .catch(error => {
          if (!cancelled) {
            setSearchResult(null);
            setSearchError(messageOf(error, "Не удалось выполнить поиск"));
          }
        })
        .finally(() => {
          if (!cancelled) setSearchLoading(false);
        });
    }, 300);

    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [query]);

  const updateAliases = useCallback(
    (aliases: string[]) => {
      setDetail(current => (current ? { ...current, aliases } : current));
      setCharacters(current =>
        current.map(character =>
          character.slug === (detail?.slug ?? selectedSlug)
            ? { ...character, aliases }
            : character
        )
      );
    },
    [detail?.slug, selectedSlug]
  );

  const handleAddAlias = async () => {
    const alias = aliasInput.trim();

    if (!alias || !selectedSlug) return;

    setAliasBusy(true);
    setAliasError(null);

    try {
      const aliases = await framedataApi.addAlias(selectedSlug, alias);
      updateAliases(aliases);
      setAliasInput("");
    } catch (error) {
      setAliasError(messageOf(error, "Не удалось добавить алиас"));
    } finally {
      setAliasBusy(false);
    }
  };

  const handleRemoveAlias = async (alias: string) => {
    if (!selectedSlug) return;

    setAliasBusy(true);
    setAliasError(null);

    try {
      const aliases = await framedataApi.removeAlias(selectedSlug, alias);
      updateAliases(aliases);
    } catch (error) {
      setAliasError(messageOf(error, "Не удалось удалить алиас"));
    } finally {
      setAliasBusy(false);
    }
  };

  const moveColumns = useMemo<ColumnsType<FramedataMove>>(
    () => [
      {
        title: "Команда",
        dataIndex: "command",
        key: "command",
        width: 130,
        render: value => <code className={styles.command}>{value}</code>,
      },
      {
        title: "Название",
        dataIndex: "name",
        key: "name",
        width: 190,
        render: value => value || "—",
      },
      {
        title: "Старт",
        dataIndex: "startUpFrame",
        key: "startUpFrame",
        width: 90,
        render: value => value || "—",
      },
      {
        title: "Блок",
        dataIndex: "blockFrame",
        key: "blockFrame",
        width: 80,
        render: value => value || "—",
      },
      {
        title: "Хит",
        dataIndex: "hitFrame",
        key: "hitFrame",
        width: 80,
        render: value => value || "—",
      },
      {
        title: "CH",
        dataIndex: "counterHitFrame",
        key: "counterHitFrame",
        width: 80,
        render: value => value || "—",
      },
      {
        title: "Уровень",
        dataIndex: "hitLevel",
        key: "hitLevel",
        width: 100,
        render: value => value || "—",
      },
      {
        title: "Урон",
        dataIndex: "damage",
        key: "damage",
        width: 90,
        render: value => value || "—",
      },
      {
        title: "Восстановление",
        dataIndex: "recovery",
        key: "recovery",
        width: 120,
        render: value => value || "—",
      },
      {
        title: "Теги / стойка",
        key: "tags",
        width: 240,
        render: (_, move) => {
          const tags = listMoveTags(move);

          return tags.length > 0 ? (
            <div className={styles.tags}>
              {tags.map(tag => (
                <Tag key={tag}>{tag}</Tag>
              ))}
            </div>
          ) : (
            "—"
          );
        },
      },
    ],
    []
  );

  const searchColumns = useMemo<
    ColumnsType<FramedataSearchResponse["items"][number]>
  >(
    () => [
      {
        title: "Персонаж",
        dataIndex: "characterName",
        key: "characterName",
        width: 140,
      },
      {
        title: "Команда",
        key: "command",
        width: 130,
        render: (_, item) => (
          <code className={styles.command}>{item.move.command}</code>
        ),
      },
      {
        title: "Название",
        key: "name",
        render: (_, item) => item.move.name || "—",
      },
      {
        title: "Старт",
        key: "startup",
        width: 90,
        render: (_, item) => item.move.startUpFrame || "—",
      },
      {
        title: "Блок",
        key: "block",
        width: 80,
        render: (_, item) => item.move.blockFrame || "—",
      },
      {
        title: "Хит",
        key: "hit",
        width: 80,
        render: (_, item) => item.move.hitFrame || "—",
      },
      {
        title: "Урон",
        key: "damage",
        width: 90,
        render: (_, item) => item.move.damage || "—",
      },
    ],
    []
  );

  return (
    <div className={styles.panel}>
      <section className={styles.hero}>
        <div>
          <h2>Фреймдата Tekken 8</h2>
          <p>
            Поиск по всем ударам или выберите персонажа, чтобы открыть его
            мувлист и алиасы.
          </p>
        </div>
        <Input
          size="large"
          allowClear
          prefix={<Search size={16} aria-hidden="true" />}
          placeholder="devil jin 2+3, dj 1+2 или 2+3"
          aria-label="Глобальный поиск по фреймдате"
          value={query}
          onChange={event => setQuery(event.target.value)}
          className={styles.searchInput}
        />
      </section>

      {query.trim() && (
        <Card className={styles.card} title="Результаты поиска">
          {searchLoading ? (
            <StateBlock.Loading description="Ищем удары..." />
          ) : searchError ? (
            <Alert type="error" showIcon message={searchError} />
          ) : searchResult && searchResult.items.length > 0 ? (
            <>
              <p className={styles.hint}>
                Найдено: {searchResult.total}
                {searchResult.characterName
                  ? ` · персонаж: ${searchResult.characterName}`
                  : ""}
              </p>
              <Table
                size="small"
                rowKey={item => `${item.characterSlug}-${item.move.command}`}
                columns={searchColumns}
                dataSource={searchResult.items}
                pagination={{ pageSize: 20, showSizeChanger: false }}
                scroll={{ x: 760 }}
                onRow={item => ({
                  onClick: () => {
                    setSelectedSlug(item.characterSlug);
                    setHighlightedCommand(item.move.command);
                  },
                })}
                rowClassName={styles.searchRow}
              />
            </>
          ) : (
            <StateBlock.Empty description="По запросу ничего не найдено." />
          )}
        </Card>
      )}

      <div className={styles.layout}>
        <aside className={styles.roster} aria-label="Персонажи">
          <h3>Персонажи</h3>
          {charactersLoading ? (
            <StateBlock.Loading description="Загружаем персонажей..." />
          ) : charactersError ? (
            <StateBlock.Error
              title="Не удалось загрузить персонажей"
              subTitle={charactersError}
              extra={
                <Button
                  size="small"
                  onClick={() => setReloadToken(value => value + 1)}
                >
                  Повторить
                </Button>
              }
            />
          ) : characters.length === 0 ? (
            <StateBlock.Empty description="Список персонажей пуст." />
          ) : (
            <div className={styles.rosterGrid}>
              {characters.map(character => (
                <button
                  key={character.slug}
                  type="button"
                  className={`${styles.characterCard} ${
                    selectedSlug === character.slug ? styles.selected : ""
                  }`}
                  onClick={() => {
                    setSelectedSlug(character.slug);
                    setHighlightedCommand(null);
                  }}
                >
                  {character.hasImage ? (
                    <img
                      className={styles.portrait}
                      src={character.imageUrl}
                      alt={`Портрет ${character.name}`}
                      loading="lazy"
                    />
                  ) : (
                    <span
                      className={styles.portraitFallback}
                      aria-hidden="true"
                    >
                      🥊
                    </span>
                  )}
                  <span className={styles.characterText}>
                    <strong>{character.name}</strong>
                    <small>
                      {character.aliases.length > 0
                        ? character.aliases.slice(0, 3).join(", ")
                        : "без алиасов"}
                    </small>
                  </span>
                </button>
              ))}
            </div>
          )}
        </aside>

        <section className={styles.detail} aria-live="polite">
          {!selectedSlug ? (
            <StateBlock.Empty description="Выберите персонажа из списка." />
          ) : detailLoading && !detail ? (
            <Card className={styles.card}>
              <StateBlock.Loading description="Загружаем мувлист..." />
            </Card>
          ) : detailError ? (
            <Card className={styles.card}>
              <StateBlock.Error
                title="Не удалось загрузить персонажа"
                subTitle={detailError}
              />
            </Card>
          ) : detail ? (
            <Card className={styles.card}>
              <div className={styles.characterHeader}>
                {detail.hasImage ? (
                  <img
                    className={styles.detailPortrait}
                    src={detail.imageUrl}
                    alt={`Портрет ${detail.name}`}
                    loading="lazy"
                  />
                ) : (
                  <span
                    className={styles.detailPortraitFallback}
                    aria-hidden="true"
                  >
                    🥊
                  </span>
                )}
                <div className={styles.characterInfo}>
                  <h3>{detail.name}</h3>
                  <p className={styles.hint}>
                    {detail.moves.length} ударов · {detail.slug}
                  </p>
                  <div className={styles.aliases}>
                    {detail.aliases.length > 0 ? (
                      detail.aliases.map(alias => (
                        <Tag
                          key={alias}
                          closable={!aliasBusy}
                          onClose={event => {
                            event.preventDefault();
                            void handleRemoveAlias(alias);
                          }}
                        >
                          {alias}
                        </Tag>
                      ))
                    ) : (
                      <span className={styles.hint}>Алиасов пока нет</span>
                    )}
                  </div>
                  <div className={styles.aliasForm}>
                    <Input
                      size="small"
                      value={aliasInput}
                      onChange={event => setAliasInput(event.target.value)}
                      onPressEnter={() => void handleAddAlias()}
                      placeholder="Новый алиас"
                      aria-label="Новый алиас персонажа"
                      disabled={aliasBusy}
                    />
                    <Button
                      size="small"
                      type="primary"
                      icon={<Plus size={14} aria-hidden="true" />}
                      loading={aliasBusy}
                      onClick={() => void handleAddAlias()}
                    >
                      Добавить
                    </Button>
                  </div>
                  {aliasError && (
                    <Alert
                      type="error"
                      showIcon
                      message={aliasError}
                      closable
                      onClose={() => setAliasError(null)}
                    />
                  )}
                </div>
              </div>

              <Table
                className={styles.movesTable}
                size="small"
                rowKey="command"
                columns={moveColumns}
                dataSource={detail.moves}
                expandable={{
                  expandedRowRender: move => <MoveDetails move={move} />,
                }}
                pagination={{ pageSize: 50, showSizeChanger: false }}
                scroll={{ x: 1200 }}
                rowClassName={move =>
                  move.command === highlightedCommand
                    ? styles.highlightedRow
                    : ""
                }
              />
            </Card>
          ) : null}
        </section>
      </div>
    </div>
  );
};

export default FramedataPanel;
