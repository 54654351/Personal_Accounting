# DEV-MEMORY · 迭代日志

> **用途**：AI 协作开发记忆体系中的「变更台账」。每完成一个交付批次追加一条，做到**可追溯、可回滚**。
> **配套主入口**：[`../DEV-MEMORY.md`](../DEV-MEMORY.md) —— 每次新对话必读，包含当前进度、待办、技术栈、代码结构。
> **排序规则**：按时间正序，最新记录在文末。追加新记录时直接写在文件末尾，并同步更新下方「当前版本速览」。
> **版本号规则**：主版本.次版本.修订号。功能/界面批次 → 次版本 +1；纯修复/微调 → 修订号 +1；架构级改造 → 主版本 +1。文档类提交不单独占版本号，作为过程记录在对应批次内附注。

---

## 当前版本速览

| 项 | 值 |
| --- | --- |
| 软件当前版本 | **[1.14.0]** |
| 日期时间 | 2026-12-12 |
| 本批次一句话 | 优化「我的 → 更多设置」打开卡顿：列表整体替换只发一次通知，行模板按开关/点击拆分，去掉每行冗余控件 |
| 提交锚点 | 本次改动**未提交**；上一锚点 `158b16d`（1.4.2） |
| 工作区状态 | 1.7.0~1.14.0 未提交改动，一并待提交 |
| 验证状态 | `dotnet test` **62/62**；Windows **0 警告 0 错误**；Android Debug **0 警告 0 错误**；已保留数据安装荣耀 PGT-AN00 并启动无 FATAL |
| 回滚底线 | `158b16d`（可整体退回 1.4.2） |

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

## [1.5.0] - 2026-12-09 14:32:49 — 分类管理重做 + 分类页性能治理 + 首页滚动位置记忆

软件当前版本：[1.5.0] - 日期时间：2026-12-09 14:32:49

### 新增了什么内容？
- **分类管理重做为两层结构**（参考用户提供的效果图）：
  - 父分类行：拖拽手柄、图标、名称、`＋`（新增子分类）、`✎`（编辑）、`🗑`（删除）、`▼/▲`（展开 / 折叠）。
  - 展开后子分类以**独立行**显示（缩进 + 浅底色），每行带 `✎` / `🗑`。
  - 顶部「支出 / 收入」双 Tab；底部「新增分类」按钮新增父分类。
  - 右上角 `⋮` 菜单：显示全部 / 仅当前账本的分类、快捷删除分类、恢复系统分类。
- **新增分类编辑页** `Pages/CategoryEditPage`（新增与编辑复用同一页，路由 `categoryedit`）：
  - 字段：分类名称、主图标、夜间模式图标（留空回退主图标）、仅在当前账本显示开关。
  - 图标选择器按 12 组展示：餐饮 / 购物 / 交通 / 居家 / 娱乐 / 医疗 / 学习 / 人情 / 通讯 / 宠物 / 旅行 / 其他。
- `Category` 模型与表新增两列：`DarkIcon`（夜间模式图标）、`OnlyLedgerId`（>0 时仅在该账本显示）。
- `CategoryRepository` 补全：`GetByIdAsync` / `UpdateAsync` / `GetByLedgerAsync` / `UpdateSortOrderAsync` / `ResetPresetAsync` / `MoveUsageAsync`。
- 新增 `Utilities/CategoryRowTemplateSelector.cs`（父行 / 子行模板选择器）、`Resources/EmojiLibrary.cs`（图标库）。
- **首页滚动位置记忆**：从其他 Tab 返回首页时保持上次浏览位置。

### 优化了什么内容？
- 分类列表由「父行内嵌 `BindableLayout`」改为**扁平列表 + 双模板**：展开 / 折叠只对集合做局部 `Insert` / `RemoveAt`，RecyclerView 增量更新，不再整格重测。
- 列表重建改为整体替换 `ObservableCollection` 实例（只发一次通知），并缓存子分类行（`_childCache`），展开时不再查库。
- 编辑页图标网格由约 585 个 `Button` 改为约 180 个 `Label` + `TapGestureRecognizer`，用单个 `FlexLayout` 自动换行，降低页面打开耗时。
- 切 Tab / 切「仅当前账本」的刷新从 `Task.Run` 后台改集合改为 UI 线程 `async`，并消除一次重复加载。
- 首页 `HomePageModel.LoadAsync` 增加内容指纹 `BuildSignature`（账目 / 分类 / 账户 / 紧凑视图均无变化时跳过 `Groups.Clear()` 重建），既保住滚动位置，也省掉一次全量 UI 重建。

### 修复了什么内容？
- **分类表迁移失效**：`EnsureColumnAsync` 两行调用曾被误写进 `ExecuteAsync` 的 SQL 原始字符串，导致 `DarkIcon` / `OnlyLedgerId` 从未建列，分类页读取时抛异常并卡死页面。已移到字符串外正常调用。
- **`StaticResource` 键类型错误**：`Card` / `MutedLabel` 是 `Style` 而非 `Color`，用于 `BackgroundColor` / `TextColor` 会抛 `XamlParseException` 直接崩页；统一改为 `CardBg/CardBgDark`、`TextSecondary` 等颜色键并配 `AppThemeBinding`。
- 标题使用深色主题色（`TextPrimaryDark`）在浅色主题下几乎不可见，改为 `AppThemeBinding`。
- **DataTemplate 内命令绑定失效**：`RelativeSource AncestorType={x:Type vm:...}`（VM 类型不是 VisualElement）与 `x:Reference`（模板独立命名域）都解析不到；统一改为 code-behind `Clicked` 事件 + `sender.BindingContext` 取行数据。
- 分类管理页 `BindingContext` 在 `OnAppearing` 时尚未赋值导致 NRE；改为构造函数注入 `_model` 并显式 `BindingContext = model`（与项目其他页面一致）。
- `ManageListPage` / `CategoryEditPage` 补 `Shell.NavBarIsVisible="False"`（消除双标题栏）与返回按钮。
- Debug APK 走 Fast Deployment 导致 `adb install` 后缺程序集崩溃；`csproj` 增加 Debug 配置 `EmbedAssembliesIntoApk=true`。

### 影响范围
- 源码：`Models/Entities.cs`、`Data/AppDatabase.cs`、`Data/CategoryRepository.cs`、`PageModels/ManageListPageModel.cs`、`PageModels/CategoryEditPageModel.cs`（新增）、`PageModels/HomePageModel.cs`、`Pages/ManageListPage.xaml(.cs)`、`Pages/CategoryEditPage.xaml(.cs)`（新增）、`Utilities/Converters.cs`、`Utilities/CategoryRowTemplateSelector.cs`（新增）、`Resources/EmojiLibrary.cs`（重写）、`Resources/Styles/Theme.xaml`、`App.xaml`、`MauiProgram.cs`、`Personal_Accounting.csproj`、`Directory.Build.props`。
- 数据库：`Category` 表新增 `DarkIcon TEXT`、`OnlyLedgerId INTEGER NOT NULL DEFAULT 0`；`CREATE TABLE` 与 `PRAGMA table_info` + `ALTER TABLE` 兼容迁移同步更新，旧库启动自动补列，降级安全。
- 行为差异：分类仅支持两层（三级及以下不支持）；「恢复系统分类」会删除全部自定义分类并重新播种预设分类；「快捷删除分类」先把引用账单转移到「其他支出 / 其他收入」再删除预设父分类。
- 验证：Android Debug 构建 0 错误；真机（荣耀 PGT-AN00）手测通过：进入分类管理、展开 / 折叠、新增子分类（保存后即时出现）、编辑回填与换图标保存、`⋮` 三项目菜单、支出 / 收入 Tab 切换、首页滑动后切日历再返回位置不变。
- 未验证：删除确认与「已被账单引用时拒绝删除」、「快捷删除分类」、「恢复系统分类」、「仅显示当前账本」、账本 / 标签两种模式。
- 提交锚点：本次改动**尚未提交**（当前环境无可用 `git` 命令）；上一锚点 `158b16d`。
- 回滚方式：`git checkout -- <文件>` 撤销未提交改动，或提交后 `git revert <本次提交>`；数据库新增两列为兼容迁移，回滚代码后旧版本会忽略这两列。

---

## [1.5.1] - 2026-12-09 15:18:38 — 分类数据安全修复 + 首页指纹轻量化 + 版本对齐

软件当前版本：[1.5.1] - 日期时间：2026-12-09 15:18:38

### 新增了什么内容？
- `Category` 新增 `IsFallback` 列：标记「其他支出 / 其他收入」为兜底分类，账单迁移的目标**不再依赖名称匹配**，用户改名后依然有效。
- `CategoryRepository.GetRecurringUsageAsync(id)`：查询引用该分类（或其子分类）的周期规则数量，用于删除前提示。

### 优化了什么内容？
- 首页列表指纹由「逐条拼接全量账目字符串」改为轻量版本号组合：`TransactionRepository.DataVersion + CategoryRepository.DataVersion + AppSettings.UiVersion + ledgerId + 日期`；删除 `BuildSignature`。
- 「仅显示当前账本」开关持久化到 `Preferences`（键 `manage_only_ledger`），初始化直接写 backing field，避免触发多余加载。
- 新增分类的 `SortOrder` 改为同级兄弟数（同一父分类 + 同收支类型），不再是该类型全部分类数。

### 修复了什么内容？
- **「恢复系统分类」在预设被删过之后失效**：原逻辑 `if (presetCount == 0)` 才重新播种，用户用「快捷删除分类」删掉预设父分类后再恢复，只删自定义分类、不补回预设。现改为 `SeedCategoriesOnlyAsync` 按 `(ParentId, Name)` 判重逐条补插，可反复调用。
- **账单迁移目标靠名称模糊匹配**：`Name.Contains("其他")` 在用户把「其他支出」改名后失效，导致跳过迁移、随后删分类产生悬空 `CategoryId`。现改用 `IsFallback` 标记；找不到兜底分类时中止并提示。
- **`DeleteAsync` 不校验引用**：引用校验从界面层下沉到仓储层，签名改为 `Task<bool>`；界面层补「有 N 条周期规则引用，删除后将停用」提示。快捷删除与恢复预设也走该校验。
- **无重名校验**：保存前查同级同名（编辑时排除自身），冲突直接提示并中止。
- **应用显示版本未对齐**：`ApplicationDisplayVersion` 1.0 → 1.5.0，`ApplicationVersion` 1 → 10500。
- 顺带修正 `HomePageModel.AddRecordAsync` 与其 XML 注释被挤到同一行的格式问题。

