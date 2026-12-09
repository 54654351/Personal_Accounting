# DEV-MEMORY · 迭代日志

> **用途**：AI 协作开发记忆体系中的「变更台账」。每完成一个交付批次追加一条，做到**可追溯、可回滚**。
> **配套主入口**：[`../DEV-MEMORY.md`](../DEV-MEMORY.md) —— 每次新对话必读，包含当前进度、待办、技术栈、代码结构。
> **排序规则**：按时间正序，最新记录在文末。追加新记录时直接写在文件末尾，并同步更新下方「当前版本速览」。
> **版本号规则**：主版本.次版本.修订号。功能/界面批次 → 次版本 +1；纯修复/微调 → 修订号 +1；架构级改造 → 主版本 +1。文档类提交不单独占版本号，作为过程记录在对应批次内附注。

---

## 当前版本速览

| 项 | 值 |
| --- | --- |
| 软件当前版本 | **[1.3.0]** |
| 日期时间 | 2026-12-09 09:37:23 |
| 本批次一句话 | 五项体验优化 + 分类管理 / 更多设置深度性能改造 |
| 提交锚点 | `a29e12f`（已提交，08:52）+ 工作区未提交改动（09:37） |
| 工作区状态 | **不干净**：8 个已跟踪文件被修改、2 个新文件、4 张临时截图 |
| 验证状态 | 已提交部分：双目标 0 警告 0 错误、xUnit 21/21、真机已安装；**未提交部分尚未构建验证** |
| 回滚底线 | `a29e12f`（已提交部分）；未提交改动需先 `git stash` 或手工备份 |

---

## [1.0.0] - 2026-12-08 14:53:33 — 建立版本基线

软件当前版本：[1.0.0] - 日期时间：2026-12-08 14:53:33

### 新增了什么内容？
- 建立 Git 版本控制，提交优化前的完整代码快照（此前该目录无版本控制）。
- 记录基线，后续所有改动都以此为零点，保证任何一次迭代都能整体回滚。

### 优化了什么内容？
- 无（基线快照，不含功能改动）。

### 修复了什么内容？
- 无。

### 影响范围
- 涉及文件：全量源码
- 数据库：无
- 不兼容变更：无
- 提交锚点：`0288416`
- 回滚方式：`git reset --hard 0288416` 可退回优化前状态（**破坏性操作，执行前先确认工作区**）。

---

## [1.1.0] - 2026-12-08 15:32:39 — 全量优化（数据 / 性能 / 工程 / 体验 / 安全）

软件当前版本：[1.1.0] - 日期时间：2026-12-08 15:32:39

### 新增了什么内容？
- 新增 xUnit 测试项目 `Tests/Personal_Accounting.Tests/`（11 个测试）。
- 新增 `Services/StartupWorkService.cs`（启动后台补账编排）、`Services/AppDiagnostics.cs`（诊断日志）、`Controls/Charts.cs` 的 `ChartTheme`（图表跟随深浅主题）。
- 设置项真正接线：账单月起始日、周起始日、金额颜色、导航栏文字、首页预算、快捷按钮、搜索历史；未实现能力明确标注。
- 导入支持事务、预览与去重；新增诊断日志导出入口。
- 新增中文口语金额解析修复（`Utilities/ChineseNumber.cs`：「十块五」「一块五」）。

### 优化了什么内容？
- 数据层：账本 / 账户删除时级联清理 `RecurringBill`；分类「恢复预设」改为删除自定义分类并迁移账单与周期规则引用；周期补账限最近 90 天 / 每次 200 条，批量事务写入。
- 性能：PRAGMA 只在初始化时设置；标签分批查询；搜索筛选下沉到 SQL；统计刷新加取消令牌 + 200ms 防抖 + 重试入口。
- 工程：8 个 `XC0025` 编译绑定告警通过 `x:DataType` / item 注入命令清零。
- 安全：`AndroidManifest.xml` 关闭 `allowBackup`、移除无用网络权限。

### 修复了什么内容？
- 备份恢复前缺少校验 → 加入 `integrity_check` + `RequiredTables` 表校验 + 自动留底 + `SqliteConnection.ClearAllPools()`。

