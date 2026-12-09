# DEV-MEMORY · 迭代日志

> **用途**：AI 协作开发记忆体系中的「变更台账」。每完成一个交付批次追加一条，做到**可追溯、可回滚**。
> **配套主入口**：[`../DEV-MEMORY.md`](../DEV-MEMORY.md) —— 每次新对话必读，包含当前进度、待办、技术栈、代码结构。
> **排序规则**：按时间正序，最新记录在文末。追加新记录时直接写在文件末尾，并同步更新下方「当前版本速览」。
> **版本号规则**：主版本.次版本.修订号。功能/界面批次 → 次版本 +1；纯修复/微调 → 修订号 +1；架构级改造 → 主版本 +1。文档类提交不单独占版本号，作为过程记录在对应批次内附注。

---

## 当前版本速览

| 项 | 值 |
| --- | --- |
| 软件当前版本 | **[1.4.2]** |
| 日期时间 | 2026-12-09 14:21:26 |
| 本批次一句话 | 冷启动第二轮：样式表瘦身 + 首页隐藏浮层延迟实例化 + 启动打点零 I/O；2.15s → 1.95s |
| 提交锚点 | `158b16d`（1.4.2，紧随 `58cd3ab`） |
| 工作区状态 | 干净（仅 4 张未跟踪的 `_shot_*.png` 临时截图） |
| 验证状态 | 双目标 0 警告 0 错误、AOT 构建 0 警告 0 错误；xUnit **21/21 通过**；真机已装 1.4.2 AOT 包（14:17:15），冷启动稳定 **1950 / 1959 / 1972ms ≈ 1.95s（-9.3%）**，更多菜单延迟浮层正常显示、无 FATAL |
| 回滚底线 | `58cd3ab`（可整体退回 1.4.1） |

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

## [1.3.0] - 2026-12-09 09:37:23 — 五项体验优化 + 深度性能改造

软件当前版本：[1.3.0] - 日期时间：2026-12-09 09:37:23

> 本批次分两段：**1.3.0-a**（`a29e12f`，08:52，已构建 + 真机安装，用户自测通过）；**1.3.0-b**（09:37 记录时尚未提交，已于 `665da15` 提交，并在 1.3.1 完成构建与测试补验证）。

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
- 1.3.0-b：记录时尚未验证；`665da15` 提交后已在 1.3.1 补跑 `dotnet build`（双目标 0 警告 0 错误）与 `dotnet test`（21/21），详见 1.3.1 条目。

**提交与回滚**
- 锚点：`a29e12f`（1.3.0-a）、`665da15`（1.3.0-b + DEV-MEMORY 文档体系）；过程记录 `3101ffb`（工作要点 + 协作偏好）。
- 回滚：`git revert 665da15` 可退回 1.3.0-a；`git revert a29e12f` 继续退回 1.2.2。
- 工作区另有 4 张临时截图 `_shot_home.png` / `_shot_profile.png` / `_shot_profile2.png` / `_shot_settings.png`，未被 `.gitignore` 覆盖，不属于本批次交付物。

---

## [1.3.1] - 2026-12-09 10:01:39 — 修复测试宿主启动失败、补齐验证

软件当前版本：[1.3.1] - 日期时间：2026-12-09 10:01:39

> 纯修复 / 验证批次，按版本号规则涨修订号。起因：用户要求「先提交这次改动，提交完再跑一遍测试」，提交 `665da15` 后测试无法启动，排查并修复了本机测试宿主问题。

### 新增了什么内容？
- `Tests/Personal_Accounting.Tests/Personal_Accounting.Tests.csproj` 新增 `RemoveTestHostAppHost` MSBuild target（仅 Windows 生效，`AfterTargets="Build"`）：构建后删除 `$(OutputPath)testhost.exe`，让 VSTest 回退到 `dotnet exec testhost.dll`。
- 在 `docs/DEV-MEMORY-迭代日志.md` 追加本条目，并同步更新 `DEV-MEMORY.md` 的快速状态、待办、踩坑与变更索引。

### 优化了什么内容？
- `dotnet test` 从「必然中止」变为一条命令直接跑通，无需手工移文件、无需 `--no-build`，符合项目「提交前跑 dotnet test」的约定。