### 影响范围
- 源码：`Models/Entities.cs`、`Data/AppDatabase.cs`、`Data/CategoryRepository.cs`、`PageModels/ManageListPageModel.cs`、`PageModels/CategoryEditPageModel.cs`、`PageModels/HomePageModel.cs`、`Personal_Accounting.csproj`。
- 数据库：`Category` 新增 `IsFallback INTEGER NOT NULL DEFAULT 0`；`EnsureColumnAsync` 补列 + 一次性回填（`IsPreset=1 AND ParentId=0 AND Name LIKE '%其他%'`）；种子 `InsertCategoryAsync` 对「其他支出 / 其他收入」自动置 1。
- 行为差异：删除被周期规则引用的分类时，规则会被停用（`CategoryId=0`）并提前告知用户；恢复预设不再清空并重建全部预设，而是补缺失项，已有预设的 Id 保持不变。
- 验证：Android Debug 构建 0 错误；真机旧库验证通过 —— 启动无异常、快捷删除（移动 1874 条账单 / 删 15 个预设）、恢复系统分类后 15 个预设父分类全部补回、新增分类保存成功、测试分类已清理。
- 未验证：「删除被账单引用分类」的拒绝提示、重名拦截的实际弹窗（中文/英文输入法自动化输入不稳定）、账本与标签两种模式。
- 提交锚点：本次改动**尚未提交**（当前环境无可用 `git` 命令）；上一锚点 `158b16d`。

---

## [1.6.0] - 2026-12-09 15:55:00 — 首页全账本分页列表 + 子分类独立默认图标

软件当前版本：[1.6.0] - 日期时间：2026-12-09 15:55:00

### 新增了什么内容？
- 首页账单列表改为显示**当前账本全部收支**：首屏 20 条，用户滑到底部自动追加 20 条，不设总量上限，可一直滑到第一条记录。
- 子分类拥有**独立默认图标**：种子数据 `ExpenseSeed` / `IncomeSeed` 的子项由 `string[]` 改为 `(Name, Icon)[]`，如 早餐🥐 / 午餐🍱 / 晚餐🍲 / 生鲜食品🥬、公交地铁🚌 / 打车🚖 / 加油⛽ 等。
- 日期分组头跨年份时补年份：非今年记录显示 `2025年12月25日 周四`，今年仍为 `12月25日 周四`，今天/昨天/前天保持原样。

### 优化了什么内容？
- 避免一次性构建 1874 条账单卡片（1800+ 控件）造成的进入卡顿：`TransactionRepository` 新增 `GetPageAsync(ledgerId, offset, limit)`，`HomePageModel` 用 `PageSize=20` + `_pageOffset/_hasMore/_loadingMore` 分页追加。
- 分页状态与顶部统计解耦：顶部「本月收入 / 结余 / 本月支出 / 预算」仍只统计当前账单月，滚动时随列表一起滚走；列表内容指纹变化时才重置分页，单纯滚动加载不参与指纹。
- 跨页同一天用 `Groups[lastIndex] = new DayGroup(合并项)` 原地替换合并，不出现重复日期头，也不触发整列表重排。

### 修复了什么内容？
- 修复「子分类图标与父分类完全一致」的问题（1.5.0 种子数据子分类复用父图标）。
- 旧库一次性回填子分类图标：仅当 `IsPreset=1` 且子分类当前 `Icon` 仍等于父图标时才更新为专属默认图标，用户手动改过的图标不会被覆盖；执行后写 `Preferences` 标记 `seed_child_icon_v2`，后续启动不再重复。
- 「恢复系统分类」补回缺失子分类时，使用子分类自己的默认图标，而不是父分类图标。

### 影响范围
- 源码：`Data/TransactionRepository.cs`、`PageModels/HomePageModel.cs`、`Pages/HomePage.xaml`（`RemainingItemsThreshold=3` + `LoadMoreCommand`、空态文案改「还没有记账」）、`Models/DisplayModels.cs`、`Data/AppDatabase.cs`、`Personal_Accounting.csproj`（显示版本 1.6.0 / 10600）。
- 数据库：无表结构变更；新增一次性数据回填（`Category.Icon`，带 `Preferences` 幂等标记，降级安全）。
- 不兼容变更：无（旧库可直接升级）。
- 验证：Android Debug 构建 0 错误；真机旧库（1874 条）验证——首屏 20 条、连续上滑跨月跨年加载至 2025 年最早记录、跨年日期头带年份、食品餐饮展开后子分类图标各异。
- 未验证：用户手改子分类图标后重启是否保持（自动化无法稳定输入，留待手测）；下拉刷新后分页重置的视觉效果。
- 提交锚点：本次改动**尚未提交**（当前环境无可用 `git` 命令）；上一锚点 `158b16d`。
- 回滚方式：代码回退到 `158b16d`；已回填的图标属于正常展示数据，无需回滚。

---

## [1.7.0] - 2026-12-09 — 资产页重构（账户分组 / 总览口径 / 信用卡充值卡 / 详情与隐藏）

软件当前版本：[1.7.0] - 日期时间：2026-12-09

### 新增了什么内容？
- 资产页账户按**分组**展示：新增 `AccountGroup` 表（Id / LedgerId / Name / SortOrder）与 `Account.GroupId`；默认分组为 资金账户 / 信用账户 / 投资理财 / 债务 / 其他。
- 资产页右上角 `⋯` 菜单：搜索账户（名称/简称/卡号/备注）、资产隐藏、账户排序、新建分组；排序模式下分组与账户均可用 ↑↓ 按钮调整顺序并持久化。
- 点击总资产 / 负资产展开**金额构成面板**；下拉净资产卡或菜单可进入资产隐藏页。
- 报销 / 债务 / 理财三张卡片可点击，进入按类型账户列表页，右下角 `+` 新增时预设该类型。
- 新增**账户详情页**：余额卡、账户信息（类型/分组/卡号/资产统计/额度与可用额度/备注）、最近 20 笔流水（含转入转出）、编辑 / 隐藏 / 删除。
- 新增账户字段：简称 `ShortName`、卡号后四位 `CardNo`、深色图标 `DarkIcon`、分组 `GroupId`、信用卡总额度 `CreditLimit`。
- 账户类型扩充：信用卡 `CreditCard=8`（余额为欠款正数，展示总额度与可用额度）、充值卡 `Prepaid=9`。
- 账户编辑页扩充：简称、卡号、图标选择（Emoji 网格）、分组下拉 + 新建分组、计入总资产开关、信用卡总额度。

### 优化了什么内容？
- 总览口径修正：总资产 = 资金类（现金/银行卡/支付宝/微信/充值卡/其他，且计入总资产）+ 理财 + 应收债务 + 未报销；负资产 = 信用卡欠款 + 应付债务；净资产 = 总资产 − 负资产；隐藏账户一律不参与任何统计。
- 资产页账户项优先显示简称，卡号以「尾号 xxxx」补充；信用卡/应付债务以负号展示并标红。
- 记账页与快速记账页的账户选择改用 `GetVisibleAsync`，隐藏账户不再出现；若全部账户被隐藏，不再自动创建「现金」，避免意外新增。

### 修复了什么内容？
- 信用卡余额方向：`TransactionRepository.ApplyBalanceAsync` 识别信用卡账户，支出增加欠款、收入/还款减少欠款；转账转入信用卡视为还款、从信用卡转出视为增加欠款。
- 旧库一次性初始分组迁移（`Preferences` 键 `account_group_v1`）：为每个账本补默认分组、按类型回填 `GroupId`、把旧版按类型自动置 0 的 `IncludeInNetAssets` 统一置 1（旧版该值无用户开关）。
- 真机发现并修复：**嵌套 `BindableLayout` 内 `TapGestureRecognizer.BindingContext` 为 null**（事件触发但取不到行数据，资产页账户点不进详情）。改为透明 `Button` 覆盖层 + `Clicked` 取 `sender.BindingContext`，资产页账户行、资产隐藏页、按类型列表页统一改造；排序 ↑↓ 也改用 `Button`。

### 影响范围
- 源码：`Models/Enums.cs`、`Models/Entities.cs`、`Models/DisplayModels.cs`、`Data/AppDatabase.cs`、`Data/AccountRepository.cs`、`Data/TransactionRepository.cs`、`PageModels/AssetsPageModel.cs`、`PageModels/AccountEditPageModel.cs`、`PageModels/RecordPageModel.cs`、`PageModels/QuickAddPageModel.cs`、新增 `PageModels/AccountDetailPageModel.cs` / `AssetHidePageModel.cs` / `AssetListPageModel.cs` 与对应 Page、`MauiProgram.cs`、`Personal_Accounting.csproj`（1.7.0 / 10700）。
- 数据库：`Account` 加列（ShortName / DarkIcon / CardNo / GroupId / CreditLimit），新增 `AccountGroup` 表；一次性迁移带幂等标记，降级安全（旧代码忽略新列/表）。
- 不兼容变更：无（旧库可直接升级）。
- 验证：Android Debug 构建 0 错误 0 警告；已装荣耀 PGT-AN00（保留数据升级），实测通过：旧库账户自动归入「资金账户」、资产页分组展示、账户详情页、账户编辑打开与保存、⋯ 菜单、资产隐藏页隐藏/恢复切换；启动无 FATAL、crash.log 无 exception。待手测：金额构成展开、排序持久化、信用卡额度/消费、隐藏后记账账户选择、三卡新增预设类型。
- 提交锚点：本次改动**尚未提交**（当前环境无可用 `git` 命令）；上一锚点 `158b16d`。
- 回滚方式：代码回退到 `158b16d`；已完成的账户分组属于正常展示数据，无需回滚。

---

## [1.7.1] - 2026-12-10 — 账单修改入口 + 首页手动记账入口

软件当前版本：[1.7.1] - 日期时间：2026-12-10

### 背景
用户反馈两点：①智能记账识别错分类 / 收支类型后，账单详情页没有明显入口去修改（底部「编辑」按钮不易发现）；②首页通栏按钮写着「添加一条新记账」，但点进去是智能记账（QuickAdd），与「手动记账」语义不符。参照一木记账文档（bill/ai.html 智能记账、bill/normal.html 手动记账）调整。

### 新增了什么内容？
- 账单详情页顶部汇总卡（分类图标 + 分类名 + 金额）整块可点击，加右侧 chevron 提示，点击直接跳转手动记账页（`RecordPage`）并带入原账单编辑（`record?id=`）。

### 优化了什么内容？
- 首页通栏按钮文案「添加一条新记账」→「手动记账」，单击命令由 `QuickAddCommand`（智能记账）改为 `AddRecordCommand`（打开 `RecordPage` 空白记账页）；右下角悬浮按钮仍为智能记账、长按仍语音，保持不变。
- 编辑已有账单的入口更直观：详情汇总卡 = 编辑，与底部「编辑」按钮等价（复用 `BillDetailPageModel.EditCommand`）。

### 修复了什么内容？
- 无数据层修复（`TransactionRepository.UpdateAsync` 已正确实现「回滚旧余额 → 应用新余额」，含信用卡反向；编辑保存后 `DataVersion` 自增驱动首页列表刷新）。

