# 配置说明

2026-12-15 按代码实际引用重列。表定义在 `..\Defines\*.xml`，没列在这里的 xlsx 不参与导表。

## 玩法
- `Level.xlsx`：关卡表（示例玩法只用到 id 和富余步数）
- `Global.xlsx`：全局配置
- `Item\`：`Item.xlsx` 道具（不能随便改 id）、`HeadFrameItem.xlsx` 头像和头像框、`Global.xlsx` 道具初始配置
- `Guide\`：引导
- `Localization\`：多语言（`GenLocalization` 会收进目录里所有文件，不要放副本）

## 商业化
- `Shop\Shop.xlsx`：商品和支付 id，关联 Google Sheet（见下）
- `Store\`：商城陈列
- `GiftPack\`：礼包
- `Advertise\`：广告
- `UserSegmentation\`：用户分层（规则三张表由代码按 json 文件名加载，搜表类名搜不到）

## 系统
- `ControlCenter\`：大厅入口、弹窗流程，程序用
- `GameEntry.xlsx`：大厅入口排序
- `RedDot.xlsx`：红点
- `Notification.xlsx`：推送通知
- `Faq\`：客服常见问题
- `BadWordFilter\`：屏蔽词，启动时加载

## 待定
- `RewardsDoubled\`：只有 `RewardsDoubledAniView.cs` 用到它的类型，而这个脚本没有代码或预制体引用。要删得连脚本一起删

## Luban 固定文件
- `__tables__`、`__beans__`、`__enums__`：内容为空，但 `luban.conf` 引用，不能删
- `__template__`：新建表用的空模板

## Google Sheet 同步
- 关联写在 `..\filelist.json`，目前只有 `Shop\Shop.xlsx`
- 同步会用 Sheet 整个覆盖本地 xlsx。Sheet 里没有商品行时不要同步，否则商品表会变空