### 影响范围
- 涉及文件：`Data/AppDatabase.cs`、`Data/LedgerRepository.cs`、`Data/AccountRepository.cs`、`Data/CategoryRepository.cs`、`Data/TransactionRepository.cs`、`Data/RecurringBillRepository.cs`、`Services/RecurringBillService.cs`、`Services/QuickRecordParser.cs`、`PageModels/StatsPageModel.cs`、`Utilities/ChineseNumber.cs`、`Controls/Charts.cs`、`Platforms/Android/AndroidManifest.xml`、`Tests/**`、`Directory.Build.props`（obj 重定向）
- 数据库：无表结构变更；备份恢复流程增加校验环节
- 不兼容变更：无（旧库可直接升级）
- 提交锚点：`48010ee`；过程记录 `fce8d40`（工作日志）、`71838c6`（真机部署要点）
- 验证：Windows / Android 双目标构建 0 警告 0 错误；xUnit 11/11 通过
- 回滚方式：`git revert 48010ee`

---

## [1.1.1] - 2026-12-08 16:04:44 — 首页语音记账按钮角标微调

软件当前版本：[1.1.1] - 日期时间：2026-12-08 16:04:44

### 新增了什么内容？
- 无。

### 优化了什么内容？
- 首页悬浮记账按钮右下角小加号：由 `add_24_regular` 字体图标（13pt）改为 Grid + 两个 `BoxView` 绘制（9dp 臂长、2dp 线宽、圆角 1），线条更粗更清晰。
- 位置由 `Margin="0,0,7,8"` 调为 `0,0,10,11`，向左上移动约 10 物理像素。

### 修复了什么内容？
- 修复 FluentUI 字体只有 Regular 字重、给图标加 `FontAttributes="Bold"` 会导致字形消失的问题。

### 影响范围
- 涉及文件：`Pages/HomePage.xaml`
- 数据库：无
- 不兼容变更：无
- 提交锚点：`3655c00`
- 验证：真机连续截图确认麦克风居中、加号清晰不重叠
- 回滚方式：`git revert 3655c00`
- 踩坑记录：MAUI 的 `Margin` 单位是 dp，3x 屏下 10dp ≈ 30px，不能直接按「10 像素」加成 10dp。

---

## [1.2.0] - 2026-12-08 16:35:30 — 日历切页性能 + 分类管理页按效果图重构

软件当前版本：[1.2.0] - 日期时间：2026-12-08 16:35:30

### 新增了什么内容？
- 分类管理页按参考效果图重构：顶部「支出 / 收入」文字 Tab + 分享中心 + 更多；可关闭提示条（`Preferences` 记忆）；「新增分类」卡片置于列表头部；一级分类卡片展开后显示 5 列二级图标网格；≡ 手柄弹出上移 / 下移 / 编辑 / 新增二级 / 删除；新增与编辑页补「一级分类：xxx」面包屑。
- 新增 `Utilities/LunarHelper.cs` 农历能力与 `LunarHelperTests`。

### 优化了什么内容？
- 日历卡顿根因治理：新增 `TransactionRepository.DataVersion` 静态版本号（写操作后自增），月份与版本未变则跳过重建；`Days` 改 `IReadOnlyList` 整体替换（一次通知）；`ItemSizingStrategy="MeasureFirstItem"`；农历结果进 `ConcurrentDictionary` 缓存；`OnAppearing` 加 `_loading` 防重入。
- 实测 `dumpsys gfxinfo`：冷进入 185 帧 / 99 分位 300ms → 热切换 74 帧 / 99 分位 44ms。

### 修复了什么内容？
- 农历初一文案截断 → `GetShortLunarText` 对初一回传「冬月 / 腊月」。
- 删除废弃的 `Utilities/CategoryRowTemplateSelector.cs`。

### 影响范围
- 涉及文件：`PageModels/CalendarPageModel.cs`、`Pages/CalendarPage.xaml(.cs)`、`Data/TransactionRepository.cs`、`PageModels/ManageListPageModel.cs`、`Pages/ManageListPage.xaml(.cs)`、`Pages/CategoryEditPage.xaml(.cs)`、`Utilities/LunarHelper.cs`、`Tests/**`
- 数据库：无
- 不兼容变更：无
- 提交锚点：`42d8eb7`
- 验证：Windows / Android 双目标 0 警告 0 错误；xUnit 16/16 通过
- 回滚方式：`git revert 42d8eb7`
- 备注：「分享中心」当时明确提示尚未开放；分类排序为菜单式上移 / 下移，非长按拖拽。

---

## [1.2.1] - 2026-12-08 17:18:13 — 日历页按效果图二次重做、图标尺寸修正

软件当前版本：[1.2.1] - 日期时间：2026-12-08 17:18:13

### 新增了什么内容？
- 日历「选哪天看哪天明细」：格内农历与金额二选一，选中日绿色圆角块白字，未来日期淡化，周末绿色；右上角日历记账 + ⋮ 菜单（上 / 下月、回到今天），左右滑动切月，点「今」回今天；汇总行「农历 + 收 / 支 / 余」，明细为独立白卡。