### 影响范围
- 源码：`Pages/BillDetailPage.xaml`（汇总卡加 `TapGestureRecognizer` + chevron 列）、`Pages/HomePage.xaml`（通栏按钮文案 + 命令）、`Personal_Accounting.csproj`（1.7.1 / 10710）。
- 数据库：无变更。
- 不兼容变更：无。
- 验证：Android Debug 构建 0 错误 0 警告；已装荣耀 PGT-AN00（保留数据升级），实测通过：详情点汇总卡 → 手动记账页正确预填分类/金额/账户；改分类保存 → 返回详情与首页列表刷新、账户余额正确变化；首页「手动记账」按钮 → 空白记账页，保存返回首页；右下角悬浮按钮仍为智能记账、长按仍语音；启动无 FATAL、crash.log 无 exception。
- 未验证（留待手测）：智能记账生成的错分类账单改分类的完整链路；转账类型账单编辑双账户预填与保存；编辑页删除按钮删除后的余额回滚。
- 提交锚点：本次改动**尚未提交**（当前环境无可用 `git` 命令）；上一锚点 `158b16d`。
- 回滚方式：代码回退到 `158b16d`；无数据变更。

---

## [1.7.2] - 2026-12-10 — 语音记账优化（遮罩分支解耦 / 实时反馈 / 快速失败 / 权限与 ROM 兼容）

软件当前版本：[1.7.2] - 日期时间：2026-12-10

### 背景
用户提交了一份按 P0/P1/P2 分级的语音记账问题清单：长按 FAB 语音识别时，App 遮罩与系统识别 UI「打架」（P0-3）、无界面识别无反馈呈「假死」（P0-2）、入口未统一请求麦克风权限（P1-1）、`Application.Context` 创建 `SpeechRecognizer` 在部分 ROM 无回调（P1-2）、15s 超时偏短（P1-3）、`SpeechRequestCode` 与 MAUI 内部冲突风险（P2-1）、失败原因不可区分（P2-3）。同时要求加 `[Voice]` 日志定位走了哪个分支。

### 新增了什么内容？
- `Services/VoiceInput.cs` 引入 `VoicePhase { Idle, LaunchingSystemUi, ListeningNoUi }` 与 `VoiceResult(Text, FailReason)`（含 `Succeeded` / `Ok` / `Fail`），监听方法从 `static` 改为实例方法以触发实例事件。
- 三个实例事件：`PhaseChanged`（驱动遮罩显隐）、`RmsChanged`（0~1 归一化音量，驱动 mic 图标缩放）、`PartialResult`（实时识别文本）。
- **启动看门狗**：`StartListening` 后 4 秒内未收到 `OnReadyForSpeech` 且无结果，判定识别服务不可用，提前返回 `Fail("recognizer_not_ready")`，避免用户干等 30 秒。
- `PageModels/HomePageModel.cs` 新增可观察属性 `MicLevel` / `PartialVoiceText` 与计算属性 `MicScale` / `HasPartialText`，订阅上述三事件；`Pages/HomePage.xaml` 遮罩模板加 mic 图标 `Scale` 绑定与实时文本 Label。
- `HomePageModel.VoiceQuickAddAsync` 按 `FailReason` 分支给不同 Toast（`permission_denied` / `recognizer_unavailable` / `recognizer_not_ready` / `system_ui_timeout` / `no_result` 等）。

### 优化了什么内容？
- **P0-3 遮罩与系统 UI 解耦**：遮罩完全由 `PhaseChanged` 事件驱动，仅 `ListeningNoUi`（无界面回退）显示；系统识别界面分支（`LaunchingSystemUi`）不显示 App 遮罩。`VoiceQuickAddAsync` 不再提前置 `IsVoiceListening=true`，`finally` 兜底复位。
- **P0-2 实时反馈**：`SpeechListener` 补 `OnRmsChanged` / `OnPartialResults` 回调，遮罩内 mic 图标随音量缩放、显示实时识别文本，消除「无反馈假死」。
- **P1-1 入口统一权限**：`ListenAndroidAsync` 两个分支共用前先 `Permissions.RequestAsync<Permissions.Microphone>()`，被拒返回 `Fail("permission_denied")`。
- **P1-2 context**：`SpeechRecognizer` 改用 `Platform.CurrentActivity ?? Android.App.Application.Context`。
- **P1-3 超时**：无界面识别超时 15s → 30s，且 `OnPartialResults` 收到内容后 `cts.CancelAfter(30s)` 重置计时，避免长句被打断。
- **P2-1 requestCode**：`MainActivity.SpeechRequestCode` 由 4102 改为高位值 `0x5102`，避开 MAUI 内部占用。
- **P2-3 失败原因**：系统 UI 60s 超时返回 `system_ui_timeout`、启动失败返回 `system_ui_launch_failed`、无结果返回 `no_result`；无界面分支区分 `recognizer_not_ready` / `timeout` / `recognizer_error`，VM 按原因给不同提示。
- 各分支补 `Debug.WriteLine("[Voice] ...")` 日志（`ResolveActivity` 结果、`fallback`、各阶段回调），logcat 可定位走了哪个分支。

### 修复了什么内容？
- 「系统 UI 没起来时 App 遮罩成唯一可见 UI、一直显示到超时」的假象：遮罩改事件驱动后超时即关；无界面分支也有实时反馈。
- 「识别服务不可用时干等 30 秒」：启动看门狗 4 秒快速失败并提示「当前设备的语音识别服务不可用，请使用手动记账」。

### 影响范围
- 源码：`Services/VoiceInput.cs`（重写）、`Platforms/Android/MainActivity.cs`（`SpeechRequestCode`）、`PageModels/HomePageModel.cs`（事件订阅 + 新属性 + 失败提示分支）、`PageModels/RecordPageModel.cs`（适配 `VoiceResult` 返回值取 `.Text`）、`Pages/HomePage.xaml`（遮罩模板增强）、`Personal_Accounting.csproj`（1.7.2 / 10720）。
- 数据库：无变更。
- 不兼容变更：`VoiceInput.ListenAsync` 返回类型由 `Task<string?>` 改为 `Task<VoiceResult>`，调用点（HomePageModel / RecordPageModel）已同步适配。
- 验证：Android Debug 构建 **0 错误 0 警告**；已装荣耀 PGT-AN00（保留数据升级）。真机 logcat 实测：该设备 `query-activities RECOGNIZE_SPEECH` 返回空（无系统识别界面）→ 走无界面回退；荣耀 `MagicVoiceRecognitionService` 为 `exported=false`、需 `BIND_VOICE_INTERACTION`，第三方 `SpeechRecognizer` 绑定不上（系统日志 `RemoteSpeechRecognitionService: Connection to speech recognition service lost`），`OnReadyForSpeech` 永不回调 → 启动看门狗 4 秒触发 `recognizer_not_ready`，遮罩正确显示后关闭、界面干净回首页、无 FATAL。**注意：此为设备/ROM 限制，非代码缺陷**——在有可用识别服务的设备上（系统 UI 或可绑定的 RecognitionService），走对应分支可正常识别。
- 未验证（留待手测 / 有识别服务的设备）：①系统 UI 分支（有 `RECOGNIZE_SPEECH` Activity 的设备）遮罩不显示、识别结果回填；②无界面分支正常识别时 mic 缩放与实时文本效果、长句超时重置；③`RecordPageModel` 语音入口的返回值适配。
- 提交锚点：本次改动**尚未提交**（当前环境无可用 `git` 命令）；上一锚点 `158b16d`。
- 回滚方式：代码回退到 `158b16d`；无数据变更。

---

## [1.7.3] - 2026-12-10 — 应用名称改为「周家记账」

软件当前版本：[1.7.3] - 日期时间：2026-12-10

### 背景
用户要求把应用名称从「家庭记账 / Family Ledger」改为「周家记账」，用于个人家庭使用。

### 新增了什么内容？
- 无。

### 优化了什么内容？
- 应用显示名统一为「周家记账」：
  - `Platforms/Android/Resources/values/strings.xml`：`Family Ledger` → `周家记账`（默认语言兜底）。
  - `Platforms/Android/Resources/values-zh-rCN/strings.xml`：`家庭记账` → `周家记账`。
  - `Platforms/Android/Resources/values-zh-rTW/strings.xml`：`家庭記帳` → `周家記帳`（繁体对应写法）。
  - `Platforms/Android/Resources/values-ja/strings.xml`：`家計簿` → `周家記帳`（统一品牌）。
  - `Personal_Accounting.csproj`：`ApplicationTitle` `Family Ledger` → `周家记账`（Windows 等平台默认显示名，`Package.appxmanifest` 的 `$placeholder$` 由此填充）。

### 修复了什么内容？
- 无。

### 影响范围
- 源码：`Platforms/Android/Resources/values/strings.xml`、`values-zh-rCN/strings.xml`、`values-zh-rTW/strings.xml`、`values-ja/strings.xml`、`Personal_Accounting.csproj`（含版本 1.7.3 / 10730）。
- 数据库：无变更，包名 `com.sherry.accounting` 不变（保留数据升级）。
- 不兼容变更：无。
- 验证：Android Debug 构建 0 错误 0 警告；已装荣耀 PGT-AN00（保留数据升级，`versionName=1.7.3`）；`aapt dump badging` 确认 `application-label:'周家记账'`、`zh-CN`「周家记账」、`zh-TW/zh-HK` 与 `ja`「周家記帳」；启动正常、数据完整、无 FATAL。
- 说明：荣耀桌面图标名称需等桌面重新加载（重启桌面或重装后生效），`pm install -r` 覆盖安装后桌面快捷方式名称一般即时更新。
- 提交锚点：本次改动**尚未提交**（当前环境无可用 `git` 命令）；上一锚点 `158b16d`。
- 回滚方式：代码回退到 `158b16d`；无数据变更。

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

---

## [1.7.4] - 2026-12-10 15:44 — 华为 ML Kit 语音识别链路修复（未提交）

软件当前版本：[1.7.4] - 日期时间：2026-12-10

### 新增了什么内容？
- `Platforms/Android/HuaweiAsrHelper.cs`（新增、未跟踪）：华为 ML Kit 实时语音识别封装（`MLAsrRecognizer` + `IMLAsrListener`）。
- `Platforms/Android/agconnect-services.json`（新增、未跟踪）：AGC 客户端配置，作为 `assets/agconnect-services.json` 打包；根目录留一份副本。
- `Personal_Accounting.csproj`：ML Kit ASR 及完整 POM 依赖树（`AndroidMavenLibrary`，仅 `ml-computer-voice-asr` 主包 `Bind=true`）、AGC 配置 `AndroidAsset`、AOT 可选开关。

### 修复了什么？（按真机日志逐层收敛）
1. **长按直接闪退**：`AsrListener` 继承 `Java.Lang.Object` 却缺 `(IntPtr, JniHandleOwnership)` 激活构造函数，SDK 回调 `onStartListening` 时抛 `NotSupportedException: Unable to activate instance`（主线程 FATAL）。补激活构造函数 + 静态 `_activeListener` 强引用防 GC + `_tcs?` 空值兜底。
2. **拿不到最终结果**：Intent 未设 `FEATURE`，华为默认 `FEATURE_WORDFLUX`（只走 `OnRecognizingResults`），而封装仅从 `OnResults` 取结果 → 超时。显式 `PutExtra("FEATURE", FEATURE_ALLINONE=12)`。
3. **`please set your app apiKey`**：AGC 自动读取链路未生效，反射 `MLApplication.getInstance().setApiKey()`，从 assets 读 `client/api_key` 显式注入。
4. **`appId is invalid` / 11203(subError 3002)**：非 Gradle(AGCP) 工程 AGC SDK 不会自动读 `assets/agconnect-services.json`，`client/app_id` 为 null、SDK 退化上报包名 `com.sherry.accounting`。反射 `AGConnectServicesConfig.fromContext(context).overlayWith(InputStream)` 把配置灌进默认实例（`Interlocked` 进程内幂等）。方法签名从 `agconnect-core-1.9.1.301.aar` 的 class 常量池核对。