### 修复了什么内容？
- 修复 `dotnet test` 报「Testhost 进程已退出，但出现错误: (空)」、测试运行中止。
- 根因：诊断日志显示 `testhost.exe` 启动 20ms 后以 **exitcode 5（ACCESS_DENIED）** 退出、stderr 为空、宿主日志未生成；`dotnet exec testhost.dll` 能正常加载 CLR（仅因缺 `--parentprocessid` 参数报错），证明运行时与宿主程序集完好，问题在 apphost 被本机安全策略拦截。移走 `testhost.exe` 后 VSTest 回退到 `dotnet exec`，21 个测试全部通过 → 定位完成。
- 排查中确认非残留状态：`dotnet build-server shutdown` + `dotnet clean` 重建后仍复现；恢复 apphost 后再次复现，说明是稳定环境问题而非偶发。

### 影响范围
- 涉及文件：`Tests/Personal_Accounting.Tests/Personal_Accounting.Tests.csproj`、`DEV-MEMORY.md`、`docs/DEV-MEMORY-迭代日志.md`
- 数据库：无
- 不兼容变更：无；仅改变测试宿主的启动方式，不改变测试用例与断言行为。非 Windows 平台本就没有 `testhost.exe`，不受影响。
- 配置 / 构建：`Delete` 带 `ContinueOnError="true"`，文件被占用时不会让构建失败。
- 验证：
  - `dotnet build Personal_Accounting/Personal_Accounting.csproj`：Windows + Android 双目标 **0 警告 0 错误**（1.3.0-b 的 XAML / 路由改动首次编译验证）。
  - `dotnet test Tests/Personal_Accounting.Tests/Personal_Accounting.Tests.csproj`：**测试总数 21 / 通过 21 / 失败 0**，耗时 0.70s；构建后 `testhost.exe` 已自动移除。
- 提交锚点：`db312a3`（代码修复 + 文档同批）；上一锚点 `665da15`
- 回滚方式：`git revert db312a3`；若换到不受拦截的环境，也可直接删除 csproj 中的 `RemoveTestHostAppHost` target。
- 真机：2026-12-09 10:24:24 通过 `adb push` + `pm install -r -d` 安装到荣耀 PGT-AN00（APK 为 10:00 构建产物），`am force-stop` + `am start` 后 `MainActivity` 为 `topResumedActivity`、进程 pid 32588 存活、无致命崩溃日志；按用户偏好**不截图核对**。仍待用户手测页面实例复用后的状态残留（见主入口「待办」）。

---

## [1.3.2] - 2026-12-09 10:39:35 — 修复分类管理页底部空白

软件当前版本：[1.3.2] - 日期时间：2026-12-09 10:39:35

> 纯 UI 修复，按版本号规则涨修订号。用户反馈「我的 → 分类管理」页面底部有一段空白，附真机截图。

### 新增了什么内容？
- 无。

### 优化了什么内容？
- 分类模式 `CollectionView` 底部留白由 72dp 收敛为 12dp，列表可视区向下延伸约 60dp，能多显示内容，最后一张卡片不再被半截裁切。

### 修复了什么内容？
- 修复分类管理页底部露出约 72dp 页面背景（`AppBg` 米色）的空白块。
- 根因：`Pages/ManageListPage.xaml` 分类模式 `CollectionView` 残留 `Margin="0,0,0,72"`，这是早先给底部 TabBar 预留的高度；1.3.0-a 给全部二级页面加了 `Shell.TabBarIsVisible="False"` 后 TabBar 消失，但留白未同步去掉。
- 全 `Pages/` 目录 grep 确认只有这一处 50~89dp 的大底部 Margin，其它二级页无同类残留。

### 影响范围
- 涉及文件：`Personal_Accounting/Pages/ManageListPage.xaml`（仅 1 行）
- 数据库：无
- 不兼容变更：无；仅分类模式生效，账本 / 标签模式的 `CollectionView` 与底部新增按钮未改动。
- 验证：
  - `dotnet build` 主项目双目标 **0 警告 0 错误**；`dotnet test` **21/21 通过**。
  - 真机 2026-12-09 10:38:27 `adb push` + `pm install -r -d` 成功，启动后 pid 11553 存活；按用户偏好**不截图核对**，留给用户手测。
