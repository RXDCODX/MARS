import { Circle } from "lucide-react";

import type { ChannelRewardRecord } from "@/shared/api";

import type { RewardDraft } from "../rewardsState";
import { formatCost, hasUnsavedChanges } from "../rewardsState";
import styles from "../TwitchRewardsPage.module.scss";

interface RewardsListProperties {
  rewards: readonly ChannelRewardRecord[];
  drafts: Record<string, RewardDraft>;
  selectedId: string;
  onSelect: (id: string) => void;
}

const RewardsList: React.FC<RewardsListProperties> = ({
  rewards,
  drafts,
  selectedId,
  onSelect,
}) => (
  <ul className={styles.list} aria-label="Награды канала">
    {rewards.map(reward => {
      const isSelected = reward.id === selectedId;
      const dirty = hasUnsavedChanges(reward, drafts[reward.id] ?? {});

      return (
        <li key={reward.id}>
          <button
            type="button"
            className={styles.listItem}
            aria-current={isSelected ? "true" : undefined}
            aria-describedby={dirty ? `${reward.id}-dirty` : undefined}
            onClick={() => onSelect(reward.id)}
          >
            <span className={styles.itemMain}>
              <span className={styles.itemTitleRow}>
                <span className={styles.itemTitle} title={reward.title}>
                  {reward.title}
                </span>
                {dirty ? (
                  <span id={`${reward.id}-dirty`} className={styles.dirtyMark}>
                    <Circle size={8} aria-hidden="true" fill="currentColor" />
                    <span className={styles.visuallyHidden}>
                      Есть несохранённые изменения
                    </span>
                  </span>
                ) : undefined}
              </span>
              <span className={styles.itemMeta}>
                <span className={styles.itemCost}>
                  {formatCost(reward.cost)} баллов
                </span>
                {reward.isUserInputRequired ? (
                  <span className={styles.itemChip}>Требует ввод</span>
                ) : undefined}
                <span
                  className={styles.itemStatus}
                  data-state={reward.isEnabled ? "on" : "off"}
                >
                  <span className={styles.statusDot} aria-hidden="true" />
                  {reward.isEnabled ? "Включена" : "Выключена"}
                </span>
              </span>
            </span>
          </button>
        </li>
      );
    })}
  </ul>
);

export default RewardsList;