### 后台侧配合（用户操作）
- AGC「我的项目 → API 管理」开启**机器学习服务**（另开近距离通信 / 音频编辑与 ASR 无关）。
- 「项目设置 → 常规」登记 debug 签名 SHA-256 指纹 `E8173B97A0C58D0A00930B2923F913696B14731262509ECAA14A4A0C3E3ECCCD`。
- 修改数据处理位置策略后**重新下载** `agconnect-services.json`：新版 3101B（md5 `b0ee2824…`），新增 `region:"CN"`、`agcgw`、`service.ml.mlservice_url` 等；旧版 1515B 无这些字段。
- 「项目管理 → 认证凭证 / API 客户端」属 **Server SDK** 凭据，与本客户端无关，**无需创建**。

### 影响范围
- 仅 Android 语音识别链路（`HuaweiAsrHelper.cs` + `agconnect-services.json`）；**未动** `VoiceInput` 回退逻辑、权限、错误码透传。
- 数据库无变更。

### 验证
- `dotnet test` 21/21；Android AOT Debug 构建 0 错误（仅第三方 `XA0141` 华为 AAR 页对齐警告）。
- 真机荣耀 PGT-AN00，`lastUpdateTime=15:44:49`；长按后 WebSocket `onOpen` 成功、连续上传音频帧、收到 `onMessage`、`onResult retCode:8 isFinal:true feature:12`、`[HuaweiASR] OnResults` 触发、`phase -> Idle`、无 FATAL。`appId is invalid` / `11203` / `3002` 全部消失。空文本因 adb 模拟长按未真人说话（`onNoSound duration 3035`），待手测。
- 遗留小问题：静音 / 空结果时 `OnResults` 返回空文本，`VoiceInput` 报 `Huawei ASR failed (0: )`，可优化为「未识别到内容」；不阻塞主流程。

### 回滚方式
- 语音相关均为未跟踪新文件：删除 `HuaweiAsrHelper.cs`、`agconnect-services.json`，从 csproj 移除 ML Kit `AndroidMavenLibrary` / `AndroidAsset`，即回到原系统识别链路；无数据库变更，无需数据回滚。

---

## [1.8.0] - 2026-12-11 — 账单详情：日期日历弹窗 + 不计入收支/预算真正生效（未提交）

软件当前版本：[1.8.0] - 日期时间：2026-12-11

### 新增了什么内容？
1. **账单日期可改**（参考 1.jpg / 2.jpg）：账单详情页「账单日期」整行可点，弹出白色圆角日历弹层——大号「12月」+ 年份、周日为首的星期表头、42 格日期（数字 + 农历/节气/常见公历节日）、选中日绿色实心圆、右侧两个淡箭头翻月、「设置时间」行可收起/展开时:分滚轮（复用 `WheelPicker`）、底部「取消 / 确定」。确定后按 `选中日期 + 滚轮时分` 组装 `DateTime` 立即落库并刷新本页日期；明细列表与首页统计随 `DataVersion` 自动刷新。
2. **不计入收支 / 不计入预算两个开关真正生效**（参考 5-8.jpg）：详情页两个 `Switch` 从禁用假开关改为可切换并持久化；开启后在分类标题下方显示浅绿底绿字胶囊小标签（哪个开显示哪个，都开显示两个）；首页、日历、搜索、统计的汇总按新口径重算。
3. 日期文案改为中文格式 `2026年12月10日 15:17`（原为 `2026-12-10 周四 15:17`），「记录时间」同步。

### 两个标记的完整口径（与参考图首页数字差额 7.60 一致）
| 标记 | 明细列表 | 收支 / 结余 / 日历日汇总 / 统计 / 搜索汇总 | 预算占用（剩余预算 / 进度） |
| --- | --- | --- | --- |
| 不计入收支 | 仍显示 | **剔除** | 仍计入 |
| 不计入预算 | 仍显示 | 仍计入 | **剔除** |
| 两个都开 | 仍显示 | 剔除 | 剔除 |

### 修复了什么？
- `Transaction` 实体与 `TxRecord` 表**原本没有这两个字段**：只有 `RecurringBill` 上有，且 `RecurringBillService.BuildTransaction` 生成账单时没有带过去，所以周期规则里的开关是「死设置」。本批在实体、建表、`EnsureColumnAsync` 迁移、`Map` / `Bind` / `INSERT` / `UPDATE`、`GetTotalsAsync` / `GetDailyTotalsAsync` / `GetCategoryTotalsAsync` / `TagRepository.GetTotalsAsync` 全链路补齐；`Map` 用列名探测容错，兼容旧备份恢复后补列完成前的窗口。
- 首页 `budgetExpense` 与 `expense` 分开累加（原来 `remain = budget - expense` 会把「不计入预算」也算进去）；日历 / 搜索的日汇总与总计同样过滤。
- `RecordPageModel` 编辑已有账单时只有 `DatePicker`，`OccurredAt = SelectedDate.Date` 会把时分清零；改为加载时缓存 `TimeOfDay`、保存时拼回，避免刚用日历改的时间被编辑页抹掉。
- `Services/VoiceInput.cs`：给 `RmsChanged` / `PartialResult` 加 `#pragma warning disable CS0067` 注释说明（仅 Android 华为 ASR 分支触发），Windows 目标恢复 **0 警告**（项目硬要求）。
- 顺带清理 AOT 增量包缺 `libmonosgen-2.0.so` 导致冷启动 `UnsatisfiedLinkError` 的安装事故：最终以完整构建的 Debug 包交付，详见「验证」。

### 影响范围
- `Models/Entities.cs`、`Data/AppDatabase.cs`、`Data/TransactionRepository.cs`、`Data/TagRepository.cs`、`Services/RecurringBillService.cs`、`PageModels/HomePageModel.cs`、`PageModels/CalendarPageModel.cs`、`PageModels/SearchPageModel.cs`、`PageModels/RecordPageModel.cs`、`PageModels/BillDetailPageModel.cs`、`Pages/BillDetailPage.xaml(.cs)`、`Services/VoiceInput.cs`、`Personal_Accounting.csproj`（版本号 → 1.8.0 / 10800）。
- `Styles/Theme.xaml` 未新增资源（胶囊颜色用 XAML `AppThemeBinding` 内联色值）。
- 数据库：`TxRecord` **加两列**（`INTEGER NOT NULL DEFAULT 0`），属兼容迁移；`RestoreFromFileAsync` 会把 `_ready=false`，下次初始化自动补列。

### 验证
- `dotnet test` **21/21**；Windows 目标 **0 警告 0 错误**；Android Debug / AOT Debug 均 0 错误（仅第三方 `XA0141` 华为 AAR 页对齐警告）。
- 真机荣耀 PGT-AN00：安装 `lastUpdateTime=2026-12-11 08:59:33`（保留数据升级），冷启动 `COLD 2631ms`、pid 存活、**无 FATAL、无 `no such column`** → 旧库补列迁移成功。
- 按用户约定「不逐项截图核对」，日历弹窗 / 开关 / 标签 / 统计口径留给用户手测。

### 已知限制 / 遗留
- 导出 CSV 未包含两个排除标记列，导出再导入后标记会丢失（本批未动导入导出格式）。
- 参考图 5 中「不计入收支」开启却显示「不计入预算」胶囊标签、图 7「不计入预算」开启反而无标签，判断为参考 App 的文案/刷新不一致；本批按**语义自洽**实现（哪个开显示哪个），若需严格照抄该文案再调整。
- 参考图日历里的「平安夜 / 圣诞节」等公历节日已在弹层内补了常见节日表；农历/节气沿用 `LunarHelper`。
- 语音相关 `HuaweiAsrHelper.cs` / `agconnect-services.json` 与 1.7.0~1.7.4 改动**仍未提交**（连同本批一并待提交）。

### 回滚方式
- 代码：`git reset --hard 158b16d` 可整体退回 1.4.2；本批未提交，可用 `git stash push -u -m "WIP: 1.8.0"` 保存现场后逐文件还原。
- 数据：仅「加列」型迁移，降级后旧代码 `SELECT *` 会多读两列但不依赖，`INSERT` 不写这两列走默认值 0，**无需回滚本地 SQLite 数据文件**。
- 统计口径回退：把 `HomePageModel` / `CalendarPageModel` / `SearchPageModel` 的 `!ExcludeFromIncome` 条件去掉、Repository 统计 SQL 的 `COALESCE(...)=0` 条件去掉即可。

---

## [1.9.0] - 2026-12-11 — 首页汇总卡四项数据可自定义（数据设置页）（未提交）

软件当前版本：[1.9.0] - 日期时间：2026-12-11

### 新增了什么内容？
1. **首页汇总卡可配置**（参考 01.jpg / 04.jpg / 05.jpg）：点首页「本月收入 / 本月结余 / 剩余预算 / 本月支出」整块汇总卡，进入新的「数据设置」页；页内上方是与首页一致的汇总卡实时预览，下方四行「首行第一个 / 首行第二个 / 首行第三个 / 次行第一个」，点任一行从右侧滑出全高白色列表，26 个指标任选，右上角「保存」写入 `Preferences`（`home_stat_slot1~4`），返回首页即生效。
2. **26 个可选指标**：本月支出 / 本月收入 / 本月结余 / 剩余预算 / 预算支出 / 剩余日预算 / 预算日消费 / 日均消费 / 日均收入 / 总资产 / 负债资产 / 净资产 / 本年支出 / 本年收入 / 本年结余 / 今日收入 / 今日支出 / 今日结余 / 本周收入 / 本周支出 / 本周结余 / 总收入 / 总支出 / 总结余 / 待报销 / 已报销。同一指标可重复放在多个位置。
3. 新增 `Services/HomeStatsService.cs`：集中定义指标列表、槽位读写与全部指标的计算口径；首页与数据设置页共用同一套取数与格式化，两处数字必然一致。
4. 新增 `Pages/DataSettingsPage.xaml(.cs)` + `PageModels/DataSettingsPageModel.cs`，路由 `datasettings`；「更多设置 → 默认账户」原「首页预算显示」开关改为「首页数据显示」入口行，点击同样进入该页。

### 指标口径
- 本月类：沿用原口径——账单月起始日取当月，`ExcludeFromIncome` 从收支/结余剔除，`ExcludeFromBudget` 只从预算占用剔除。
- 剩余预算 = 预算 − 预算占用；未设预算显示「未设置」；剩余日预算 = 剩余预算 ÷ 本月剩余天数；预算日消费 = 预算 ÷ 本月天数。
- 日均消费 / 日均收入 = 本月支出 / 收入 ÷ 本月已过天数（含今天）。
- 总资产 / 负债资产 / 净资产 / 待报销 / 已报销：与资产页完全同口径（只统计未隐藏且「计入净资产」的账户；净资产 = 总资产 − 负债）。
- 今日 / 本周 / 本年 / 总收入支出：`GetTotalsAsync` 区间查询，按需取数（未选中的周期不会产生查询，默认四项仍只跑原来那一次月度查询）。
- 次行大号金额字号随文本长度自动收小（34 → 30 → 26 → 22）。