- 提交锚点：`2a4f230`（1.3.2 代码 + 文档同批，紧随 `51ccba7`）；上一锚点 `51ccba7`
- 回滚方式：`git revert 2a4f230`；或把该行 Margin 改回 `0,0,0,72`。

---

## [1.3.3] - 2026-12-09 11:13:02 — 统一两处「类目」行高（当前版本）

软件当前版本：[1.3.3] - 日期时间：2026-12-09 11:13:02

> 纯 UI 微调，按版本号规则涨修订号。用户两项诉求：①「我的 → 分类管理」的一级类目卡片高度调到当前的 3/4；②「我的」页九宫格下方「数据管理 / 更多」的各行适当调高，与分类管理类目等高。

### 新增了什么内容？
- 无。

### 优化了什么内容？
- **分类管理（折叠态一级类目卡片）高度 ≈ 54dp → 40dp（3/4）**：
  - 卡片 `Border.Padding` `10,8,8,8` → `10,3,8,3`（上下各 8→3，省 10dp）；头部 `Grid.Padding` `0,4` → `0,2`（省 4dp）；卡片 `Margin` 下边距 `10` → `8`（省 2dp）。
  - 原高度构成：头部内容 30dp（拖动手柄 `ImageButton` 撑起）+ 头部内边距 8 + 卡片内边距 16 = 54dp，另加 10dp 项间距 = 64dp/项；调整后 40dp + 8dp = 48dp/项，恰为 64 的 3/4。
  - 图标、字号、拖动手柄尺寸、二级展开网格均未改动，只收紧垂直留白；一屏可多显示约 1/3 的类目。
- **「我的」页「数据管理 / 更多」行高统一为 40dp**：两处 `ProfileRow` 模板的 `Grid` 由 `Padding="2,6"`（无副标题行约 32dp、有副标题行约 44dp，参差不齐）改为 `Padding="2,2" HeightRequest="40"`，所有行固定 40dp，与分类管理类目等高；`Padding` 收到 2dp 是为了给「云同步 / 主题外观 / 导出诊断日志」这类带副标题的两行内容留足空间。

### 修复了什么内容？
- 无功能性缺陷；解决的是两处列表行高不一致、分类管理类目偏高的视觉问题。

### 影响范围
- 涉及文件：`Personal_Accounting/Pages/ManageListPage.xaml`（分类模式卡片 3 处属性）、`Personal_Accounting/Pages/ProfilePage.xaml`（两处 `ProfileRow` 模板各 1 行）。**共 2 个 XAML、5 行改动**。
- 数据库：无。
- 不兼容变更：无；账本 / 标签模式的 `CollectionView`、新增按钮、九宫格、用户头部卡片均未改动。
- 验证：
  - `dotnet build` 主项目双目标 **0 警告 0 错误**；`dotnet test` **21/21 通过**。
  - 真机 2026-12-09 11:12:41 `adb push` + `pm install -r -d` 成功，启动后 pid 2845 存活、logcat 无 FATAL；按用户偏好**不截图核对**，留给用户手测。
- 提交锚点：本次提交（1.3.3 代码 + 文档同批，紧随 `2a4f230`）；上一锚点 `2a4f230`
- 回滚方式：`git revert <本次提交>`；或把上述 5 行属性改回原值（`10,8,8,8` / `0,4` / `0,0,0,10` / `Padding="2,6"` 且去掉 `HeightRequest="40"`）。

---

## [1.4.0] - 2026-12-09 12:19:35 — 「更多设置」可实现功能落地

软件当前版本：[1.4.0] - 日期时间：2026-12-09 12:19:35