### 优化了什么内容？
- 42 个日期格改为构造时创建一次并复用同一批 `CalendarDay` 实例，翻月 / 选日只改属性由绑定刷新，不再销毁重建控件。
- `LoadAsync` 在「数据版本 + 月份 + 选中日」都没变时直接 return，热路径零数据库、零布局。
- 明细由 `ObservableCollection` 逐条 `Add` 改为 `IReadOnlyList` 整体赋值，并加 `_dayLoadToken` 丢弃过期查询。
- 月份切换由 Grid 重排改为就地 `Update`，5 / 6 行高度自动收缩。
- 分类管理页图标尺寸按反馈修正：返回箭头缩小、展开三角改 Fluent chevron 并放大、≡ 手柄缩小但保留 30dp 触控区。

### 修复了什么内容？
- 父容器挂 `SwipeGestureRecognizer` 会吞掉子控件 `Tap` → 改为只在 `DaysGrid` 上挂一个 Tap，用 `e.GetPosition` 换算行列索引，滑动与点击共存。
- `ImageButton` 的 `WidthRequest` 不决定字形大小、`AspectFit` 会放大填满 → 统一 `Aspect="Center"` + 调 `FontImageSource.Size`（返回键 16、chevron 14、≡ 13）。

### 影响范围
- 涉及文件：`Models/CalendarDay.cs`、`PageModels/CalendarPageModel.cs`、`Pages/CalendarPage.xaml(.cs)`、`Pages/ManageListPage.xaml`、`Pages/CategoryEditPage.xaml`
- 数据库：无
- 不兼容变更：无
- 提交锚点：`3630773`
- 验证：双目标 0 警告 0 错误；xUnit 16/16；`dumpsys gfxinfo` 连切 5 次首页↔日历：531 帧、Janky 1.13%、p50 7ms、p99 23ms；真机截图确认点选 / 切月 / 回今天 / 空状态
- 回滚方式：`git revert 3630773`

---

## [1.2.2] - 2026-12-08 17:46:03 — 年月滚轮选择、自定义智能分类、我的页性能

软件当前版本：[1.2.2] - 日期时间：2026-12-08 17:46:03

### 新增了什么内容？
- 日历年月可点击选择：新增 `Controls/WheelPicker.cs`（40dp 行高、滚动停止 110ms 吸附、中间项放大加粗）；年月标题点击弹层，右侧「今」回今天。
- 新增「分类关键词 / 自定义智能分类」整套功能：`SmartKeyword` 实体、`Data/SmartKeywordRepository.cs`、`Pages/SmartKeywordListPage.xaml(.cs)`、`Pages/SmartKeywordEditPage.xaml(.cs)`、`PageModels/SmartKeyword*PageModel.cs`、`Controls/CategoryPickerSheet.cs`，并在 `MauiProgram.cs` 注册 `keywords` / `keywordedit` 路由。
- 一句话记账接入智能分类：`QuickRecordParser.MatchCategory` 先走 `SmartKeyword.Flatten`（长关键词优先），命中以规则分类为准。
- 新增 `SmartKeywordTests`（拆分关键词、全角空格 / 顿号、长关键词优先）。

### 优化了什么内容？
- 我的页卡顿：三组列表只构建一次；九宫格由 `CollectionView` 改 `FlexLayout + BindableLayout`；`ProfileRow` 改 `ObservableObject` 让主题名原地刷新；条数 + 首日期合并为 `GetSummaryAsync` 一次查询并按 `DataVersion` 缓存；行点击去掉覆盖整行的透明 Button，改 Grid 上的 `TapGestureRecognizer`。
- 分类编辑页图标选择重做：主图标 / 夜间图标两行共用同一片 `FlexLayout`，只建一次并延迟 120ms 构建，控件数从约 400 降到约 190。
- 新增一级分类页：返回箭头缩小、标题按 parent 区分「新增一级分类 / 新增子分类」。
- 修复九宫格只显示 6 项：`FlexLayout.Basis="25%"` + 水平 Padding 溢出 → 改 `24% + Grow=1 + Shrink=1` 且水平 Padding=0，恢复 4 列 2 行 8 项。

### 修复了什么内容？
- 弹层遮罩改为独立 BoxView 铺在卡片下方（而非给父 Grid 挂 Tap），避免卡片内点击冒泡关掉弹层。