### 优化了什么内容？
- 首页汇总卡从固定三列 + 大号支出改为四个绑定槽位，去掉 `ShowBudgetCard` / `BudgetRemainText` / `BudgetProgress` 等旧计算属性；`HomePageModel` 删掉不再使用的 `BudgetRepository` 注入。
- `HomeStatsService` 按需查询：默认配置下首页数据库开销与改造前一致。

### 修复了什么内容？
- 旧「更多设置 → 首页预算显示」开关与固定汇总卡绑定，一旦四项可配置就会变成无效开关；本批移除该开关（连同 `AppSettings.HomeBudgetShow`），改为进入数据设置页的入口行，避免留下假开关。

### 影响范围
- 新增：`Services/HomeStatsService.cs`、`PageModels/DataSettingsPageModel.cs`、`Pages/DataSettingsPage.xaml(.cs)`。
- 修改：`PageModels/HomePageModel.cs`、`Pages/HomePage.xaml`、`PageModels/SettingsPageModel.cs`、`Services/AppSettings.cs`、`MauiProgram.cs`、`Personal_Accounting.csproj`（版本号 → 1.9.0 / 10900）。
- 数据库：**无变更**；仅新增 4 个 `Preferences` 键（缺省时回落默认四项）。
- 不兼容变更：无（旧用户升级后汇总卡仍显示原有四项）。

### 验证
- `dotnet test` **21/21**；Windows 目标 **0 警告 0 错误**；Android Debug 0 错误（3 条警告均为第三方：`BG8605`/`BG8606` 华为 ASR AAR 绑定解析、`XA0141` 页对齐）。
- 按用户约定「不逐项截图核对」，页面交互与各指标数字留给用户手测。

### 回滚方式
- 代码：删除三个新增文件，还原 `HomePageModel` / `HomePage.xaml` / `SettingsPageModel` / `AppSettings` / `MauiProgram` / `csproj` 即可；`Preferences` 中的 `home_stat_slot*` 残留不影响旧代码。
- 数据：无数据库变更，无需回滚本地 SQLite 文件。

---

## [1.9.1] - 2026-12-11 — Windows 桌面运行支持（未提交）

软件当前版本：[1.9.1] - 日期时间：2026-12-11

### 新增了什么内容？
1. **Windows 默认窗口尺寸**：`App.CreateWindow` 在 `#if WINDOWS` 下设置 430×880、最小 380×600，界面保持手机竖屏比例，不再铺满整块桌面。
2. **`Services/UiFeedback.cs`**：统一的安全弹窗 / 轻提示封装。`AlertAsync` 在页面尚未挂到窗口树时短暂等待重试（Windows 上 `DisplayAlert` 无 XamlRoot 会 fail-fast 直接杀进程），始终失败只写 `crash.log`；`ToastAsync` 捕获通知不可用异常。
3. **`BillTransferActions.ShareAsync`**：系统分享不可用（未打包 Windows 应用常见）时自动退回「另存为」对话框；备份分享、诊断日志导出、账单导出共用同一入口。
4. **Windows 层异常日志**：`Platforms/Windows/App.xaml.cs` 订阅 WinUI `UnhandledException`，写入 `crash.log`（此前这类异常不留痕）。

### 修复了什么内容？
1. **启动期弹窗导致进程直接退出**：实测 Windows 首次启动时如果数据库不可写，`HomePage.OnAppearing` 的 `DisplayAlert` 抛 “This element does not have a XamlRoot”，WinUI 以 `0xc000027b` fail-fast 终止进程。首页与快速记账的加载失败提示改走 `UiFeedback.AlertAsync`。
2. **桌面数据目录是模板占位名**：`Package.appxmanifest` 的 `PublisherDisplayName` 由 `User Name` 改为 `Sherry`，未打包应用数据目录变为 `%LOCALAPPDATA%\Sherry\com.sherry.accounting\Data`（原为 `User Name\...`）。
3. **Toast 调用点统一收口**：`HomePageModel` / `SettingsPageModel` / `BackupPageModel` / `ImportExportPageModel` / `DataSettingsPageModel` / `RecurringEditPageModel` / `BillTransferActions` 中全部 `Toast.Make(...).Show()` 改为 `UiFeedback.ToastAsync(...)`，避免未打包桌面环境下通知失败抛到调用方。

### 影响范围
- 新增：`Services/UiFeedback.cs`。
- 修改：`App.xaml.cs`、`AppShell.xaml.cs`（仅清理）、`MauiProgram.cs`（仅清理）、`Services/BillTransferActions.cs`、`Services/BackupService.cs`、`PageModels/ProfilePageModel.cs`、`Pages/HomePage.xaml.cs`、`Pages/QuickAddPage.xaml.cs`、`Platforms/Windows/App.xaml.cs`、`Platforms/Windows/Package.appxmanifest`、7 个 PageModel 的 Toast 调用、`Personal_Accounting.csproj`（版本号 → 1.9.1 / 10901）。
- 数据库：**无 schema 变更**。
- 不兼容变更：无（Android 行为不变；Windows 为首次可用版本，数据目录随 Publisher 变更）。

### 验证
- Windows 目标构建 **0 警告 0 错误**；Android Debug 构建 0 错误（本次 1 条第三方警告 `XA0141`：华为 `libml-vadenergy.so` 页对齐）；`dotnet test` **21/21**。
- Windows 实跑（本机 Win10 19045，未打包）：以普通用户启动 `Personal_Accounting.exe`，`MainWindowTitle=家庭记账`、进程 Responding、窗口实测 **430×880**；`crash.log` 显示首帧 **T+1313ms**、`LoadAsync` 全部阶段正常、无异常；数据目录自动生成 `sherry.db`（WAL 模式）。
- 说明：验证过程中本机沙箱残留的旧实例占用了旧数据目录，导致早期几次启动报 “readonly database”；换到独立验证库后确认应用本身启动链路正常，该现象只影响本机沙箱测试。

### 已知限制
- Windows 不支持语音识别（`VoiceInput.IsSupported=false`），长按语音入口会提示改用键盘输入。
- 未打包桌面应用的系统分享/Toast 可能不可用：分享自动降级为另存为，Toast 降级为 `crash.log`（关键提示仍用弹窗）。
- 验证遗留文件可手动删除：`%LOCALAPPDATA%\User Name\com.sherry.accounting\`（旧占位目录）与 `%LOCALAPPDATA%\Sherry\com.sherry.accounting\Data\sherry_wincheck.db*`（本次验证用）。

### 回滚方式
- 代码：还原 `App.xaml.cs` / `Platforms/Windows/App.xaml.cs` / `Package.appxmanifest` / `Services/BillTransferActions.cs` / `Services/BackupService.cs` / `PageModels/ProfilePageModel.cs` / `Pages/HomePage.xaml.cs` / `Pages/QuickAddPage.xaml.cs` 与 7 个 PageModel 的 Toast 行，删除 `Services/UiFeedback.cs`，版本号回 `1.9.0 / 10900`。
- 数据：无 schema 变更；仅 Windows 数据目录随 `PublisherDisplayName` 变化，因 Windows 支持为首次开放，无历史数据迁移问题。

---

## [1.9.2] - 2026-12-11 — 本地自动备份真正落地 + 备份目录可见化

软件当前版本：[1.9.2] - 日期时间：2026-12-11

### 背景 / 问题
用户反馈：我的 → 数据备份 → 本地自动备份，打开开关后手机里找不到备份路径，也找不到备份文件。排查确认：
1. **「离开应用时自动备份」只把开关写进了 `Preferences`，代码中没有任何地方读取 `LocalAutoBackup`，功能从未执行。**
2. 默认备份目录是 `FileSystem.AppDataDirectory/backups`，即 Android 私有目录 `/data/user/0/com.sherry.accounting/files/backups`，普通文件管理器/USB 都看不到。
3. Android 不存在可靠的“应用正常退出”事件：返回键只是退到后台，从最近任务划掉可能直接杀进程，无法保证退出回调。

### 新增/修复
1. **真正实现自动备份**：`BackupService.AutoBackupAsync()` 在 `Window.Stopped` / `Window.Destroying`（切后台、返回桌面、关闭窗口）时触发；10 分钟内只备份一次；自动备份文件名 `sherry_backup_auto_*.db`，只保留最近 10 份；失败只写 `crash.log`，不影响退到后台。
2. **默认目录改成可见路径**：Android 用 `Application.Context.GetExternalFilesDir(null)/backups` = `/storage/emulated/0/Android/data/com.sherry.accounting/files/backups`，USB / 部分文件管理器可见；`ListBackups` 同时扫描旧私有目录，历史备份不会“消失”。
3. **配置路径更安全**：提示中直接显示默认完整路径；留空保存 = 恢复默认；非 `/` 开头的相对路径会被拦下（用户截图里输入的 `sherry.accounting/files/backups` 就是无效的）；保存到 `/data/...` 私有目录会提示文件管理器不可见；自定义路径创建失败时自动回退默认目录，不会让备份页崩溃。
4. **恢复前安全备份目录统一**：`AppDatabase.RestoreFromFileAsync` 增加 `safetyDirectory` 参数，由 `BackupService` 传入当前配置目录，不再固定写私有目录。
5. 文案：开关标题改为「离开应用时自动备份一次」，副标题说明“切到后台或返回桌面时备份，最多保留最近 10 份”；WebDAV 自动备份副标题改为「尚未开放：WebDAV 同步开发中」。

### 影响范围
- 修改：`Services/BackupService.cs`、`Services/AppSettings.cs`（新增 `LastAutoBackupAt`）、`PageModels/BackupPageModel.cs`、`App.xaml.cs`、`Data/AppDatabase.cs`、`Personal_Accounting.csproj`（1.9.2 / 10902）。
- 数据库：无 schema 变更。
- 已有备份：老私有目录中的文件仍会列出；新备份写入新默认目录。

### 验证
- Windows 构建 0 警告 0 错误；Android Debug 构建 0 错误（1 条第三方 `XA0141`）；`dotnet test` 21/21。
- 说明：自动备份依赖真实前后台切换，需在手机上按下方步骤手测。

### 手测步骤
1. 打开「离开应用时自动备份一次」→ 记一笔账 → 按 Home 键回桌面。
2. 等 10 秒，用文件管理器/USB 打开 `内部存储/Android/data/com.sherry.accounting/files/backups`，应看到 `sherry_backup_auto_日期_时间.db`。
3. 反复切前后台，10 分钟内不应生成第二份；超过 10 分钟再切一次会再生成一份，且总数不超过 10 份。
4. 若系统文件管理器打不开 `Android/data`，用「备份文件管理 → 分享」导出即可。

### 回滚方式
- 代码：还原 `BackupService` / `AppSettings` / `BackupPageModel` / `App.xaml.cs` / `AppDatabase.cs` 的本次改动，版本号回 `1.9.1 / 10901`。
- 数据：无 schema 变更；用户已生成的备份文件保留，可手动删除。

---

## [1.10.0] - 2026-12-11 — 返回键退出提示 / ZIP 账单 / 可视化选备份目录 / 按日期定时备份（未提交）

软件当前版本：[1.10.0] - 日期时间：2026-12-11

### 新增了什么内容？
1. **退出时提示真正可用**（需求 1，参考附件图）：更多设置 → 退出中原「退出时手势模式」改为「退出时提示」开关（`set_exit_confirm`，默认开）。
   - 开启：在五个主 Tab 页按返回键，第一次 Toast「再按一次返回键退出应用」，**2 秒内再按**才 `FinishAffinity()` 退出；第二次前 Toast 会先取消，不会在退出后残留。
   - 关闭：主页按一次返回键 `MoveTaskToBack(true)` 回桌面，进程保留在后台。
   - 子页面（记账、设置、备份等）不拦截，仍由 Shell 正常返回上一页；同时接了 `OnBackPressedDispatcher`（Android 13+ 预测式返回）与传统 `OnBackPressed` 两条路径。
2. **账单 ZIP 格式**（需求 2）：导出格式由 Excel / CSV 两种增加为 **Excel / CSV / ZIP 压缩包**；ZIP 内放同名 `.xlsx`。导入选择器支持 `.zip`（Android MIME 增加 `application/zip` 等，Windows 扩展增加 `.zip`），`ReadZipTable` 自动找包内第一个 xlsx/xls/csv/txt 解析，普通文件逻辑不变。
3. **备份目录改为系统选择**（需求 3）：备份页「备份文件夹」点击后直接拉起系统文件夹选择器，不再要求手工输入路径。
   - Android：`ACTION_OPEN_DOCUMENT_TREE` + `TakePersistableUriPermission` 持久授权；新增 `Platforms/Android/SafBackupStore.cs`，用 `DocumentsContract` 完成创建/覆盖/列举/删除，用 `ContentResolver` 读流。`BackupFileInfo.Path` 可能是物理路径或 `content://` 文档 Uri，分享/恢复前统一复制到缓存。
   - Windows/其它平台：CommunityToolkit `FolderPicker` 选择普通文件夹。
   - 新增「恢复默认文件夹」：清除自定义路径和 SAF 树 Uri，回到 `Android/data/com.sherry.accounting/files/backups`。
