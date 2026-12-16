import { Tabs } from "antd";

import FramedataPanel from "./FramedataPanel";
import TekkenTrackingPanel from "./TekkenTrackingPanel";
import styles from "./TekkenPage.module.scss";

const TekkenPage: React.FC = () => (
  <div className={styles.tabsPage}>
    <Tabs
      defaultActiveKey="framedata"
      size="large"
      items={[
        {
          key: "framedata",
          label: "Фреймдата",
          children: <FramedataPanel />,
        },
        {
          key: "tracking",
          label: "Слежение",
          children: <TekkenTrackingPanel />,
        },
      ]}
    />
  </div>
);

export default TekkenPage;