### 影响范围
- 涉及文件：`Controls/WheelPicker.cs`、`Pages/CalendarPage.xaml(.cs)`、`Models/Entities.cs`、`Data/SmartKeywordRepository.cs`、`Data/CategoryRepository.cs`、`Services/QuickRecordParser.cs`、`MauiProgram.cs`、`Pages/ProfilePage.xaml(.cs)`、`PageModels/ProfilePageModel.cs`、`Data/TransactionRepository.cs`、`Pages/CategoryEditPage.xaml(.cs)`、`Tests/**`
- 数据库：**新增 `SmartKeyword` 表**（未加入备份 `RequiredTables`，旧备份恢复后自动补建）
- 不兼容变更：无；删除分类 / 恢复预设时会同步清理对应关键词规则
- 提交锚点：`c260721`
- 验证：双目标 0 警告 0 错误；xUnit 21/21 通过
- 备注：本轮真机未验证（当时手机未连接，APK 已重建待安装）
- 回滚方式：`git revert c260721`

---

## [1.3.0] - 2026-12-09 09:37:23 — 五项体验优化 + 深度性能改造（当前版本）

软件当前版本：[1.3.0] - 日期时间：2026-12-09 09:37:23

> 本批次分两段：**1.3.0-a 已提交**（`a29e12f`，08:52，已构建 + 真机安装，用户自测通过）；**1.3.0-b 仍在工作区未提交**（09:37，尚未构建验证）。

### 新增了什么内容？

**1.3.0-a（已提交）**
- 标签管理支持收入类型：`TagRepository` 新增 `GetByTypeAsync(TxType)`、`AddAsync(name, type)`；分类 / 标签页按当前 Tab 过滤与新增，按钮文案随 Tab 变「新增收入 / 支出标签」。

**1.3.0-b（未提交）**
- 新增 `Services/CachedRouteFactory.cs`：可复用页面实例的 Shell 路由工厂，`manage` / `settings` 两个重页面第二次进入几乎零成本。
- 新增 `Services/PerfTrace.cs`：DEBUG 专用性能探针，记录「点击 → 目标页首帧」各阶段耗时并写入 `crash.log`。
- 新增 `SettingsHeader` / `SettingsRowTemplateSelector` 与两套 `DataTemplate`，把设置页改造成扁平列表 + `CollectionView` 虚拟化。

### 优化了什么内容？

**1.3.0-a（已提交）**
- 日历右下角悬浮按钮的小加号去掉白色圆底，改成与首页一致的两个 `BoxView`（13×13 容器、9×2 / 2×9 白色臂、`Margin="0,0,10,11"`）。
- 底部导航栏：给 20 个二级页面 XAML 根统一加 `Shell.TabBarIsVisible="False"`，5 个主 Tab 页不加 → 进二级页隐藏、返回主页面自动显示。
- 我的页头像文字固定「鹏」（去掉按昵称首字覆盖的逻辑，昵称仍可改）。
- 卡顿优化：分类管理 `CategoryRow` 增加 `SetChildren` / `SyncChildren`，二级网格只在展开时灌入 `Children`；`LoadAsync` 按 `CategoryRepository.DataVersion` + mode / tab / onlyLedger / ledgerId 缓存跳过重建；`OnAppearing` 延迟 120ms。更多设置 `SettingsPageModel` 改 `_built` 只建一次、12 组用 `List` 收集后一次性整体赋值。
- 顺带修复我的页九宫格末两项被裁（见 1.2.2 同因）。

**1.3.0-b（未提交）**
- `MauiProgram.cs`：`manage` / `settings` 从 `AddTransientWithShellRoute` 改为 `AddTransient` + `Routing.RegisterRoute(..., CachedRouteFactory<T>)`，路由在 `builder.Build()` 之后注册。
- 设置页由「12 组嵌套 `BindableLayout`（约 300 个控件）」改为「拍平成 `ObservableCollection<object>` 交给 `CollectionView` 虚拟化」，只创建屏幕内十来行；`SettingsGroup.Items` 由 `ObservableCollection` 改 `List`；用 `IsLastOfGroup` / `Corners` / `ShowDivider` 靠圆角把多行拼成一张卡片。
- 去掉 `Resources/Styles/Styles.xaml` 中 `Label` 隐式样式的 `VisualStateManager` 状态组（每个 Label 都实例化一组 VSM 状态，实测明显拖慢列表项创建，且 Label 几乎不会 Disabled）。
- 分类管理 / 更多设置去掉 `OnAppearing` 里空等 120ms 的延迟（数据已缓存、列表已虚拟化，空等反而多一段空白期），改为直接加载并埋点计时。
- `ProfilePage.xaml.cs` 在磁贴 / 行点击处埋 `PerfTrace.Tap()`，用于定位「点击 → 首帧」耗时。