4. **按日期自动备份 + 自动清理**（需求 4）：新增「按日期自动备份」行，可选关闭 / 每天 / 每周 / 每月 / 每年；规则按自然日、周（周一为起点）、月、年判断，每个周期最多补一次；新增「自动备份保留份数」5/10/20/30/不清理，默认 10，超限自动删除最旧的 `sherry_backup_schedule_*.db`。开启时询问是否立即备份一次。

### 修复 / 重构
- 原 `BackupService` 只支持物理路径且 `ListBackups()` 同步扫目录；本版抽出 `IBackupStore`（`PhysicalBackupStore` / `SafBackupStore`），备份先做 SQLite 一致性副本到缓存再提交到目标目录，避免直接在 SAF 流上执行 SQLite。
- 恢复流程：先把待恢复文件复制到缓存 → 在当前备份目录生成 `sherry_backup_before_restore_*` 安全备份 → 再校验并替换数据库；`AppDatabase.RestoreFromFileAsync` 增加 `createSafetyBackup` 参数，避免重复留底。
- 备份列表改异步加载，支持当前 SAF 目录 + 旧私有目录合并；删除/分享/恢复全部支持 content Uri。
- 从「恢复本地备份」选择文件时，若系统返回 content Uri（`FullPath` 为空），先复制到缓存再恢复。
- `StartupWorkService` 注入 `BackupService`，启动后台任务中检查到期定时备份；`Window.Stopped/Destroying` 统一走 `RunBackgroundBackupAsync`（先定时、再离开自动备份）。

### 影响范围
- 新增：`Services/BackupSchedule.cs`、`Services/BackupFolderPicker.cs`、`Platforms/Android/SafBackupStore.cs`、`Tests/.../BackupScheduleTests.cs`、`Tests/.../BillZipTests.cs`。
- 修改：`Platforms/Android/MainActivity.cs`、`Services/AppSettings.cs`、`Services/BackupService.cs`、`Services/BillFileService.cs`、`Services/StartupWorkService.cs`、`App.xaml.cs`、`Data/AppDatabase.cs`、`PageModels/SettingsPageModel.cs`、`PageModels/BackupPageModel.cs`、`PageModels/BackupFilesPageModel.cs`、`PageModels/BillExportPageModel.cs`、`PageModels/BillImportPageModel.cs`、`Pages/BillImportPage.xaml`、`Tests/.../Personal_Accounting.Tests.csproj`、`Personal_Accounting.csproj`（1.10.0 / 11000）。
- 数据库：**无 schema 变更**；新增 Preferences 键 `set_exit_confirm`、`bk_schedule_mode`、`bk_schedule_keep`、`bk_schedule_last`、`bk_tree_uri`。
- 兼容性：旧 `set_exit_gesture` 键不再使用；旧 `BackupPath` 仍作为普通目录读取；旧私有备份继续列出。

### 验证
- Windows 构建 **0 警告 0 错误**；Android Debug 构建 0 错误（仅第三方 `XA0141`）；`dotnet test` **37/37**（新增定时规则 12 项、ZIP 往返/非 ZIP 2 项）。
- Windows 实跑：DI 构建正常，窗口标题「家庭记账」、进程响应正常。
- 待真机验证：返回键手势、SAF 选目录/重启后授权、ZIP 选择器、真实前后台定时备份（见 DEV-MEMORY 手测清单）。

### 已知边界
- 定时备份是「启动 / 切后台时检查到期并补做」，**不是精确闹钟或后台周期任务**；应用长期不打开时不会被唤醒。若要严格后台定时，需后续接入 WorkManager/AlarmManager。
- 卸载应用会删除 `Android/data/<包名>` 下的默认备份；用户自选的 SAF 目录通常会保留。重要数据仍建议定期分享到电脑/网盘。
- SAF 授权依赖系统 DocumentsUI；极少数 ROM 可能不支持持久授权，重启后需要重新选择目录（会在日志中记录）。

### 回滚方式
- 代码：删除上述新增文件，还原列出的修改文件，版本号回 `1.9.2 / 10902`。
- 数据：无 schema 变更；Preferences 新键残留不影响旧版本；已生成的 `.db` / `.zip` 文件保留，可手动删除。
- 若只需关闭新行为：把「退出时提示」关闭即恢复一次返回桌面；「按日期自动备份」设为关闭；「恢复默认文件夹」可退出 SAF 自定义目录。

---

## [1.11.0] - 2026-12-12 — 文件加密密码 / 离线多币种 / 导出自定义时间范围（未提交）

软件当前版本：[1.11.0] - 日期时间：2026-12-12

### 背景 / 需求
1. 我的 → 更多设置 → 安全设置，新增一行密码设置，让导出与备份的三种格式文件都用该密码加密。
2. 更多设置里的「多币种」「分类」按描述真正实现，不做假开关。
3. 账单导出支持用户自定义时间范围。

已确认的两个设计口径：
- 多币种采用**离线手动维护汇率**（不联网），记账时按手动汇率折算人民币入库。
- 加密采用**各格式统一口令加密**：Excel / CSV / ZIP / 备份数据库都用同一密码加密为 `.enc` 容器。
  ⚠️ NPOI 2.7.2 不支持 xlsx「文件打开密码」（只有工作表/工作簿写保护），因此 Excel 也走同一口令容器，而不是 Excel 原生打开密码；加密文件需要在本应用导入/恢复时解密。

### 新增了什么内容？
1. **文件加密密码**（需求 1）
   - 新增 `Services/EncryptionCore.cs`（无平台依赖、可单元测试）+ `Services/FileEncryptionService.cs`：AES-256-CBC + HMAC-SHA256（先加密后校验），PBKDF2-SHA256（10 万次）从口令派生密钥，文件头写 `PAENC001` 标识，导入/恢复可自动识别。
   - 口令存 `SecureStorage`，不可用时回退 `Preferences`（Base64）；`AppSettings.FilePasswordSet` 只存「是否已设置」供设置页同步展示。
   - 更多设置 → 安全设置新增「文件加密密码」行：设置 / 修改（两次输入校验，至少 6 位）/ 清除；已设置显示「已设置」。
   - 导出（Excel / CSV / ZIP）在保存/分享前统一加密，文件名追加 `.enc`，导出页显示加密提示；备份 `BackupCoreAsync` 在提交前加密，文件名 `sherry_backup_*.db.enc`。
   - 导入与恢复：`BillImportPageModel` / `BackupService.RestoreAsync` 检测加密文件，先用已保存密码解密，失败再弹窗输入密码；备份列表同时列出 `.db` 与 `.db.enc`（物理目录 + SAF）。
2. **离线多币种**（需求 2）
   - 新增 `Services/CurrencyService.cs`：内置 CNY/USD/HKD/JPY/EUR/GBP/KRW/AUD，汇率手工维护（1 外币 = X 元），保存为 Preferences 简单分隔文本（不联网、不依赖 JSON 序列化）。
   - 更多设置 → 多币种改为「汇率设置（离线）」入口 + 「显示折算金额」开关（替换原「显示汇率显示」说明行）：可修改汇率、启用/停用币种、添加自定义币种、恢复默认汇率。
   - 记账页：启用两种以上币种时金额旁出现币种按钮，可切换币种；输入金额按原币种，保存时按汇率折算成人民币分入库，外币时显示 `≈ ¥xx` 预览。
   - 账单详情新增「原币金额」行（`USD 12.34 ≈ ¥88.85`），受「显示折算金额」开关控制。
   - 账单导出「多币种」列写入原币信息（`USD 12.34`）。
   - 数据库：`TxRecord` 新增 `Currency TEXT NOT NULL DEFAULT ''`、`OriginalAmount INTEGER NOT NULL DEFAULT 0`（`EnsureColumnAsync` 旧库自动补列）；`Amount` 始终是人民币分。
3. **导出自定义时间范围**（需求 3）
   - 日期范围新增「自定义」，选择后导出页出现「开始日期 / 结束日期」两个 `DatePicker`；结束早于开始时拦截并提示，实际区间两边都含当天。
   - 条数统计、实际导出共用 `GetRange()`，自定义区间改动会即时刷新「共 N 条账单数据」。
4. **分类功能**：核对确认「分类精简」（`CategoryCompact` → 记账页只显示一级分类）与「时间排序」（`CategorySort` → 分类管理排序）此前已真实生效，本版无需改逻辑。