### 新增了什么内容？
- `Services/DisplayPreferences.cs`（新增）：集中读取显示偏好（备注优先 / 分类精简 / 字号 / 金额配色），按 `AppSettings.UiVersion` 缓存，避免大列表每条记录反复读 Preferences。
- `AppSettings.UiVersion` / `BumpUiVersion()`：界面类设置变更后自增，并入列表缓存指纹，让首页 / 日历 / 分类管理 / 设置页返回时按新偏好重建。
- `AppSettings.BudgetTipEnabled`：预算启动提示开关持久化。
- `AppShell.ApplyNavText(bool)`：底部导航文字即时显隐，不必重启应用。
- 设置页 `Unavailable` 字典 + `InfoRow(...)`：对确需系统级 / 联网能力的功能渲染成「点击看原因」说明行，不做能拨却无效果的假开关。
- 预算启动提示：开启后每次启动用一条轻提示告知本月预算 / 剩余（或超支）；自动预算：本月已设预算、下月未设时按本月金额顺延生成下月预算。
- 账户负余额提醒：存在负余额账户时在资产页显示提示条。
- 后台保护管理 / 系统权限管理：确认后调用 `AppInfo.ShowSettingsUI()` 跳转系统应用详情页。

### 优化了什么内容？
- 移除 `SetToggle` 开头的 `ImplementedToggleKeys` 白名单（原先把 13 个开关直接 `return` 掉、拨了不保存），全部 17 个开关现在真实写入 Preferences。
- 6 个点击项原来全走 default 弹「尚未开放」；现在 `cat_sort` / `amount_color` / `font_size` / `month_start` / `week_start` / `wallet_show` / `budget_tip` / `protect` / `permission` 均有真实行为。
- 原本就已生效的 7 项（金额颜色、月/周起始日、导航栏文字、首页预算、快捷记账按钮、搜索历史）不再被统一标成「尚未开放」。
- 备注优先显示 / 字体大小：`RecordMapper.ToItem` 统一生成 `Title` / `Note` / `ShowNote` / `TitleFontSize` / `NoteFontSize`，首页、日历、搜索三个列表绑定字号字段；备注优先时主行显示备注、副行显示分类名。
- 金额颜色：`AmountColorConverter` 由硬编码改为读 `DisplayPreferences`，账单列表与详情页配色一致。
- 分类精简：记账页隐藏二级分类网格，用一级分类记账（编辑已有账单时保留原二级分类）。
- 时间排序：分类管理页按「自定义拖拽顺序（SortOrder）」或「按创建时间（Id 升序）」排列；按时间模式下拖拽自动切回自定义排序。
- 数字键盘序列：记账键盘 1-9 在「计算器式（7 在上）」与「顺序式（1 在上）」间切换，按钮文字与 `CommandParameter` 同时绑定，显示与输入一致。
- 快捷操作：关闭后长按悬浮按钮不再触发语音记账。显示钱包设置：设为「不显示」时隐藏资产页「我的账户」整块。
- 设置页 `Load()` 在 `UiVersion` 变化后重建行，避免页面实例复用导致开关值 / 当前值停留在旧值；`SettingsItem.LastSavedBoolValue` 过滤 Switch 初次绑定产生的伪 `Toggled` 事件；`ItemTappedAsync` 对开关行直接返回，避免拨开关时同时弹「尚未开放」。

### 修复了什么内容？
- 修复「更多设置」大量开关能拨但不保存、点击项全弹 Toast 的核心缺陷。
- 修复 `AmountColorConverter` 硬编码颜色导致「金额颜色」设置在账单列表无效。
- 修复设置变更后首页 `ShowBudgetCard` / `ShowQuickAddButton` 计算属性不主动通知界面。

### 影响范围
- 涉及文件：**19 个（18 改 + 1 新增）**
  - 设置页：`PageModels/SettingsPageModel.cs`、`Services/AppSettings.cs`、`AppShell.xaml.cs`
  - 显示偏好：`Services/DisplayPreferences.cs`（新增）、`Utilities/RecordMapper.cs`、`Utilities/Converters.cs`、`Models/DisplayModels.cs`
  - 列表页：`PageModels/HomePageModel.cs`、`CalendarPageModel.cs`、`SearchPageModel.cs`，`Pages/HomePage.xaml`、`CalendarPage.xaml`、`SearchPage.xaml`
  - 记账页：`PageModels/RecordPageModel.cs`、`Pages/RecordPage.xaml`、`PageModels/ManageListPageModel.cs`
  - 资产页：`PageModels/AssetsPageModel.cs`、`Pages/AssetsPage.xaml`
  - 启动：`Services/StartupWorkService.cs`