### 修复了什么内容？
- 标签管理「收入」Tab 点了没反应：根因是 `OnCurrentTabChanged` 一律调用 `LoadCategoriesAsync`，改为按 mode 重载；`ShowTypeTabs` 让账本管理页隐藏类型 Tab。
- `TagRepository` 每个查询前补 `await _db.EnsureInitializedAsync()`，保证 `Type` 列迁移已完成。

### 影响范围

**涉及文件**
- 1.3.0-a（已提交）：`Pages/CalendarPage.xaml`、`ProfilePageModel.cs`、`ProfilePage.xaml`、20 个二级页面 XAML、`Data/AppDatabase.cs`、`Data/TagRepository.cs`、`Models/Entities.cs`、`PageModels/ManageListPageModel.cs`、`Pages/ManageListPage.xaml.cs`、`PageModels/SettingsPageModel.cs`、`Pages/SettingsPage.xaml.cs`
- 1.3.0-b（未提交，8 改 + 2 新增）：`MauiProgram.cs`、`PageModels/ManageListPageModel.cs`、`PageModels/SettingsPageModel.cs`、`Pages/ManageListPage.xaml.cs`、`Pages/ProfilePage.xaml.cs`、`Pages/SettingsPage.xaml`、`Pages/SettingsPage.xaml.cs`、`Resources/Styles/Styles.xaml`；新增 `Services/CachedRouteFactory.cs`、`Services/PerfTrace.cs`

**数据库**
- `Tag` 表新增 `Type INTEGER NOT NULL DEFAULT 0`，并配套 `EnsureColumnAsync(conn, "Tag", "Type", "INTEGER NOT NULL", "0")` 迁移（旧库自动补列，无需手工升级）。

**不兼容变更**
- 数据层：无。
- 行为层（1.3.0-b）：`ManageListPage` / `SettingsPage` 的页面实例**由「每次导航新建」变为「复用」**，`OnAppearing` 会被重复调用，页面内的临时状态需在 `OnAppearing` 中自行重置；这是本批次唯一需要重点回归的地方。

**配置 / 构建**
- 无新增 NuGet 包；`PerfTrace.Log` 带 `[Conditional("DEBUG")]`，Release 构建零开销。
- `csproj` 的 `ApplicationDisplayVersion` 仍为 `1.0`、`ApplicationVersion` 仍为 `1`，**与本文迭代版本号 1.3.0 尚未对齐**，正式发版前需同步。

**验证**
- 1.3.0-a：Windows / Android 双目标 0 警告 0 错误；xUnit 21/21；真机 `adb push` + `pm install -r -d` 安装成功并启动（pid 20968）；用户明确回复「刚才我功能我测试了没问题」。
- 1.3.0-b：**尚未执行 `dotnet build` / `dotnet test` / 真机安装**，是当前唯一的未验证改动。

**提交与回滚**
- 已提交部分锚点 `a29e12f`，过程记录 `3101ffb`（工作要点 + 协作偏好）。
- 回滚已提交部分：`git revert a29e12f`。
- 回滚未提交部分：`git stash push -u -m "1.3.0-b perf WIP"` 保存现场后回到 `a29e12f`；或使用 `git checkout -- <file>` 逐文件丢弃（**不可逆，先备份**）。
- 工作区另有 4 张临时截图 `_shot_home.png` / `_shot_profile.png` / `_shot_profile2.png` / `_shot_settings.png`，未被 `.gitignore` 覆盖，不属于本批次交付物。

---

## 附：文档类提交（不占版本号）

| 提交 | 时间 | 说明 |
| --- | --- | --- |
| `fce8d40` | 2026-12-08 15:33:14 | 记录第一轮优化工作日志 |
| `71838c6` | 2026-12-08 15:39:51 | 记录真机部署过程与 adb 使用要点 |
| `3101ffb` | 2026-12-09 08:52:57 | 记录本轮工作要点与后续协作偏好 |

## 附：回滚速查

```bash
# 查看某次迭代改了哪些文件
git show --stat <commit>

# 撤销某次已提交的迭代（生成反向提交，历史保留，推荐）
git revert <commit>

# 把整个工作区退回到某个版本（破坏性，先确认无未提交改动）
git reset --hard <commit>

# 保存未提交改动现场
git stash push -u -m "WIP: 描述"
```

> 注意：任何涉及数据库表结构变更的迭代，回滚代码**不会**自动回滚本地 SQLite 数据文件。目前所有变更均为「加列 / 加表」型兼容迁移，降级后旧代码会忽略新增列／表，可安全运行；若后续出现删列或改语义的迁移，必须在此处补充数据回滚方案。