### 影响范围
- 新增：`Services/EncryptionCore.cs`（无平台依赖的加密核心）、`Services/FileEncryptionService.cs`、`Services/CurrencyService.cs`、`Tests/.../EncryptionCoreTests.cs`。
- 修改：`Services/AppSettings.cs`、`Services/BackupService.cs`、`Services/BillFileService.cs`、`Data/AppDatabase.cs`、`Data/TransactionRepository.cs`、`Models/Entities.cs`、`PageModels/SettingsPageModel.cs`、`PageModels/BillExportPageModel.cs`、`PageModels/BillImportPageModel.cs`、`PageModels/RecordPageModel.cs`、`PageModels/BillDetailPageModel.cs`、`Pages/BillExportPage.xaml`、`Pages/RecordPage.xaml`、`Pages/BillDetailPage.xaml`、`Platforms/Android/SafBackupStore.cs`、`Personal_Accounting.csproj`（1.11.0 / 11100）。
- 数据库：`TxRecord` 新增两列；旧库启动自动补列，旧账单 `Currency=''`、`OriginalAmount=0`，行为与之前一致。
- Preferences：新增 `set_file_pwd`、`currency_rates_v1`；`set_rate` 语义由「自动获取汇率」变为「显示折算金额」。

### 验证
- Windows 构建 **0 警告 0 错误**；Android `--no-incremental` 全量重建及后续构建均 **0 警告 0 错误**。`XA0141`（华为最新 SDK 3.18.6.304 的 `libml-vadenergy.so` 仍为 4KB 对齐）与 `BG8605`/`BG8606`（`MLAsrRecognizer.a/.b` 内部混淆类的父类型无法生成 C# 包装，Java 类仍正常打包）均为既有第三方提示，已在 csproj 的 Android 目标内按编号精确忽略并注明复查条件；`dotnet test` **45/45**（新增 `EncryptionCoreTests` 8 项：加解密往返、错误密码、明文识别、篡改校验、随机盐）。
- 未做真机实跑（加密、多币种、自定义导出均可在 Windows 桌面上手测，见下）。

### 手测步骤
1. 设置密码：更多设置 → 安全设置 → 文件加密密码 → 设置密码（≥6 位，两次一致），行尾显示「已设置」。
2. 加密导出：账单导出分别选 Excel / CSV / ZIP 各导一次，文件名应为 `账单_*.xlsx.enc` / `.csv.enc` / `.zip.enc`；用记事本打开应为乱码（非明文）。
3. 解密导入：账单导入选上述 `.enc` 文件，输入密码可正常解析并预览；输入错误密码应提示「密码错误」。
4. 加密备份/恢复：执行一次本地备份，备份文件名 `sherry_backup_*.db.enc`；备份文件管理中可列出、分享、恢复（恢复时自动用已保存密码解密）。
5. 多币种：汇率设置里改 USD 汇率（如 7.2）、添加一个自定义币种；记账页点金额旁币种按钮切到 USD，输入 10，应显示 `≈ ¥72.00`，保存；账单详情出现「原币金额 USD 10.00 ≈ ¥72.00」；导出 Excel/CSV 的「多币种」列应有 `USD 10.00`；统计/余额按人民币 72 元计入。
6. 自定义导出：日期范围选「自定义」，设定起止日期，确认「共 N 条」随日期变化；选结束早于开始应弹「日期范围有误」；导出后核对只含该区间账单。

### 已知边界
- **Android 16 KB 页大小**：华为语音 SDK 的 `libml-vadenergy.so` 目前仅 4KB 对齐；已核实最新 3.18.6.304 仍未修复，因此只忽略 `XA0141` 提示。在启用 16KB 页的 Android 16 设备上，华为语音识别相关库可能无法加载；系统语音识别兜底不受影响。若必须支持 16KB 设备，需要等华为更新或移除华为 ASR 依赖。
- 加密文件是应用自有容器，**不能用 Excel / 压缩软件直接打开**，需要在本应用导入或恢复时解密；清除密码后新文件不再加密（旧加密文件仍需原密码）。
- 忘记密码无法恢复（AES + PBKDF2 无后门）；建议把密码单独记好。
- 多币种汇率完全手填，不做联网更新；同一天不同汇率记账不会追溯重算历史账单（按记账当时汇率固化）。
- 外币账单的账户余额/统计均按折算后的人民币计，账户本身不区分币种。

### 回滚方式
- 代码：删除 `Services/FileEncryptionService.cs`、`Services/CurrencyService.cs`，还原上述修改文件，版本号回 `1.10.0 / 11000`。
- 数据：`TxRecord.Currency` / `OriginalAmount` 两列为增量列，旧版本会忽略，无需删列；已生成的 `.enc` 文件需用加密版本应用解密。

---

## [1.12.0] - 2026-12-12 — 安全设置「生物解锁」/ 系统身份应用锁（未提交）

软件当前版本：[1.12.0] - 日期时间：2026-12-12

### 背景 / 需求
我的 → 更多设置 → 安全设置中的「生物解锁」此前是不可用说明行。用户要求真正实现：用户可开启验证，通过指纹、密码、图形、人脸等系统方式验证后进入软件。

### 实现方案（不采集生物信息）
- 应用本身不实现人脸/指纹识别，也不保存任何生物特征或独立锁屏密码；统一调用操作系统已录入的验证方式。
- Android：`Xamarin.AndroidX.Biometric 1.1.0.28`，`BiometricPrompt` 使用 `BIOMETRIC_WEAK | DEVICE_CREDENTIAL`：
  - 指纹、人脸（取决于设备与系统）、锁屏密码 / PIN / 图案；
  - 新增 `USE_BIOMETRIC`、`USE_FINGERPRINT` 权限；
  - `MainActivity` 本身继承 `FragmentActivity`，满足 BiometricPrompt 要求；
  - 不设置 NegativeButtonText（与 `DEVICE_CREDENTIAL` 互斥），由系统提供取消入口。
- Windows：`Windows.Security.Credentials.UI.UserConsentVerifierInterop.RequestVerificationForWindowAsync(hwnd, reason)`：
  - 支持 Windows Hello 指纹、人脸、PIN；
  - 未打包桌面应用必须通过 WinRT Interop 绑定当前窗口 HWND，不能直接调用无窗口重载。
- 依赖版本选择：最初试 `1.1.0.30` 会把 Lifecycle LiveData Core / Fragment 等核心包抬高，与现有 KTX 包产生 7 条 NU1608；降到 `1.1.0.28` 后与现有 AndroidX 版本对齐，还原和构建均 0 警告。

### 新增 / 修改
- 新增：
  - `Services/IAppLockService.cs`：验证状态、结果与平台抽象；
  - `Services/AppLockGuard.cs`：前后台状态、去重、模态锁页显示；
  - `Platforms/Android/AndroidAppLockService.cs`；
  - `Platforms/Windows/WindowsAppLockService.cs`；
  - `PageModels/AppLockPageModel.cs`、`Pages/AppLockPage.xaml(.cs)`。
- 修改：
  - `MauiProgram.cs`：注册平台验证服务、Guard、锁页；
  - `App.xaml.cs`：窗口 Activated/Stopped/Destroying，Windows Deactivated 接入；
  - `Pages/SettingsPage.xaml.cs` + `SettingsPageModel.cs`：异步开关、开启前可用性检查与验证、关闭前再验证、取消/失败回滚；
  - `Platforms/Android/MainActivity.cs`：返回键分发在锁页显示时直接拦截；
  - `Platforms/Android/AndroidManifest.xml`；
  - `Personal_Accounting.csproj`：1.12.0 / 11200 + Biometric 包。

### 生命周期与防绕过
- 冷启动首次 `Activated` 且开关开启 → 检查可用性后弹全屏模态锁页。
- Android `Stopped`、Windows `Deactivated` → 标记待锁；再次 `Activated` 时验证。
- 系统验证界面本身会导致 pause/resume，使用 `_authenticating` + 2 秒激活忽略窗口，避免重复弹锁。
- 锁页 `OnBackButtonPressed` 返回 true，Android `OnBackPressedCallback` 也优先判断 `IsLockPageVisible`，返回键/手势不能关闭。
- 开启/关闭均需验证本人；取消或失败恢复 Switch 原状态。
- 防锁死：`NotConfigured`（无硬件、未录入任何指纹/人脸/锁屏凭证、策略禁用）在启动时自动关闭 `BiometricUnlock` 并提示；`HwUnavailable`、`DeviceBusy` 等临时状态不自动关闭，可在锁页重试。

### 验证
- Windows 构建：0 警告 / 0 错误；`dotnet test`：45/45。
- Android 首次编译缺少 `Android.App.Activity` using，已修复；`ContextCompat.GetMainExecutor` 可空警告已处理；最终包含全部改动的 Android 构建 **0 警告 / 0 错误**。
- 真机生物识别 / 锁屏密码、Windows Hello 需用户在已录入系统凭证的设备上手测（开发环境无法代替用户完成生物验证）。

### 手测步骤
1. 系统设置中录入指纹/人脸，或设置锁屏密码/图案/PIN。
2. 更多设置 → 安全设置 → 打开「生物解锁」：先弹系统验证，成功后开关保持开启；取消则回滚。
3. 彻底结束进程后重开：先显示锁页并自动拉起系统验证，成功后进入首页。
4. Home 键切后台再回来：重新上锁；在系统验证界面取消不应叠加第二层锁。
5. 锁页按返回键/全面屏返回手势：无任何绕过效果。
6. 关闭「生物解锁」：必须再次验证；关闭后冷启动/回前台不再上锁。
7. Windows：用 Hello PIN/指纹/人脸验证；切到其他窗口或最小化后回来需重新验证。
8. 删除全部系统锁屏凭证后重开：应提示并自动关闭应用锁，仍可进入应用。

### 已知边界
- 应用锁只在 UI 层保护进入应用，不加密 SQLite 数据库；已 root / 能直接读取应用私有目录的人仍可能复制数据库。文件导出/备份加密请使用 1.11.0 的独立「文件加密密码」。
- Android 人脸是否可用取决于厂商 BiometricPrompt 实现；没有人脸硬件时可使用指纹、锁屏密码、PIN 或图案。
- Windows 家庭版/未配置 Hello 的设备无法开启；这是系统能力要求，不是应用内密码。
- 不提供“忘记应用锁密码”问题：因为没有应用内密码；若无法通过系统验证，可使用设备锁屏凭证，或在系统设置中重置/重新录入凭证。

### 回滚方式
- 删除上述 6 个新增文件，还原 `MauiProgram.cs`、`App.xaml.cs`、`SettingsPageModel.cs`、`SettingsPage.xaml.cs`、`MainActivity.cs`、`AndroidManifest.xml`，移除 Biometric 包，版本回 `1.11.0 / 11100`。
- 偏好 `set_biometric` 保留即可；旧版本会继续把它当普通开关值，不影响数据库。

---

## [1.13.0] - 2026-12-12 — 周/月/年指定日期自动备份（未提交）

软件当前版本：[1.13.0] - 日期时间：2026-12-12

### 背景 / 需求
用户要求「数据备份 → 本地数据备份 → 按日期自动备份」支持按周、月、年设置具体执行日：每周哪一天、每月哪一天、每年哪一天。原实现只有关闭/每天/每周/每月/每年，且只判断是否进入新的自然周/月/年，不能选择具体日期。

### 实现内容
- 保留原「每天」与关闭选项；新增：
  - 每周备份日：周一至周日，内部编号 `1~7`（周一=1，周日=7）；
  - 每月备份日期：`1~31`；
  - 每年备份月份：`1~12`，每年备份日期：`1~31`。
