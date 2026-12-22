import {
  Avatar,
  Button,
  Checkbox,
  Input,
  Select,
  Space,
  Tabs,
  Tag,
  Typography,
} from "antd";
import type { ColumnsType } from "antd/es/table";
import {
  ArrowUpDown,
  Plus,
  RefreshCw,
  Search,
  Trash2,
  User,
} from "lucide-react";
import { useCallback, useMemo } from "react";
import { Link, useNavigate } from "react-router-dom";
import { useShallow } from "zustand/react/shallow";

import { DataTable, StateBlock } from "@/components/ui";
import TwitchAccountsStatus from "@/components/TwitchAccountsStatus/TwitchAccountsStatus";
import { useAsyncResource } from "@/shared/hooks";
import { useToastModal } from "@/shared/utils/ToastModal";

import HelloVideoTab from "./components/HelloVideoTab/HelloVideoTab";
import TwitchUserDeleteModal from "./components/TwitchUserDeleteModal";
import {
  selectProcessedUsers,
  type SortField,
  useTwitchUsersStore,
} from "./store/useTwitchUsersStore";
import styles from "./TwitchUsersPage.module.scss";
import type { TwitchUserViewModel } from "./TwitchUsersPage.types";

const { Text } = Typography;

const roleTags = (user: TwitchUserViewModel) => (
  <Space wrap size={[4, 4]}>
    {user.isBroadcaster && <Tag>Broadcaster</Tag>}
    {user.isModerator && <Tag>Mod</Tag>}
    {user.isVip && <Tag>VIP</Tag>}
    {user.isInBlockList && <Tag color="red">Blocked</Tag>}
    {!user.isBroadcaster &&
      !user.isModerator &&
      !user.isVip &&
      !user.isInBlockList && <Tag>Follower</Tag>}
  </Space>
);