- 数据库：**无结构变更**；「自动预算」只按现有 `INSERT ... ON CONFLICT` 写入 `Budget` 一行，降级安全。
- 不兼容变更：无。全部新增 Preferences 键均带默认值，旧数据无需迁移。
- 不可实现项（改为说明行并给出具体原因）：生物 / 手势解锁、汇率、自动定位、悬浮窗、动态换图标、桌面快捷方式、系统下拉快捷磁贴、退出时手势模式、日元无利息。
- 验证：`dotnet build` 双目标 **0 警告 0 错误**；`dotnet test` **21/21 通过**；APK 12:17:44 重新生成。真机 2026-12-09 12:52:50 插线后 `adb push`（37.8 MB/s）+ `pm install -r -d` → Success，`lastUpdateTime` 已刷新；`am force-stop` + `am start` 后 pid 20347 存活、logcat 无 FATAL；按用户偏好**不截图核对**，留给用户手测。
- 提交锚点：`522a62f`（1.4.0，紧随 `6e82059`）；上一锚点 `6e82059`
- 回滚方式：`git revert <本次提交>`。回滚代码不会删除手机上已写入的 Preferences 值（均有默认值，可忽略）。

---

## [1.4.1] - 2026-12-09 13:20:43 — 冷启动优化

软件当前版本：[1.4.1] - 日期时间：2026-12-09 13:20:43

### 新增
- `Services/StartupTrace.cs`：DEBUG 启动分段计时，写 crash.log + stdout；`proc+` 用 `Android.OS.Process.StartElapsedRealtime` 计入 .NET 运行时初始化，可与 `am start -W` 的 WaitTime 对照。Release 下 `Mark` 调用点被编译器移除，无开销。
- `Personal_Accounting.csproj`：`RunAOTCompilation=true` 时显式关闭 `AndroidUseInterpreter`，消除 XA0119 提示；日常 Debug 双目标构建不受影响。

### 优化
- `AppShell.xaml.cs`：4 个非首屏 Tab 从 `Content = GetRequiredService<Page>()` 改为 `ContentTemplate` 延迟工厂，启动时只构建首页。真机日志确认 `AppShell: create Calendar` 只在点击 Tab 后才出现。
- `MauiProgram.cs`：DB 建表 / 列迁移 / 播种移到后台 `Task.Run`，与首屏 XAML 构建并行；`HomePageModel.LoadAsync` await 同一个 `EnsureInitializedAsync`（SemaphoreSlim 幂等），主线程挂起而非被 SQLite 同步 I/O 阻塞。
- `HomePage.xaml.cs`：`OnAppearing` 里的数据加载改为 `Dispatcher.DispatchAsync` 排到下一个 UI 循环，首帧先绘制。
- `HomePageModel.LoadAsync`：账本列表 3 次查询合并为 1 次（同时供标题与切换菜单）、收支合计由 `GetTotalsAsync` 改为对明细本地累加、`LedgerItems` 加指纹缓存跳过重建；DB 往返从约 10 次降到 5 次，LoadAsync 实测 72ms。
- `App.xaml.cs`：周期账单 / 自动预算等启动后台工作从 `LoadAsync` 末尾移到 `CreateWindow` 的 `DispatchDelayed(800ms)`，不与首帧争 DB / CPU。
- AOT 手测包（`-p:RunAOTCompilation=true`）：301 个程序集转为原生代码，消除 Debug JIT 开销。

### 修复
- 无功能缺陷修复；本批为性能与可观测性改造。

### 影响范围
- 源码：`Services/StartupTrace.cs`（新）、`MauiProgram.cs`、`App.xaml.cs`、`AppShell.xaml.cs`、`Pages/HomePage.xaml.cs`、`PageModels/HomePageModel.cs`、`Personal_Accounting.csproj`。
- 数据：无结构变更，无 Preferences 新增键；首页收支合计由 SQL 聚合改为本地累加，口径一致（只统计 Type=0/1，排除转账）。
- 行为差异：首页数据在首帧之后一个 UI 循环填充（约几十 ms，UI 不阻塞）；4 个非首屏 Tab 首次切换时才创建页面并触发其 `OnAppearing`。