- 设置页按当前频率动态显示：
  - 周：一行「每周备份日」；
  - 月：一行「每月备份日期」；
  - 年：两行「备份月份」「备份日期」；
  - 关闭/每天：隐藏这些日期行。
- 主行实时显示完整规则：`每周三`、`每月15日`、`每年6月1日`；选择使用系统 `DisplayActionSheet`，无新增依赖。
- 日期边界：
  - 每月选择 31 日时，2/4/6/9/11 月等短月自动在该月最后一天执行；
  - 每年指定月份没有所选日期时，同样在该月最后一天执行；
  - 2 月 29 日在非闰年落到 2 月 28 日，闰年仍为 2 月 29 日。
- 调度算法由“是否进入新周期”改为“截至今天最近一个实际计划日是否晚于上次备份日期”：
  - `last.Date < scheduledDate` 才到期；
  - 同一计划日重复启动/切后台不会重复生成；
  - 错过计划日后，下一次启动或切后台会补一次；
  - 一次检查只生成一份，不按错过的周期数量批量补文件；
  - `_scheduleGate` 将“检查 → 备份 → 写上次执行时间”整体串行化，避免启动与切后台同时触发造成并发重复。
- 修改频率或任意日期后，将 `LastScheduleBackupAt` 设为当前时间，从下一个计划日开始，避免把今天之前的日期立即判定为错过；首次开启仍询问是否「立即备份」。

### 修改文件
- `Services/BackupSchedule.cs`：新增 `GetLatestScheduledDate`、`Summary`、`DateSummary`、`WeekdayText`，扩展 `IsDue` 参数；原无参日期重载由可选参数保持兼容。
- `Services/AppSettings.cs`：新增 `ScheduleBackupWeekDay`、`ScheduleBackupMonthDay`、`ScheduleBackupYearMonth`、`ScheduleBackupYearDay`。
- `Services/BackupService.cs`：定时检查传入上述四个配置。
- `PageModels/BackupPageModel.cs`：`BackupRow` 的标题/副标题改为可观察属性，新增 `IsVisible`；增加日期行、选择方法、摘要刷新和基线重置。
- `Pages/BackupPage.xaml`：行根 Grid 绑定 `IsVisible`。
- `Tests/Personal_Accounting.Tests/BackupScheduleTests.cs`：新增 17 项理论/事实测试，总计 62 项。
- `Personal_Accounting.csproj`：版本升至 **1.13.0 / 11300**。

### 兼容与数据
- 不涉及数据库结构变化，不需要数据迁移。
- 旧用户没有新键时使用默认值：周一、每月 1 日、每年 1 月 1 日，与原自然周期起点一致。
- 新 Preferences 键：`bk_schedule_week_day`、`bk_schedule_month_day`、`bk_schedule_year_month`、`bk_schedule_year_day`。
- 备份文件前缀、加密 `.enc`、保留份数清理、SAF/默认目录均沿用原逻辑。

### 验证
- `dotnet test`：**62/62 通过**（首次运行 2 项失败：周摘要写成“每周周三”、周日断言带时分；分别修正文案与断言后全部通过）。
- Windows 最终构建：包含提示文案与 `_scheduleGate` 并发保护，**0 警告 / 0 错误**。
- Android 最终构建：包含全部本批改动，**0 警告 / 0 错误**；装机前校验 `lib/arm64-v8a/libmonosgen-2.0.so` 存在。
- 真机：2026-12-12 11:13:09 通过 `pm install -r -d` 从 1.12.0 保留数据升级至 1.13.0；首次安装前 ADB 曾因 USB/荣耀手机助手占用离线，`adb kill-server/start-server` 后恢复。启动后 pid 32667 存活，`versionName=1.13.0`，logcat 无 FATAL / `UnsatisfiedLinkError` / `SQLiteException`。具体日期选择与真实备份文件生成仍待用户按手测步骤确认。
- 根目录交付 APK：`周家记账_1.13.0.apk`（与已安装的 Signed APK 同一文件）。

### 手测步骤
1. 数据备份 → 本地自动备份 → 按日期自动备份 → 选「每周」：出现「每周备份日」，选择周三，主行应显示「每周三」。
2. 改选「每月」：只出现「每月备份日期」，选择 15 日，主行显示「每月15日」。
3. 改选「每年」：出现「备份月份」「备份日期」，选择 6 月、1 日，主行显示「每年6月1日」。
4. 切到「每天」或「关闭」：日期行隐藏；重新切回对应周期，已选日期仍保留。
5. 修改日期后出现“从下一个计划日开始”的提示；当天不会因为新规则立即重复备份。需要立即生成可点「执行本地备份」。
6. 到计划日启动 App 或切后台，生成一份 `sherry_backup_schedule_*.db`；若设置了文件加密密码则为 `.db.enc`。同一天反复进出不应重复生成。
7. 计划日之后多天未打开 App，再次启动应补一份；保留份数与清理规则仍生效。
8. 可临时把系统日期调到月末/闰年边界抽查：每月 31 日在 2 月应于 28 日执行；每年 2 月 29 日在 2027 年应于 2 月 28 日执行。测试后请恢复自动时间，避免影响其他账单。

### 已知边界
- 仍不是 WorkManager/AlarmManager 精确后台任务；只在启动、切后台/离开应用时检查。长期不打开 App 时不会在计划日零点自动唤醒，下次启动补备。
- 修改计划日会重置基线；如果计划日就是今天且今天尚未备份，本次不会自动补今天，需手动备份或等下一周期。
- 月末/闰年回退是“该月最后一个自然日”，不是“最后一个工作日/节假日顺延”。

### 回滚方式
- 还原 `BackupSchedule.cs`、`AppSettings.cs`、`BackupService.cs`、`BackupPageModel.cs`、`BackupPage.xaml`、`BackupScheduleTests.cs`，版本回 `1.12.0 / 11200`。
- 新增的 4 个 Preferences 键可保留，旧版本不会读取；无需修改或删除备份文件。
- 若只需临时恢复旧行为，将「按日期自动备份」设为关闭或每天即可，不必回滚数据库。

---

## [1.14.0] - 2026-12-12 — 更多设置页打开卡顿优化（未提交）

软件当前版本：[1.14.0] - 日期时间：2026-12-12

### 背景 / 现象
从「我的」进入「更多设置」时，页面出现明显停顿（转场卡顿）。该页约 45 行（12 组标题 + 30 余设置行），历史上已从一次性构建近 300 个控件改为 CollectionView 虚拟化，但仍有可避免的重复开销。

### 原因定位（静态分析）
1. **一次重建发出几十次集合通知**：`Load()` 用 `Rows.Clear()` 再逐条 `Rows.Add(...)`，约 45 次 `CollectionChanged`，CollectionView 每次都排队刷新，转场期间反复重排。
2. **每行同时创建两套互斥控件**：行模板里同时放 `Switch` 和「值文本 + 箭头」的 `HorizontalStackLayout`，再用 `IsVisible` 二选一。开关行也创建了永远不会显示的箭头区，点击行也创建了永远不会显示的 `Switch`；且开关行的整行还挂了 `TapGestureRecognizer`，点击后又在 `ItemTappedAsync` 里直接 `return`。
3. 残留未使用的 `System.Collections.ObjectModel` using。

### 修改内容
- `PageModels/SettingsPageModel.cs`
  - `Rows` 由 `ObservableCollection<object>` 改为 `[ObservableProperty] IReadOnlyList<object> rows`；`Load()` 构建完 `flat` 局部列表后一次 `Rows = flat;` 赋值，只触发一次 Reset。
  - `SettingsRowTemplateSelector` 增加 `Toggle` 模板槽，按 `item is SettingsItem { IsToggle: true }` 选择开关模板，其余走点击模板。
  - 删除未使用的 `using System.Collections.ObjectModel;`。
- `Pages/SettingsPage.xaml`
  - 新增 `SettingsToggleTemplate`：只含标题/副标题 + `Switch` + 分隔线，不再创建值文本与箭头。
  - `SettingsItemTemplate` 保留原「值文本 + 箭头 + 整行点击手势」，移除其中永远隐藏的 `Switch` 与 `IsVisible` 绑定。
  - `SettingsRowSelector` 增加 `Toggle` 属性绑定。
- 未改动：列表仍是 `CollectionView` 虚拟化；卡片圆角、分隔线、标题行样式、`UiVersion` 失效重建逻辑、开关保存与生物解锁验证流程均保持不变。

### 验证
- Windows 构建：**0 警告 / 0 错误**；Android 构建：**0 警告 / 0 错误**。
- `dotnet test`：**62/62 通过**（本批未改调度逻辑）。
- 真机（荣耀 PGT-AN00，`PerfTrace` 写 `crash.log`）实测：
  - 优化前：点击「更多设置」→ 首帧布局 **976 / 1012 / 1028 / 1164 / 1404 ms**（多次进入波动）。
  - 优化后：首帧布局 **712~896 ms**；`Load` 由 8~12ms 降到 **0~3ms**；首帧控件数由 **108 降到 92**。
  - 结论：慢的主因是 Shell 转场 + Android 原生视图创建，`Load` 与集合通知已不再是瓶颈。

### 实验与否决（避免后续重复尝试）
- **`ItemSizingStrategy="MeasureFirstItem"` 无效**：曾临时给两种行统一 58 高度并开启该策略，真机首帧仍 896ms，未优于默认 `MeasureAllItems`。已回滚，避免固定行高在系统大字号下截断文字。
- **放开 `CachedRouteFactory` 复用条件无效且有害**：页面弹出后 `Handler` 会被断开，原判断因此永不复用（日志 `handler=False` → 每次 `InitializeComponent` 60~120ms）。试改为只判断 `Parent==null && !inStack` 后，日志出现「复用缓存页面」，但界面仍停留在「我的」页——`Handler` 为空的 Page 重新推入不会重建平台视图。**已回滚**，仅在 `CanReuse` 补注释说明原因，后续不要再尝试复用无 Handler 的页面。

### 手测步骤
1. 冷启动后进「我的 → 更多设置」，页面应立即出现，滚动无长时间白块。
2. 在该页拨动任意开关（如「备注优先显示」），返回「我的」再进入：开关状态应与刚设置的一致。
3. 逐项确认视觉与优化前一致：每组上方标题卡片、行间分隔线、最后一行下圆角；开关行右侧只有开关，点击行右侧只有当前值与右箭头。
4. 点开「汇率设置」「文件加密密码」「首页数据显示」等点击行，功能应正常（整行点击仍有效）。
5. 连续快速进出该页 3~5 次；若仍觉得慢，剩余耗时在转场与原生控件创建，需从减少可见行控件或改用非 Shell 路由入手，而不是继续调列表策略。

### 回滚方式
- 还原 `SettingsPageModel.cs` 与 `SettingsPage.xaml` 两处改动，版本回 `1.13.0 / 11300`。
- `CachedRouteFactory.cs` 只加了注释，逻辑与 1.13.0 一致，无需回滚。
- 本批不涉及数据库、Preferences 键或备份文件，无数据迁移与清理。