const TwitchUsersPage: React.FC = () => {
  const { showToast } = useToastModal();
  const navigate = useNavigate();

  const loadUsers = useTwitchUsersStore(state => state.loadUsers);
  const isLoading = useTwitchUsersStore(state => state.isLoading);
  const storeError = useTwitchUsersStore(state => state.error);
  const searchQuery = useTwitchUsersStore(state => state.searchQuery);
  const setSearchQuery = useTwitchUsersStore(state => state.setSearchQuery);
  const sortField = useTwitchUsersStore(state => state.sortField);
  const sortDirection = useTwitchUsersStore(state => state.sortDirection);
  const setSortField = useTwitchUsersStore(state => state.setSortField);
  const toggleSortDirection = useTwitchUsersStore(
    state => state.toggleSortDirection
  );
  const hideFollowers = useTwitchUsersStore(state => state.hideFollowers);
  const setHideFollowers = useTwitchUsersStore(state => state.setHideFollowers);
  const processedUsers = useTwitchUsersStore(useShallow(selectProcessedUsers));
  const openDeleteConfirm = useTwitchUsersStore(
    state => state.openDeleteConfirm
  );

  const {
    loading: resourceLoading,
    error: resourceError,
    retry,
  } = useAsyncResource(async () => {
    const result = await loadUsers();
    if (result && !result.success) {
      showToast(result);
    }
    return result;
  }, [loadUsers, showToast]);

  const handleRefresh = useCallback(() => {
    void loadUsers().then(result => {
      if (result && !result.success) {
        showToast(result);
      }
    });
  }, [loadUsers, showToast]);

  const handleSortFieldChange = useCallback(
    (value: SortField) => {
      setSortField(value);
    },
    [setSortField]
  );

  const handleSortDirectionToggle = useCallback(() => {
    toggleSortDirection();
  }, [toggleSortDirection]);

  const columns = useMemo<ColumnsType<TwitchUserViewModel>>(
    () => [
      {
        title: "Пользователь",
        key: "user",
        render: (_value, user) => (
          <Space size="middle">
            <Avatar
              src={user.profileImageUrl ?? undefined}
              size={48}
              icon={user.profileImageUrl ? undefined : <User size={24} />}
              style={{
                backgroundColor: user.profileImageUrl
                  ? undefined
                  : "var(--site-text-tertiary)",
              }}
              aria-label={`Аватар ${user.displayName}`}
            />
            <div>
              <div
                style={{ color: user.chatColor ?? undefined, fontWeight: 600 }}
              >
                {user.displayName}
              </div>
              <Text type="secondary" style={{ fontSize: 12 }}>
                @{user.userLogin}
              </Text>
              {user.aliasNickname && (
                <div>
                  <Text
                    type="secondary"
                    style={{ fontSize: 11, fontStyle: "italic" }}
                  >
                    TTS: {user.aliasNickname}
                  </Text>
                </div>
              )}
            </div>
          </Space>
        ),
      },
      {
        title: "Роль",
        key: "role",
        render: (_value, user) => roleTags(user),
      },
      {
        title: "Действия",
        key: "actions",
        width: 220,
        render: (_value, user) => (
          <Space>
            <Button
              size="small"
              onClick={() => navigate(`/twitch-users/${user.twitchId}/edit`)}
              aria-label={`Редактировать ${user.displayName}`}
              data-testid={`button-edit-${user.twitchId}`}
            >
              Редактировать
            </Button>
            <Button
              size="small"
              danger
              icon={<Trash2 size={14} />}
              onClick={() => openDeleteConfirm(user.twitchId, user.displayName)}
              aria-label={`Удалить ${user.displayName}`}
              data-testid={`button-delete-${user.twitchId}`}
            >
              Удалить
            </Button>
          </Space>
        ),
      },
    ],
    [navigate, openDeleteConfirm]
  );

  const loading = isLoading || resourceLoading;
  const errorText = storeError || (resourceError ? resourceError.message : "");

  if (errorText) {
    return (
      <div className={styles.pageContainer} data-testid="twitch-users-page">
        <StateBlock.Error
          title="Ошибка загрузки пользователей"
          subTitle={errorText}
          extra={
            <Button onClick={retry} aria-label="Повторить загрузку">
              Повторить
            </Button>
          }
          data-testid="error-state"
        />
        <TwitchUserDeleteModal />
      </div>
    );
  }

  return (
    <div className={styles.pageContainer} data-testid="twitch-users-page">
      <div className="flex flex-col gap-4">
        <TwitchAccountsStatus />
        <div className={styles.header}>
          <h1>Пользователи Twitch</h1>
        </div>

        <Tabs
          defaultActiveKey="users"
          items={[
            {
              key: "users",
              label: "Пользователи",
              children: (
                <>
                  <div
                    className="flex flex-wrap items-center gap-2"
                    role="toolbar"
                    aria-label="Панель управления пользователями"
                  >
                    <Input
                      placeholder="Поиск..."
                      prefix={<Search size={16} aria-hidden="true" />}
                      value={searchQuery}
                      onChange={event => setSearchQuery(event.target.value)}
                      style={{ width: 200 }}
                      allowClear
                      data-testid="input-search"
                      aria-label="Поиск пользователей"
                    />
                    <Select
                      value={sortField}
                      onChange={handleSortFieldChange}
                      size="small"
                      style={{ width: 140 }}
                      data-testid="select-sort"
                      aria-label="Поле сортировки"
                      options={[
                        { value: "displayName", label: "По имени" },
                        { value: "userLogin", label: "По логину" },
                        { value: "role", label: "По роли" },
                      ]}
                    />
                    <Button
                      size="small"
                      icon={
                        <ArrowUpDown
                          size={14}
                          className={
                            sortDirection === "desc" ? "rotate-180" : ""
                          }
                          aria-hidden="true"
                        />
                      }
                      onClick={handleSortDirectionToggle}
                      data-testid="button-sort-direction"
                      aria-label="Переключить направление сортировки"
                    />
                    <Checkbox
                      checked={hideFollowers}
                      onChange={event => setHideFollowers(event.target.checked)}
                      data-testid="checkbox-hide-followers"
                    >
                      Без фоловеров
                    </Checkbox>
                    <Button
                      size="small"
                      icon={<RefreshCw size={14} aria-hidden="true" />}
                      onClick={handleRefresh}
                      loading={loading}
                      data-testid="button-refresh"
                      aria-label="Обновить список"
                    />
                    <Link to="/twitch-users/create">
                      <Button
                        type="primary"
                        size="small"
                        icon={<Plus size={14} aria-hidden="true" />}
                        data-testid="button-create"
                      >
                        Создать
                      </Button>
                    </Link>
                  </div>

                  <DataTable<TwitchUserViewModel>
                    rowKey="twitchId"
                    columns={columns}
                    dataSource={processedUsers}
                    loading={loading}
                    pagination={{ pageSize: 20, showSizeChanger: true }}
                    emptyText={
                      searchQuery || hideFollowers
                        ? "Попробуйте изменить параметры фильтрации"
                        : "Пользователи Twitch пока не загружены"
                    }
                    data-testid="users-table"
                    aria-label="Список пользователей Twitch"
                  />
                </>
              ),
            },
            {
              key: "hello-video",
              label: "Hello video",
              children: <HelloVideoTab />,
            },
          ]}
        />
      </div>

      <TwitchUserDeleteModal />
    </div>
  );
};

export default TwitchUsersPage;