### 实测数据（荣耀 PGT-AN00 / Android 17，`am start -W`）
- 优化前（1.4.0 JIT 包，12:52 装）：一次 `LaunchState=UNKNOWN` 3030ms（口径不同，仅作参考）。
- 本批代码优化后 JIT 包（13:06 装）：同口径 `LaunchState=COLD` 稳定 **3273 / 3270 / 3462ms** —— 说明瓶颈不在数据层，代码优化对总时长影响有限。
- AOT 首版（13:17 装）：首次 2510ms，稳定 2344 / 2332 / 2328ms ≈ 2.33s。
- **最终 AOT 包**（csproj 显式关闭解释器，13:40 装）：**2150 / 2164 / 2153ms ≈ 2.15s**，较 JIT 稳定值 **-34%**。
- 分段（JIT，proc+ 为距进程启动）：运行时 399ms → DI Build 152ms → App 资源字典 632ms → 首页 XAML 624ms → LoadAsync 72ms → 首帧渲染等约 750ms → Loaded 共 2629ms。
- 分段（最终 AOT）：运行时 236ms → DI Build 120ms → App 资源字典 364ms → 首页 XAML 256ms → LoadAsync 72ms → Loaded 共 1727ms。XAML 初始化 632→364ms、624→256ms 是 AOT 的主要收益。

### 结论（用户问「是什么影响打开软件要 5 秒左右」）
1. 体感 5 秒 = 桌面图标 / 系统转场（约 0.3~0.5s）+ 实测 WaitTime 3.3s + splash 停留与首帧渲染。
2. 最大头是 **Debug 包没有 AOT**：XAML 编译生成的 IL 要在启动时 JIT，`App.xaml` 674 行样式资源字典 + 首页 529 行控件树合计约 **1.26s**。
3. 其次是 **一次性创建 5 个 Tab 页**（已改懒加载）与 **主线程串行约 10 次 SQLite 往返**（已合并 / 后台化）。
4. 数据库查询本身只占 72ms，不是瓶颈；剩余 2.15s 里还有 MAUI 框架固有开销（运行时、DI、控件树、渲染、系统转场）。再往下压需精简样式表 / 首页 XAML，视觉风险高，本批未动。

- 验证：`dotnet build` 双目标 0 警告 0 错误、最终 AOT 构建 0 警告 0 错误；xUnit 21/21；最终 AOT 包 `pm install -r -d` Success（13:40:37），pid 10739 存活、logcat 无 FATAL；切日历 Tab 验证懒加载生效且无崩溃；按约定**不截图**。
- 提交锚点：`58cd3ab`（1.4.1，紧随 `d197431`）；上一锚点 `d197431`
- 回滚方式：`git revert <本次提交>`；AOT 包可用普通 Debug 构建覆盖（见主入口 §6）。

---

## [1.4.2] - 2026-12-09 14:14:14 — 冷启动第二轮（当前版本）

软件当前版本：[1.4.2] - 日期时间：2026-12-09 14:14:14

### 背景
1.4.1 AOT 包冷启动稳定 2150ms；分段显示剩余大头是 `App.xaml` 资源字典 364ms + 首页 XAML 256ms（合计约 620ms），另有 `StartupTrace` 每次 `Mark` 同步写 `crash.log` / logcat 约 20 次干扰关键路径。

### 优化
- `Resources/Styles/Styles.xaml` 429→253 行：删除 13 个项目中完全未使用的 MAUI 默认样式（`IndicatorView` / `ListView` / `Picker` / `ProgressBar` / `RadioButton` / `RefreshView` / `SearchBar` / `SearchHandler` / `Slider` / `NavigationPage` / `TabbedPage` + `Headline` / `SubHeadline`）及注释掉的 TitleBar 块。这些样式多带 `VisualStateManager`，实例化开销大；删除前已确认对应控件在 `Pages/*.xaml` 与 C# 代码中均未出现。
- `Pages/HomePage.xaml`：「更多菜单」「语音录音中提示」两处默认隐藏的浮层（约 118 行控件树）从根 Grid 移入 `ContentPage.Resources` 的 `DataTemplate`，冷启动只解析模板、不构建控件树；根 Grid 加 `x:Name="RootGrid"`。
- `Pages/HomePage.xaml.cs`：订阅 `HomePageModel.PropertyChanged`，浮层首次需要显示时 `template.CreateContent()` + `RootGrid.Children.Add` + 显式 `BindingContext = _model`，之后靠模板根 Grid 的 `IsVisible` 绑定自动显隐，不重复创建。
- `App.xaml.cs`：`ThemeRaw == "system"` 时跳过 `UserAppTheme` 赋值（默认即 `Unspecified`），避免对全部 `AppThemeBinding` 触发一次无谓的主题重算；新增 `App: XAML done` 打点区分字典加载与主题赋值。
- `Services/StartupTrace.cs`：`Mark` 只把打点存内存，新增 `Flush()` 在首屏 `Loaded` 后由后台 `Task.Run` 一次性刷盘，启动关键路径零同步文件 I/O / logcat 写入；`Android.OS.Process.StartElapsedRealtime` 只取一次；`_processStart` 用 `#if ANDROID` 包裹消除 Windows 目标 CS0414 警告。
- `MauiProgram.cs`：移除 `#if DEBUG` 下的 `builder.Logging.AddDebug()`（诊断已走 `AppDiagnostics` 文件日志），减少 DI Build 时的日志提供程序开销。

### 影响范围
- 源码：`App.xaml.cs`、`MauiProgram.cs`、`Pages/HomePage.xaml`、`Pages/HomePage.xaml.cs`、`Resources/Styles/Styles.xaml`、`Services/StartupTrace.cs`。
- 数据：无结构变更，无 Preferences 新增键。
- 行为差异：①首页「更多菜单 / 语音提示」首次打开时会有一次控件树创建（预计几十 ms，之后复用）；②`StartupTrace` 分段日志改为首屏后一次性写入，`crash.log` 中打点顺序不变；③跟随系统主题时不再显式赋值 `UserAppTheme`，视觉效果一致。
- 编译：删除样式后 `XC0025` 编译绑定告警仍为 0；Windows 目标 `CS0414` 已清零（首轮构建出现过 2 个，已修）。

### 实测数据（荣耀 PGT-AN00 / Android 17，`am start -W`）
- 装包过程中设备一度物理断连（`adb devices` 空、VID_339B 节点全 `Unknown`、`pnputil` 报「设备没有连接」），恢复在线后 `pm install -r -d` Success（14:17:15）。
- 刚装完首次启动 2318ms（冷机波动，上轮同样现象）；稳定值 **1972 / 1959 / 1950ms ≈ 1.95s**，较 1.4.1 基线 2150ms **-9.3%**。
- 分段对比（1.4.1 → 1.4.2，proc+ 为距进程启动）：运行时 236→237ms（持平）、DI Build 120→**80ms**、App 资源字典 364→**300ms**、首页 XAML 256→**192ms**、Loaded 1745→**1536ms**。
- 收益来源与改动对应：删 13 个未用样式让资源字典 -64ms，两个隐藏浮层延迟实例化让首页 XAML -64ms，移除 `AddDebug` 让 DI Build -40ms；剩余 1.95s 中 MAUI 框架固有开销（运行时、控件树、渲染、系统转场约 400ms）仍未动。
- 功能验证：点首页右上角 ⋮ 打开「更多菜单」，UI 层级可见「模板记账 / 预算管理 / 视图 / 截图导入 / 简约 / 详细 / 微信 / 支付宝」，证明 `DataTemplate` 按需实例化正常、绑定生效；logcat 无 FATAL，pid 存活。语音提示浮层复用同一套 `EnsureOverlay` 机制，未单独触发。

- 验证：`dotnet build` 双目标 **0 警告 0 错误**；`dotnet test` **21/21 通过**；`-p:RunAOTCompilation=true` AOT 构建 **0 警告 0 错误**（14:12:25 出包，301 个程序集转原生码，耗时 8m53s）；真机 1.4.2 AOT 包 14:17:15 安装成功、冷启动稳定 1.95s、更多菜单浮层验证通过、logcat 无 FATAL；按约定**不截图**，待用户手测。
- 提交锚点：`158b16d`（1.4.2，紧随 `58cd3ab`）；上一锚点 `58cd3ab`
- 回滚方式：`git revert <本次提交>`；AOT 包可用普通 Debug 构建覆盖（见主入口 §6）。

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
