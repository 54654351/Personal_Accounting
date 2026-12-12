# DEV-MEMORY · 项目开发记忆主入口

> **每次新对话必读。** 这是 AI 协作开发的「当前状态 + 地图」，控制在 300 行以内。
> 详细的逐次变更台账见 [`docs/DEV-MEMORY-迭代日志.md`](docs/DEV-MEMORY-迭代日志.md)。
> 与 `.workbuddy/memory/` 的分工：那里是 Agent 内部工作记忆（日志 / 长期偏好，由系统自动维护）；本文件是**面向人和 AI 的项目开发文档**，由每次交付时手动更新，二者不互相替代。

---

## 0. 快速状态（每次交付后更新）

| 项 | 当前值 |
| --- | --- |
| 项目 | Personal_Accounting（.NET MAUI 记账 App） |
| 迭代版本 | **1.14.0**（2026-12-12） |
| 应用显示版本 | `1.14.0` / `ApplicationVersion=11400`（`Personal_Accounting.csproj`）；应用显示名 **周家记账**（Android 读 `Platforms/Android/Resources/values*/strings.xml`，Windows 等平台用 `ApplicationTitle`） |
| 最近已提交 | 本次改动**未提交**；上一提交 `158b16d`（1.4.2 冷启动第二轮） |
| 工作区 | 有未提交改动：1.7.0~1.7.4（资产页重构、账单详情编辑、语音优化、应用名称、ML Kit 语音链路）、1.8.0 账单详情、1.9.0 首页汇总卡、1.9.1 Windows 支持、1.9.2 自动备份落地、1.10.0 返回键退出提示 + ZIP 账单 + SAF 选目录 + 按日期定时备份、1.11.0 文件加密密码 + 离线多币种 + 导出自定义时间范围、1.12.0 系统生物/锁屏凭证应用锁、1.13.0 周/月/年指定备份日、**1.14.0 更多设置页打开卡顿优化** |
| 构建 | Windows 目标 **0 警告 0 错误**；Android Debug **0 警告 0 错误**（`XA0141`/`BG8605`/`BG8606` 已按编号精确忽略，详见文末）。⚠️ **AOT 增量构建曾产出缺 `libmonosgen-2.0.so` 的坏包导致冷启动 `UnsatisfiedLinkError`**，装机前务必 `unzip -l <apk> \| grep monosgen` 校验；普通 Debug 构建会覆盖同一 APK 回 JIT 版 |
| 测试 | xUnit **62/62** 通过（1.13.0 新增指定备份日、月末与闰年等 17 项） |
| Windows 桌面 | 已在本机（Win10 19045，未打包 `WindowsPackageType=None`）实跑：窗口 **430×880**、首帧 **T+1.3s**、无异常日志；数据目录 `%LOCALAPPDATA%\Sherry\com.sherry.accounting\Data\sherry.db` |
| 真机 | 荣耀 PGT-AN00 已安装 **1.13.0 Debug 包**（`lastUpdateTime=2026-12-12 11:13:09`，由 1.12.0 保留数据升级；启动 pid 32667 存活、logcat 无 FATAL / 无 `UnsatisfiedLinkError` / 无 `SQLiteException`），指定备份日与生物锁等待用户手测；按约定不截图 |
| 分支 | 本地 `master`/`main`，无 tag，无远端（本机未装 `git` 时，文档中的提交锚点仅作历史参照） |

---

## 1. 当前进度（已完成）

### 数据层
- SQLite（`Microsoft.Data.Sqlite`），单库 `sherry.db`；`AppDatabase` 统一初始化 + `EnsureColumnAsync` 加列迁移。
- 账本 / 账户删除级联清理周期规则；分类「恢复预设」迁移账单与周期规则引用。
- 备份恢复：`integrity_check` + `RequiredTables` 校验 + 自动留底 + 连接池清理。
- 周期补账限最近 90 天 / 每次 200 条，事务批量写入。
- 搜索筛条件下沉 SQL；标签分批查询；`TransactionRepository.DataVersion` 静态版本号驱动缓存。

### 功能
- 五个主 Tab：首页、日历、资产、统计、我的（AppShell）。
- 日历：42 格复用、选日看明细、农历 / 金额二选一、左右滑切月、年月滚轮选择、点「今」回今天。
- 分类管理（1.5.0 重做）：支出 / 收入 Tab；两层结构（父分类行 `＋` 新增子分类 / `✎` 编辑 / `🗑` 删除 / `▼` 展开，展开后子分类为独立行）；新增与编辑复用 `CategoryEditPage`（名称、主图标、夜间图标、仅当前账本）；`⋮` 菜单含显示范围切换 / 快捷删除 / 恢复系统分类；`Category` 新增 `DarkIcon` / `OnlyLedgerId` 两列。
- 首页列表（1.6.0）：显示当前账本**全部收支**（不再只显示本月），首屏 20 条，触底自动再取 20 条直到最早一条（`GetPageAsync` + `RemainingItemsThreshold=3`）；顶部汇总卡仍只统计当前账单月，随列表滚走；日期头跨年时显示 `2025年12月25日 周四`。
- 子分类独立默认图标（1.6.0）：种子数据子分类改为 `(Name, Icon)` 各自配图标；旧库启动时一次性回填——**仅当子分类图标仍等于父图标**才替换，用户改过的不覆盖；恢复系统分类补回时使用子分类自己的默认图标。
- 分类关键词 / 自定义智能分类：规则表 + 列表 / 编辑页 + 分类选择弹层；一句话记账长关键词优先命中。
- 标签管理：已支持收入 / 支出双类型（`Tag.Type`）。
- 语音 / 一句话记账、预算、周期账单、导入导出（NPOI）、备份文件管理、搜索、设置。
- 资产页重构（1.7.0）：总览改为「总资产＝资金类+理财+应收债务+未报销，负资产＝信用卡欠款+应付债务，净资产＝总资产−负资产」，隐藏账户一律不参与；账户按分组展示，右上角 ⋯ 支持搜索账户 / 资产隐藏 / 账户排序（↑↓ 按钮）/ 新建分组；点总资产、负资产展开金额构成；报销 / 债务 / 理财三卡可点进入按类型列表；新增账户详情页（余额、信息、最近 20 笔流水、编辑/隐藏/删除）。账户新增 `ShortName` / `CardNo` / `DarkIcon` / `GroupId` / `CreditLimit` 与 `AccountGroup` 表；新增信用卡（欠款正数，额度/可用额度）与充值卡类型；隐藏账户不再出现在记账 / 快速记账账户选择中。
- 账单修改与手动记账入口（1.7.1）：账单详情页顶部汇总卡（分类 / 金额）整块可点击（加 chevron 提示），直接跳转手动记账页（`RecordPage`）编辑，便于修正智能记账识别错的分类 / 金额 / 收支类型；编辑保存走 `TransactionRepository.UpdateAsync`（先回滚旧余额再应用新值，含信用卡反向），返回后详情与首页列表刷新。首页通栏按钮文案由「添加一条新记账」改为「手动记账」，单击打开手动记账页（`AddRecordCommand` → `record`）；右下角悬浮按钮仍为智能记账（`QuickAdd`），长按仍为语音记账。
- 语音记账优化（1.7.2）：遮罩改由 `VoiceInput.PhaseChanged` 事件驱动（仅无界面识别分支显示，系统 UI 分支不显示，避免与系统识别界面「打架」）；无界面分支补 `OnRmsChanged`/`OnPartialResults` 实时反馈（mic 图标随音量缩放、显示实时文本）；入口统一请求麦克风权限；`SpeechRecognizer` 改用 `Platform.CurrentActivity`；无界面超时 15s→30s 且部分结果重置计时；`SpeechRequestCode` 改高位 `0x5102`；新增启动看门狗（4s 未 `OnReadyForSpeech` 判定识别服务不可用并快速失败）；失败按原因（`permission_denied`/`recognizer_not_ready`/`system_ui_timeout`/`no_result` 等）给不同提示；各分支补 `[Voice]` 日志便于 logcat 定位分支。
- 更多设置（1.4.0）：移除开关白名单，29 项按「能实现 / 不可实现」分类；备注优先、字号、金额颜色、分类精简、时间排序、数字键盘序列、快捷操作、自动预算、预算启动提示、账户负余额提醒、钱包显示、导航栏文字即时生效、系统设置跳转等已接真实消费端；手势解锁、自动定位、悬浮窗、动态换图标、桌面快捷方式等改为「点击看原因」说明行，不做假开关（汇率项 1.11.0 改为离线汇率设置，生物解锁 1.12.0 已落地）。

- 账单详情（1.8.0）：①「账单日期」整行可点，弹自定义日历弹层（大号月份 + 年份、农历/节气/常见节日、绿色实心圆选中日、翻月箭头、可收起的时:分 `WheelPicker`、取消/确定），确定后按选中日期 + 时分落库并刷新本页与首页；②「不计入收支 / 不计入预算」两个禁用假开关改为可切换并持久化——`Transaction` 实体与 `TxRecord` 表补 `ExcludeFromIncome` / `ExcludeFromBudget` 两列（含 `EnsureColumnAsync` 旧库迁移），`RecurringBillService` 生成账单时带上标记；统计口径：**不计入收支** → 从收支/结余/日历日汇总/统计/搜索汇总剔除但**仍计入预算**，**不计入预算** → 只从预算剔除（首页 `budgetExpense` 与 `expense` 分开累加）；③分类标题下按开关显示浅绿胶囊标签；④日期文案改中文 `yyyy年M月d日 HH:mm`；⑤编辑页保存不再清零原时分。详见迭代日志 [1.8.0]。
- 首页汇总卡可配置（1.9.0）：点首页汇总卡整块进入「数据设置」页（`datasettings`），上方是与首页一致的实时预览卡，下方四行「首行第一个/第二个/第三个、次行第一个」，点行从右侧滑出全高列表，26 个指标（本月/预算/日均/资产/本年/今日/本周/总收支/待报销）任选，右上「保存」写入 `Preferences`（`home_stat_slot1~4`）后返回即生效；新增 `Services/HomeStatsService.cs` 统一指标定义、取数与格式化，首页默认四项仍只跑原来那一次月度查询；「更多设置 → 默认账户」原「首页预算显示」开关改为「首页数据显示」入口。详见迭代日志 [1.9.0]。
- Windows 桌面支持（1.9.1）：未打包 WinUI 实跑通过（窗口 430×880，首帧 T+1.3s）。①`App.CreateWindow` 加 `#if WINDOWS` 默认窗口尺寸 430×880 / 最小 380×600，界面保持手机竖屏比例；②新增 `Services/UiFeedback.cs`：`AlertAsync` 在页面尚未挂到窗口树（Windows 上 `DisplayAlert` 抛 “no XamlRoot” 会导致进程 fail-fast）时短暂重试、始终失败只写日志；`ToastAsync` 捕获通知不可用异常；首页 / 快速记账启动加载失败、全部 Toast 调用点已接入；③新增 `BillTransferActions.ShareAsync`：系统分享不可用（未打包桌面应用常见）时自动退回「另存为」，备份分享、诊断日志、账单导出共用；④`Platforms/Windows/App.xaml.cs` 增加 WinUI 层未处理异常写 `crash.log`；⑤`Package.appxmanifest` 的 `PublisherDisplayName` 由模板占位 `User Name` 改为 `Sherry`，桌面数据目录随之变为 `%LOCALAPPDATA%\Sherry\com.sherry.accounting\Data`。详见迭代日志 [1.9.1]。
- 本地自动备份（1.9.2）：此前「离开应用时自动备份」开关**只存 Preferences、没有任何实现**，且默认目录是 `/data/user/0/...` 私有目录（文件管理器看不到）。现在：①`BackupService.AutoBackupAsync` 在 `Window.Stopped` / `Window.Destroying`（切后台、返回桌面、关窗口）触发，10 分钟节流、自动备份保留最近 10 份（`sherry_backup_auto_*`），失败只写 `crash.log`；②Android 默认目录改为应用专属外部目录 `/storage/emulated/0/Android/data/com.sherry.accounting/files/backups`（USB/部分文件管理器可见），旧私有目录的历史备份仍会出现在「备份文件管理」；③「配置备份路径」支持留空恢复默认、校验必须以 `/` 开头，并提示私有目录不可见；④恢复前安全备份改为写入当前配置目录。详见迭代日志 [1.9.2]。
- 备份/退出/导出增强（1.10.0）：①设置「退出时手势模式」改为真实可用的「退出时提示」（`ExitConfirm`，默认开）：五个主页按返回键，2 秒内再按退出并 Toast「再按一次…」；关闭则一次 `MoveTaskToBack(true)` 回桌面；子页面仍由 Shell 正常返回。②账单导出新增 **ZIP 压缩包**（内含同名 xlsx），导入支持自动解包读取其中第一个 xlsx/xls/csv（`BillFileService.CreateZip/ReadZipTable`）。③备份目录改为**系统文件夹选择器**：Android 用 `ACTION_OPEN_DOCUMENT_TREE` + `TakePersistableUriPermission`，`SafBackupStore` 以 `DocumentsContract` 读写/列举/删除 content Uri；非 Android 用 CommunityToolkit `FolderPicker`；「恢复默认文件夹」清除 SAF 配置。④新增「按日期自动备份」：关闭/每天/每周/每月/每年（自然日历，周一为周首），启动后台任务和切后台时检查，到期生成 `sherry_backup_schedule_*.db`，保留份数可选 5/10/20/30/不清理，超限自动删最旧。注意：不是精确定时闹钟，应用长期不打开时不会在后台唤醒执行。详见迭代日志 [1.10.0]。
- 加密 / 多币种 / 自定义导出（1.11.0）：①**文件加密密码**（更多设置 → 安全设置）：设置/修改/清除 ≥6 位口令，存 `SecureStorage`（失败回退 Preferences）；`Services/FileEncryptionService.cs` 用 AES-256-CBC + HMAC-SHA256 + PBKDF2（10 万次）把导出 Excel/CSV/ZIP 与本地备份统一加密成 `.enc` 容器（文件头 `PAENC001`）；导入/恢复自动识别并解密（先用已保存密码，失败弹窗输入）；备份列表同时列出 `.db` 与 `.db.enc`。⚠️ NPOI 不支持 xlsx 打开密码，故 Excel 也走同一容器，**加密文件需在本应用解密**。②**离线多币种**（更多设置 → 多币种）：`Services/CurrencyService.cs` 内置 8 种币种、汇率手填（1 外币 = X 元），支持改汇率/启停/新增自定义币种/恢复默认；记账页金额旁可切币种，按汇率折算成人民币分入库并在外币时显示 `≈ ¥xx`；`TxRecord` 新增 `Currency` / `OriginalAmount` 两列（旧库自动补列），账单详情「原币金额」行与导出「多币种」列展示原币。③**导出自定义时间范围**：日期范围新增「自定义」，出现起止日期选择器，结束早于开始会拦截，条数统计与导出共用区间。详见迭代日志 [1.11.0]。
- 系统应用锁（1.12.0）：安全设置「生物解锁」已真实生效。①Android 用 `Xamarin.AndroidX.Biometric 1.1.0.28` 的 `BiometricPrompt`，`BIOMETRIC_WEAK | DEVICE_CREDENTIAL`，支持指纹、人脸、锁屏密码/PIN/图案；`MainActivity` 必须是 `FragmentActivity`（MAUI 已满足），新增 `USE_BIOMETRIC` / `USE_FINGERPRINT` 权限。②Windows 用 `UserConsentVerifierInterop.RequestVerificationForWindowAsync(hwnd,...)`（未打包桌面应用必须绑 HWND），支持 Windows Hello 指纹/人脸/PIN。③`AppLockGuard` 在冷启动、Android `Stopped`、Windows `Deactivated` 后记录待锁，窗口 `Activated` 时弹出全屏 `AppLockPage`（模态、拦截返回键）；系统验证自身引起的 pause/resume 有 2 秒忽略窗口，防重复加锁。④开启前检查可用性并验证本人，关闭前再次验证；取消/失败回滚 Switch。⑤若设备已无任何系统凭证（`NotConfigured`），启动时自动关闭应用锁，避免永久锁死；硬件暂时不可用仍保留锁页可重试。应用不采集/保存生物特征，也没有独立的应用锁密码或绕过密码。详见迭代日志 [1.12.0]。
- 定时备份指定日期（1.13.0）：数据备份 → 本地自动备份 →「按日期自动备份」支持每天 / 每周 / 每月 / 每年。选周后出现「每周备份日」（周一~周日，内部 1~7），选月后出现「每月备份日期」（1~31），选年后出现「备份月份」（1~12）和「备份日期」（1~31）；主行显示「每周三 / 每月15日 / 每年6月1日」。`BackupSchedule` 改为计算截至当前最近一个实际计划日，`LastScheduleBackupAt.Date < 计划日` 才执行，因此同一天不重复、错过后下次启动/切后台补一次；每月 31 日在短月落到月末，每年指定月没有该日（含 2 月 29 日非闰年）也落到该月最后一天。日期配置分别存 `bk_schedule_week_day/month_day/year_month/year_day`，旧配置默认周一/1日/1月/1日；修改频率或日期后以当时时间重置基线，从下一个计划日开始，开启时仍可选择立即备份。仍非后台精确定时闹钟。详见迭代日志 [1.13.0]。
- 更多设置页性能（1.14.0）：打开「我的 → 更多设置」的卡顿来自三处可避免的开销，已分别处理。①`SettingsPageModel.Rows` 由 `ObservableCollection` 改为整体替换的 `IReadOnlyList<object>`；原来是 `Rows.Clear()` + 逐条 `Add`，一次重建会发出近 45 次集合变更通知，CollectionView 反复重排，现改为构建完 `flat` 列表后一次赋值，只发一次 Reset。②`SettingsPage.xaml` 原来每一行同时创建 `Switch` 和「值文本 + 箭头」两套控件，再用 `IsVisible` 二选一显示；现拆成 `SettingsToggleTemplate`（只含 Switch）与 `SettingsItemTemplate`（只含值文本 + 箭头 + 手势），由 `SettingsRowTemplateSelector` 按 `IsToggle` 选择，开关行不再创建箭头区、也不再挂整行点击手势，点击行不再创建 Switch。③去掉不再使用的 `System.Collections.ObjectModel` using。真机实测首帧从不稳定的 976~1404ms 降到 712~896ms，`Load` 8~12ms→0~3ms，首帧控件数 108→92。**两个已否决的实验**：`ItemSizingStrategy="MeasureFirstItem"` + 统一 58 行高无收益（896ms）且大字号会截断，已回滚；放开 `CachedRouteFactory` 对 `Handler==null` 的复用会出现「日志已进入但界面停留在上一页」，已回滚（现仅保留注释）。剩余耗时在 Shell 转场与原生控件创建，不要再用列表测量策略或复用无 Handler 页面来优化。详见迭代日志 [1.14.0]。

### 性能治理（贯穿多轮）
- 通用手法：集合只建一次并整体赋值、`DataVersion` 缓存、重活挪到转场动画之后、控件虚拟化、`IReadOnlyList` 一次通知。
- 日历热切换 p99 从 300ms → 44ms → 23ms，连切 5 次 Janky 1.13%。
- 分类管理 / 更多设置：数据缓存 + 延迟加载 + 页面实例复用（`CachedRouteFactory`，已提交并构建验证）。
- 冷启动（1.4.1）：新增 `StartupTrace` DEBUG 分段计时（写 crash.log + stdout，`run-as` 可读）。实测瓶颈是 Debug JIT 下 `App.xaml` 资源字典（Colors/Styles/Theme 共 674 行）**632ms** + 首页 XAML（529 行）**624ms**，而不是数据库（LoadAsync 仅 **72ms**）。优化：4 个非首屏 Tab 改 `ContentTemplate` 懒加载、DB 建表/迁移移到后台线程、首页数据加载排到首帧之后、账本查询 3 次合并 1 次、收支合计本地累加、启动后台工作延后 800ms；再用 AOT 包把冷启动稳定值从 3273ms 降到 2150ms（-34%）。
- 冷启动第二轮（1.4.2）：`Styles.xaml` 429→253 行（删 13 个未使用默认样式）；首页「更多菜单 / 语音提示」两处默认隐藏浮层改 `DataTemplate` 按需实例化；跟随系统主题时跳过 `UserAppTheme` 赋值；`StartupTrace` 改内存缓冲 + 首屏后一次性后台刷盘（关键路径零同步 I/O）；移除 DEBUG 的 `AddDebug` 日志提供程序。真机实测：资源字典 364→**300ms**、首页 XAML 256→**192ms**、DI Build 120→**80ms**、Loaded 1745→**1536ms**，冷启动稳定 2150→**1950ms（-9.3%）**。
- 分类管理（1.5.0）：父行内嵌子项改为**扁平集合 + 增量 `Insert`/`RemoveAt`**，展开折叠不再整格重测；重建时整体替换 `ObservableCollection` 实例只发一次通知；子行缓存 `_childCache` 避免展开查库；编辑页图标网格由 585 个 `Button` 改为约 180 个轻量 `Label` + 单个 `FlexLayout`。
- 首页（1.5.0）：`LoadAsync` 增加内容指纹 `BuildSignature`，账目/分类/账户/紧凑视图均无变化时跳过 `Groups.Clear()` 重建，从其他 Tab 返回**保持滚动位置**，同时省掉一次全量 UI 重建。
- 首页（1.6.0）：列表改为分页懒加载，避免一次构造 1874 条账单卡片（约 1800+ 控件）导致进入卡顿；跨页同一天用 `Groups[last] = new DayGroup(...)` 替换合并，不产生重复日期头，也不触发整列表重排。

### 工程 / 安全
- xUnit 测试项目（21 个测试）；Windows 目标 **0 警告是硬要求**（`XC0025` 编译绑定告警需清零）。
- Android 关闭 `allowBackup`、移除无用网络权限；诊断日志导出。
- 编译绑定 `MauiEnableXamlCBindingWithSourceCompilation=true`，XAML 需配 `x:DataType`。
- `dotnet test` 的宿主启动问题已修复（见 §5.9），提交前可直接跑测试。

---

## 2. 待办与未决事项

- [x] 1.4.1 最终 AOT 包已装到荣耀 PGT-AN00（2026-12-09 13:40:37，pid 10739，无 FATAL），按约定不截图。
- [x] 1.4.2 AOT 包已装到荣耀 PGT-AN00（2026-12-09 14:17:15，pid 存活、无 FATAL），冷启动复测稳定 1950 / 1959 / 1972ms，更多菜单延迟浮层已验证正常显示；按约定不截图。
- [ ] 用户手测：重点回归①两处类目行高（分类管理一类卡片 ≈40dp、我的页数据管理/更多行 40dp）是否协调一致；②页面实例复用后「分类管理」「更多设置」的展开状态、Tab 状态、开关值是否残留；③**本批 1.4.0 设置项**：逐项拨动开关 / 点选值，确认返回首页、日历、资产、分类管理后效果真实生效；④**冷启动**：点图标到首页是否明显变快（1.4.2 实测约 1.95s），首次切到日历 / 资产 / 统计 / 我的 Tab 是否正常显示（懒加载后首次创建页面）；⑤**1.4.2 新增**：点首页右上角 ⋮ 更多菜单、长按悬浮/通栏按钮触发语音，确认延迟创建的浮层正常显示且无崩溃。
- [ ] **1.5.1 待手测**：删除被账单引用的分类应被拒绝；`⋮` 快捷删除 / 恢复系统分类 / 仅当前账本；账本与标签两种模式。
- [x] `csproj` 的 `ApplicationDisplayVersion` / `ApplicationVersion` 已对齐 1.6.0 / 10600。
- [x] **1.6.0 待手测**：已由用户确认「功能我测试了没问题」。
- [x] **1.7.0 已装机（荣耀 PGT-AN00，保留数据升级）**，已验证：①旧库账户自动归入「资金账户」默认分组；②资产页分组展示；③账户详情页（余额/信息/最近流水）；④账户编辑页打开与保存；⑤右上角 ⋯ 菜单与「资产隐藏」页；⑥隐藏/取消隐藏在隐藏页即时生效。
- [ ] **1.7.0 待手测**：①总资产/负资产金额构成展开；②↑↓ 排序后重启是否保持；③新建信用卡填额度后详情显示可用额度、消费后欠款增加；④简称/卡号/图标/分组/计入开关的实际展示；⑤隐藏账户后记账/快速记账账户选择不再出现；⑥三卡进入的按类型列表新增时预设类型。
- [x] **1.7.1 已装机（荣耀 PGT-AN00，保留数据升级）**，已验证：①账单详情点汇总卡跳进手动记账页并正确预填原分类/金额/账户；②改分类/金额保存后返回详情、首页列表与账户余额均刷新；③首页「手动记账」按钮打开空白记账页，保存返回首页；④右下角悬浮按钮仍为智能记账、长按仍语音；启动无 FATAL。
- [ ] **1.7.1 待手测**：①从智能记账生成的错分类账单进入详情改分类是否符合预期；②转账类型账单点汇总卡编辑时双账户是否正确预填与保存；③编辑页右上角删除按钮删除后余额是否回滚。
- [x] **1.7.2 已装机（荣耀 PGT-AN00，保留数据升级）**，已验证：①长按 FAB 触发语音，logcat `[Voice]` 日志显示分支（`ResolveActivity=null`→fallback→`ListeningNoUi`）；②无界面分支遮罩正确显示（「正在聆听」）；③该设备识别服务 `exported=false` 不可绑定，启动看门狗 4 秒触发 `recognizer_not_ready` 快速失败（原干等 30s），遮罩关闭、回首页、无 FATAL；④构建 0 错误 0 警告。
- [ ] **1.7.2 待手测 / 有识别服务的设备验证**：①系统 UI 分支遮罩不显示、识别结果回填记账；②无界面正常识别时 mic 缩放与实时文本、长句超时重置；③`RecordPageModel` 语音入口返回值适配。
- [ ] `PerfTrace` 目前仅 DEBUG 生效，评估发布前是否保留（保留需确认 `crash.log` 不含敏感信息）。
- [ ] 4 张 `_shot_*.png` 临时截图未加入 `.gitignore`，清理或补忽略规则（**不要直接删，先确认**）。
- [ ] 年月滚轮曾观察到「滑动年列后弹层消失并跳到 2026 年 1 月」，用户后续明确「功能我测试了没问题」，暂不处理，若复现再查 `WheelPicker.cs` 的吸附锁与遮罩。
- [ ] 「分享中心」仍提示未开放；部分设置项明确标注「未实现」。
- [ ] 无 Git tag、无远端仓库；如需按版本发布，建议为当前版本打 tag。
- [x] **1.8.0 已装机（荣耀 PGT-AN00，保留数据升级）**：`dotnet test` 21/21、Windows 0 警告 0 错误、Android 构建 0 错误；真机冷启动 `COLD 2631ms`、无 FATAL、无 `no such column`（旧库补列成功）。按约定不截图。
- [ ] **1.8.0 待手测**：①点账单详情「账单日期」行弹日历，选日期 + 滚轮改时分后确定，返回首页/日历确认该笔挪到新日期、统计按新日期归属；②翻月箭头、农历/节气/节日显示、「设置时间」收起/展开、取消与点遮罩关闭；③「不计入收支」开启后首页本月支出/结余、日历日汇总、统计减少该笔金额但**剩余预算不变**，分类标题下出现绿色胶囊；④「不计入预算」开启后剩余预算增加该笔金额、本月支出不变，标签出现；⑤两个都开/都关的组合；⑥周期规则里带这两个开关生成的账单是否继承标记；⑦编辑页保存后时分不丢失。
- [ ] **1.9.0 待手测**：①点首页汇总卡进入数据设置，改任一行后预览与保存后首页是否一致；②四行分别选不同指标（含资产类、今日/本周/本年、总收入支出、待报销）数字是否与资产页/统计页一致；③未设预算时「剩余预算 / 剩余日预算 / 预算日消费」显示「未设置」；④不保存直接返回，首页是否保持原配置；⑤「更多设置 → 首页数据显示」入口可进入同一页。
- [ ] **1.9.1 Windows 待手测**：①双击 `Personal_Accounting/bin/Debug/net9.0-windows10.0.19041.0/win10-x64/Personal_Accounting.exe` 能正常出窗口（430×880）；②五个 Tab、记账、日历、统计、账单详情编辑可用；③导出账单「另存为」、备份分享（无系统分享时自动另存为）、诊断日志导出；④长按语音入口提示「当前平台暂不支持语音输入」；⑤关闭重开数据仍在（`%LOCALAPPDATA%\Sherry\com.sherry.accounting\Data\sherry.db`）。
- [ ] **1.9.2 待手测**：①「数据备份 → 本地自动备份」打开「离开应用时自动备份一次」，记一笔账后按 Home 切后台，等 10 秒再用文件管理器进 `内部存储/Android/data/com.sherry.accounting/files/backups`，应出现 `sherry_backup_auto_*.db`；②连续切前后台多次，10 分钟内不应重复生成；③「配置备份路径」留空保存后应恢复默认路径，输入相对路径应被拦下；④「备份文件管理」能看到手动 + 自动两类备份并可分享/恢复。
- [ ] **1.10.0 待手测**：①更多设置 → 退出：默认开启时首页按返回键出现「再按一次返回键退出应用」，2 秒内再按退出；关闭后按一次直接回桌面且应用在后台；进入记账/设置等子页返回键仍正常返回上一页；②导出格式选「ZIP 压缩包」，导出后用解压软件确认内含 xlsx；再到账单导入选该 zip 能识别并进入预览；③备份页点「备份文件夹」能拉起系统目录选择器，选 `Download/备份` 后立即执行本地备份，文件出现在该目录；杀掉应用重开后备份文件管理仍能列出/分享/删除（验证持久授权）；「恢复默认文件夹」后写入默认目录；④按日期自动备份选「每天」并选择立即备份，再把系统日期往后调一天（或改 Preferences 时间）后切后台，生成 `sherry_backup_schedule_*.db`；保留份数设 5，连续生成 6 份后最旧一份被删；⑤从系统文件选择器选 `.db` 恢复、从备份列表恢复均成功，SAF 目录中的备份可恢复/分享。
- [ ] 1.10.0 已知边界：定时备份只在**应用启动或切到后台**时检查到期，不是后台精确定时任务；若需要“长期不开 App 也按点备份”，后续需接入 WorkManager/AlarmManager。
- [ ] **1.11.0 待手测**：①安全设置 → 文件加密密码：设置（≥6 位、两次一致）、行尾显示「已设置」、重启后仍显示「已设置」；②导出 Excel/CSV/ZIP 三种格式文件名应带 `.enc`、记事本打开为乱码；用「账单导入」选该文件输入密码能正常预览，错密码提示「密码错误」；③本地备份生成 `sherry_backup_*.db.enc`，备份文件管理可列出/分享/恢复（恢复自动用已保存密码解密）；清除密码后新导出/新备份不再加密；④多币种：修改 USD 汇率、添加自定义币种、启停币种；记账页切 USD 输入 10 显示 `≈ ¥72.00`，保存后详情出现「原币金额」、导出「多币种」列有 `USD 10.00`，余额/统计按人民币计入；⑤日期范围选「自定义」，起止日期影响「共 N 条」与导出内容，结束早于开始被拦截。
- [ ] 1.11.0 已知边界：加密为应用自有 `.enc` 容器（NPOI 不支持 xlsx 打开密码），**不能用 Excel/WinRAR 直接打开**，需在本应用导入/恢复时解密；忘记密码无法找回；多币种汇率手工维护不联网，历史账单不随汇率变动重算；外币按人民币折算入账，账户不区分币种。
- [ ] **1.12.0 待手测（应用锁）**：①先在系统设置录入指纹/人脸或锁屏密码，再进更多设置 → 安全设置 →「生物解锁」，应先弹系统验证，成功后开关保持开启；取消/失败时开关回滚；②彻底杀掉 App 重开，应先出现全屏锁页并自动拉起系统验证，成功后才能进入首页；③按 Home/切到其他应用再回来，应重新上锁；在系统验证弹窗本身取消/返回不应叠加第二层锁；④锁页按返回键/全面屏返回手势不能关闭，只能验证成功或把 App 切后台；⑤关闭「生物解锁」时必须再次验证，成功后以后启动不再上锁；⑥Windows 上用 PIN/指纹/人脸验证，最小化或切走窗口再回来需重新验证；⑦若删除全部锁屏凭证后启动，应提示并自动关闭应用锁，不会永久卡死。
- [ ] **1.13.0 待手测（指定备份日）**：①数据备份 → 本地自动备份 → 按日期自动备份选「每周」，出现「每周备份日」，选周三后主行显示「每周三」，日期行显示「周三」；②选「每月」后只显示「每月备份日期」，选 15 日主行显示「每月15日」；③选「每年」后显示「备份月份」「备份日期」，分别选 6 月、1 日，主行显示「每年6月1日」；④切回「关闭/每天」时日期行隐藏；⑤改日期后提示从下一计划日开始，当天不立即重复备份；⑥到计划日启动或切后台后生成一份 `sherry_backup_schedule_*.db/.db.enc`，同日再次进出不重复；计划日后一直未开 App，下次启动补一份；⑦短月 31 日、非闰年 2 月 29 日按对应月最后一天执行（纯逻辑已由 62 项测试覆盖，真机可改系统日期抽查）。
- [ ] 1.13.0 已知边界：与 1.10.0 相同，不是 WorkManager/AlarmManager 精确后台任务，只在启动、离开应用/切后台时检查；如果系统长期杀死进程且用户不打开 App，不会在计划日零点自动生成备份。修改计划日后会重置执行基线，因此“计划日就是今天且今天尚未备份”时，需要手动「执行本地备份」或等到下一周期。
- [ ] Android 构建告警：`XA0141` 与 `BG8605`/`BG8606` 已在 csproj 的 Android 目标内按编号精确忽略。前者是华为 `libml-vadenergy.so` 4KB 对齐（最新 3.18.6.304 实测仍未修复），后者是 `MLAsrRecognizer.a/.b` 内部混淆类无需 C# 包装；16KB 页设备上华为 ASR 可能不可用，系统语音识别可兜底。升级华为 SDK 后需移除 `NoWarn` 并全量重建复查。
- [ ] 桌面验证遗留两个临时数据库可手动删除：`%LOCALAPPDATA%\User Name\com.sherry.accounting\`（旧占位目录）与 `%LOCALAPPDATA%\Sherry\com.sherry.accounting\Data\sherry_wincheck.db*`（验证用，正式版用 `sherry.db`）。
- [ ] AOT 增量包曾缺 `libmonosgen-2.0.so` 导致冷启动 `UnsatisfiedLinkError`；出包后固定 `unzip -l <apk> | grep monosgen` 校验，必要时改走完整 `--no-incremental` 构建。

---

## 3. 技术栈

| 层 | 选型 |
| --- | --- |
| 框架 | .NET MAUI / .NET 9，`net9.0-android` + `net9.0-windows10.0.19041.0` |
| UI | XAML + MVVM，`CommunityToolkit.Mvvm 8.3.2`、`CommunityToolkit.Maui 11.1.1` |
| 数据 | `Microsoft.Data.Sqlite.Core 8.0.8` + `SQLitePCLRaw.bundle_green 2.1.10` |
| 导入导出 | `NPOI 2.7.2`、`System.Text.Encoding.CodePages 9.0.0` |
| 图表 | `GraphicsView` 自绘（`Controls/Charts.cs`），`AppThemeBinding` 跟随主题 |
| 字体图标 | FluentUI 字体（`Resources/Fonts/FluentUI.cs`）+ `Resources/EmojiLibrary.cs` |
| 测试 | xUnit（`Tests/Personal_Accounting.Tests/`） |
| 构建 | MSBuild；Debug 下 `EmbedAssembliesIntoApk=true` 保证 APK 可直接安装 |
| 真机 | 荣耀 PGT-AN00（AHPB023308001761），Android 17 / SDK 37 |

NuGet 包集中在 `Personal_Accounting/Personal_Accounting.csproj`；`$(MauiVersion)` 由 SDK 提供。

---

## 4. 代码结构

```
Personal_Accounting/                     仓库根
├─ DEV-MEMORY.md                         ← 本文件（新对话必读）
├─ docs/DEV-MEMORY-迭代日志.md           ← 逐次变更台账
├─ Personal_Accounting.sln
├─ Personal_Accounting/                  主项目
│  ├─ App.xaml(.cs) / AppShell.xaml(.cs)   应用入口、Shell Tab 与路由
│  ├─ MauiProgram.cs                       DI 注册 + 路由注册（含 CachedRouteFactory）
│  ├─ Models/         Entities / Enums / Money / DisplayModels / CalendarDay
│  ├─ Data/            AppDatabase + 9 个 Repository（Account/Budget/Category/
│  │                  Ledger/RecurringBill/SmartKeyword/Tag/Transaction + SqliteExtensions）
│  ├─ Services/        AppSettings / AppDiagnostics / BackupService / BillFileService /
│  │                  LedgerContext / QuickRecordParser / RecurringBillService /
│  │                  StartupWorkService / VoiceInput / PerfTrace / CachedRouteFactory /
│  │                  UiFeedback（Windows 安全弹窗/提示）
│  ├─ PageModels/      每个页面一个 *PageModel（ObservableObject）
│  ├─ Pages/           每个页面一对 XAML + xaml.cs
│  ├─ Controls/        CategoryPickerSheet / Charts / WheelPicker
│  ├─ Utilities/       AmountColors / ChineseNumber / Converters / LunarHelper /
│  │                  PeriodRules / RecordMapper / RecurringDateRules /
│  │                  CategoryRowTemplateSelector（分类列表父行/子行模板）
│  └─ Resources/       Styles / Theme / Fonts / Images / EmojiLibrary（分类图标库）
├─ Tests/Personal_Accounting.Tests/      xUnit
└─ .workbuddy/memory/                    Agent 内部工作记忆（系统维护）
```

### 数据流

```
Pages(XAML) ─绑定→ PageModels ─调用→ Repositories ─→ AppDatabase(SQLite)
                    ↑                    ↑
                 DI 注入            DataVersion 静态版本号（写操作后自增，驱动缓存失效）
```

- 导航：`Shell` 路由名见 `MauiProgram.cs`（`manage` / `categoryedit` / `settings` / `keywords` / `keywordedit` / `detail` / `quickadd` 等）。
- 二级页面统一 `Shell.TabBarIsVisible="False"`；5 个主 Tab 页不加，返回时自动显示底栏。
- 数据库加列必须**同时**写 `CREATE TABLE` 与 `EnsureColumnAsync` 迁移；`RestoreFromFileAsync` 会置 `_ready=false`，下次初始化自动补列。

---

## 5. 关键约定与踩坑（改代码前先看）

1. **FluentUI 字体只有 Regular**，`FontAttributes="Bold"` 会让字形消失；小加号用两个 `BoxView` 画（9dp 臂 / 2dp 线宽）。
2. **ImageButton 尺寸**：`Aspect="AspectFit"` 会把 `FontImageSource` 放大填满按钮；要精确控制可见大小用 `Aspect="Center"` + 调 `FontImageSource.Size`。
3. **FlexLayout 百分比宽度**：`Basis="25%"` + 水平 Padding 会溢出，导致 4 列变 3 列、整行被裁；用 `Basis="24%" Grow=1 Shrink=1` 且水平 Padding=0。
4. **手势冲突**：父容器挂 `SwipeGestureRecognizer` 会吞掉子控件 `Tap`；日历点击改在 `DaysGrid` 上用 `e.GetPosition` 换算行列索引。
5. **切页卡顿通用解法**：集合只建一次并整体赋值、按 `DataVersion` 缓存、重活 `Dispatcher.DispatchDelayed(120ms)` 挪到转场动画之后；但数据已缓存时不要再空等 120ms（反而多一段空白期）。
6. **MAUI Margin 单位是 dp**，3x 屏下 10dp ≈ 30px，别把「10 像素」直接当成 10dp。
7. **Windows 目标 0 警告是硬要求**，编译绑定 `XC0025` 需靠 `x:DataType` / `x:Reference` 清零；提交前跑 `dotnet test`。
8. **Debug 构建也内嵌程序集**（`EmbedAssembliesIntoApk`），产物才能直接 `adb install`。
9. **本机 `dotnet test` 会拦截 apphost `testhost.exe`**（宿主进程退出码 5 / ACCESS_DENIED，测试在启动阶段就中止）。测试项目已加 `RemoveTestHostAppHost` target，在构建后删掉该 exe，VSTest 自动回退到 `dotnet exec testhost.dll`；非 Windows 平台本就没有这个 exe。验证运行时本身是否正常可用 `dotnet exec --runtimeconfig ... testhost.dll`。
10. **界面类设置改动后必须 `AppSettings.BumpUiVersion()`**：`DisplayPreferences`（按 UiVersion 缓存）、首页列表指纹、日历 `_loadedUiVersion`、设置页 `Load()` 都依赖它重建；漏调会出现「设置改了但列表还是旧字号 / 旧配色」。`Switch` 初次绑定会触发伪 `Toggled`，用 `SettingsItem.LastSavedBoolValue` 过滤。
11. **`StaticResource` 里的 `Card` / `MutedLabel` 是 `Style` 不是 `Color`**：拿去做 `BackgroundColor` / `TextColor` 会抛 `XamlParseException` 直接崩页。颜色用 `CardBg/CardBgDark`、`CardSunkenBg/CardSunkenBgDark`、`TextPrimary/TextPrimaryDark`、`TextSecondary/TextSecondaryDark`，并配 `AppThemeBinding`；标题别用 `TextPrimaryDark`，浅色主题下会看不见。
12. **DataTemplate 内不要用 `RelativeSource AncestorType={x:Type vm:XxxModel}`**（AncestorType 只认 `VisualElement`），也不要用 `x:Reference` 指向模板外的元素（模板有独立命名域）。行内按钮统一 `Clicked` 事件 + `sender.BindingContext` 取行数据。
13. **Shell 路由页用构造函数注入 VM 并显式 `BindingContext = model`**：只靠 `AddTransientWithShellRoute` 时 `OnAppearing` 可能早于 `BindingContext` 赋值，`(XxxModel)BindingContext` 得到 null 直接 NRE。
14. **SQLite 加列语句必须写在 `ExecuteAsync("""…""")` 之外**：写进 SQL 字符串会被当 SQL 执行并抛 `unrecognized token`，导致 `ALTER TABLE` 静默失效、后续读取新列时崩溃。
15. **长列表展开性能**：父行内嵌子项（`BindableLayout`）展开会整格重测；改扁平集合 + 局部 `Insert`/`RemoveAt`，重建时整体替换 `ObservableCollection` 实例（只发一次通知）。回到列表页要保持滚动位置，就让 `LoadAsync` 做内容指纹比对、无变化时跳过重建。图标网格这类大量重复小控件用 `Label` + `TapGestureRecognizer` + `FlexLayout`，不要用上百个 `Button`。
16. **种子数据回填必须「只补不覆盖」**：`AppDatabase` 里的一次性数据修正要带幂等标记（如 `Preferences` 键 `seed_child_icon_v2`），且 `UPDATE` 条件限定「仍是系统默认值」（子分类回填用 `Icon=父图标`）。否则每次启动都会冲掉用户手工修改。
17. **首页列表分页与统计解耦**：顶部汇总卡只认当前账单月（`GetRangeAsync`），列表走 `GetPageAsync`；分页状态（`_pageOffset`）只在内容指纹变化时归零，滚动加载不参与指纹，否则从其他 Tab 返回会被重置回首屏。
18. **账户分组一次性迁移**：`AppDatabase.MigrateAccountGroupsAsync` 用 `Preferences` 键 `account_group_v1` 做幂等；按账本补默认分组，再按 `Kind` 回填 `GroupId`（8→信用账户、4→投资理财、5→债务、6/7→其他、其余→资金账户），并把旧库 `IncludeInNetAssets` 统一置 1（旧版按类型自动置 0、无用户开关）。新增列必须同时写进 `CREATE TABLE` 与 `EnsureColumnAsync`。
19. **信用卡余额语义**：`Account.Balance` 表示**欠款正数**；`TransactionRepository.ApplyBalanceAsync` 对信用卡反向处理（支出加欠款、收入/还款减欠款），转入信用卡视为还款、从信用卡转出视为增加欠款。可用额度 = `CreditLimit − Balance`。信用卡资产页展示为负数、计入负资产。
20. **资产页总览口径**：只统计 `IsHidden=0 && IncludeInNetAssets=1` 的账户；总资产＝资金类（现金/银行卡/支付宝/微信/充值卡/其他）+理财+应收债务+未报销；负资产＝信用卡欠款+应付债务；净资产＝总资产−负资产。`AssetsPageModel` 里用 `ParseCents` 按构成项名称重算，避免金额隐藏时反解析 `****`。
21. **资产页排序用 code-behind 事件**：分组/账户的 ↑↓ 按钮在 `DataTemplate` 内，统一 `Clicked` 事件 + `sender.BindingContext` 取行数据，不在模板里写 `x:Reference` / `RelativeSource`（见 §5.12）；排序模式由 `AccountGroupView.IsSortMode` / `AccountListItem.IsSortMode` 控制显隐。
22. **嵌套 `BindableLayout` 里 `TapGestureRecognizer.BindingContext` 为 null**（真机实测：事件会触发但 BC 为空，`Parent` 也取不到行数据）。单层 `BindableLayout` 正常。解法：嵌套列表的行点击改用**透明 `Button` 覆盖层**（Button 是可视元素，能正确继承 `BindingContext`），`Clicked` 里 `sender.BindingContext` 取行数据；需要行内按钮（如排序 ↑↓）时同样用 `Button`，避免依赖手势的 BindingContext。资产页的账户行、资产隐藏页、按类型列表页均已按此改造。
23. **Windows 桌面弹窗必须走 `UiFeedback.AlertAsync`**：未打包 WinUI 应用在页面还没挂到窗口树时调 `DisplayAlert`，MAUI 会抛 `ArgumentException: This element does not have a XamlRoot`，该异常在 WinUI 里是 fail-fast，**直接终止进程**（表现为 `0xc000027b` / `Microsoft.UI.Xaml.dll` 崩溃，无托管堆栈）。启动阶段（首页 / 快速记账加载失败）尤其不能直接 `DisplayAlert`。
24. **Windows Toast 在未打包应用里可能没有通知权限**：统一用 `UiFeedback.ToastAsync`（捕获异常降级为 `crash.log`），不要再直接 `Toast.Make(...).Show()`。
25. **Windows 数据目录由 `Package.appxmanifest` 的 `PublisherDisplayName` 决定**：未打包应用为 `%LOCALAPPDATA%\{PublisherDisplayName}\{ApplicationId}\Data`，当前为 `Sherry\com.sherry.accounting\Data`；改动该值等于换数据目录，需要迁移方案。
26. **Android 没有可靠的“应用正常退出”回调**：返回键只是退到后台，从最近任务划掉可能直接杀进程，`OnStop`/`Window.Stopped` 都不保证一定触发。任何“退出时做一次”的需求都要改成“切后台/停止时做 + 节流”，例如本地自动备份挂在 `Window.Stopped` / `Window.Destroying` 上。
27. **备份默认目录不能用 `FileSystem.AppDataDirectory`**：那是 `/data/user/0/<包名>/files`，用户和文件管理器都看不到。Android 要用 `Application.Context.GetExternalFilesDir(null)`（`/storage/emulated/0/Android/data/<包名>/files`）；Android 11+ 系统文件管理器仍可能限制 `Android/data`，兜底方案是「备份文件管理 → 分享」。
28. **Android 11+ 不要尝试用普通 `File` API 写用户任选目录**：`FolderPicker` 第三方实现即使能还原出物理路径，直接写 `Download/Documents` 也会因分区存储失败。正解是 `ACTION_OPEN_DOCUMENT_TREE` + `TakePersistableUriPermission`，所有读写走 `ContentResolver` / `DocumentsContract`，列表项保存 `content://` Uri 作为定位符；恢复/分享前先复制到 `FileSystem.CacheDirectory`。
29. **MAUI Shell 主页返回键判断**：`Shell.Current.Navigation.NavigationStack.Count <= 1` 且无 Modal 才是主页；子页面应把返回键交回 `OnBackPressedDispatcher`（临时 `Enabled=false` 后再 `OnBackPressed()`），否则会吞掉所有子页返回。`OnBackPressedCallback` 的命名空间是 `AndroidX.Activity`（不是 `.OnBackPressed`）。

---

## 6. 构建 / 测试 / 部署

```bash
# 仓库根
cd "C:/Users/admin/Desktop/记账APP/Personal_Accounting"

dotnet build Personal_Accounting/Personal_Accounting.csproj   # 双目标
dotnet test  Tests/Personal_Accounting.Tests/Personal_Accounting.Tests.csproj
```

> 说明：本机 Windows 安全策略会拦截 `testhost.exe`，上面的 `dotnet test` 依赖 §5.9 的构建后步骤自动移除它，直接执行即可。若换到不受拦截的环境，可从测试 csproj 删除 `RemoveTestHostAppHost` target。

Android 调试包：`Personal_Accounting/bin/Debug/net9.0-android/com.sherry.accounting-Signed.apk`

Windows 桌面（未打包，`WindowsPackageType=None`）：

```bash
dotnet build Personal_Accounting/Personal_Accounting.csproj -f net9.0-windows10.0.19041.0
# 产物：Personal_Accounting/bin/Debug/net9.0-windows10.0.19041.0/win10-x64/Personal_Accounting.exe
# 直接双击 exe 即可运行；数据在 %LOCALAPPDATA%\Sherry\com.sherry.accounting\Data\sherry.db
# 启动分段日志：同目录 crash.log（DEBUG 版首帧后写入 [startup] 行）
```

**AOT 手测包**（冷启动再降约 1.1s，全量构建约 8 分钟 / 增量约 4 分钟；产物覆盖上面同一个 APK 路径，之后跑普通 Debug 构建会覆盖回 JIT 版）：

```bash
dotnet build Personal_Accounting/Personal_Accounting.csproj -f net9.0-android -p:RunAOTCompilation=true
```

**启动分段计时**（DEBUG 包专用，`StartupTrace` 关键路径只存内存、首屏 `Loaded` 后一次性后台写 `crash.log` / logcat，零同步 I/O 干扰；`proc+` 可与 `am start -W` 的 WaitTime 对照）：

```bash
MSYS_NO_PATHCONV=1 "$ADB" shell am force-stop com.sherry.accounting
MSYS_NO_PATHCONV=1 "$ADB" shell am start -W -n com.sherry.accounting/crc64a336a13a5030dbc6.MainActivity
MSYS_NO_PATHCONV=1 "$ADB" shell run-as com.sherry.accounting grep '\[startup\]' files/crash.log
```

真机安装（Git Bash 下 `MSYS_NO_PATHCONV=1` 必须加，否则 `/data/...` 会被转成 Windows 路径）：

```bash
ADB="C:/Users/admin/AppData/Local/Android/platform-tools/adb.exe"   # 37.0.3
MSYS_NO_PATHCONV=1 "$ADB" push <apk> /data/local/tmp/app.apk
MSYS_NO_PATHCONV=1 "$ADB" shell pm install -r -d /data/local/tmp/app.apk
MSYS_NO_PATHCONV=1 "$ADB" shell am force-stop com.sherry.accounting
MSYS_NO_PATHCONV=1 "$ADB" shell am start -n com.sherry.accounting/crc64a336a13a5030dbc6.MainActivity
```

荣耀机注意事项：
- `adb 34.0.5` 不兼容 Android 17，必须用 37.0.3；`HonorSuiteService64` 会抢 USB，需先停止。
- USB 会间歇掉线；**不要用 `adb reconnect`**（会把设备踢掉且不易恢复），用 `kill-server` / `start-server` 抢在线窗口。
- 安装前先 `settings put global stay_on_while_plugged_in 3` + `KEYCODE_WAKEUP` 保持屏幕常亮。

---

## 7. 协作约定（用户偏好，2026-12-09 起）

- **后续只需：改代码 → 构建验证 → 安装到手机**。不要逐项截图核对，用户自己手动测试更快。
- 用户习惯一次给多个**编号优化点**，按编号逐项落地，最后统一构建安装即可。
- 视觉细节（图标大小、间距、颜色）用户很敏感，改动要小步、对齐参考图。
- 用户确认过「刚才我功能我测试了没问题」后再进入下一批需求，不反复追问验证结果。
- **每次修改 / 优化都必须同步更新 `DEV-MEMORY.md` 与 `docs/DEV-MEMORY-迭代日志.md`**（用户 2026-12-09 明确要求），不能只改代码。

---

## 8. 文档体系与更新规则

| 文件 | 定位 | 何时更新 |
| --- | --- | --- |
| `DEV-MEMORY.md`（本文件） | 当前进度、待办、技术栈、代码结构、约定；**新对话必读** | 每次交付结束时更新「快速状态」「当前进度」「待办」；**保持 ≤300 行** |
| `docs/DEV-MEMORY-迭代日志.md` | 逐次变更台账，可追溯 / 可回滚 | **每完成一个交付批次追加一条**，并同步更新文件头的「当前版本速览」 |
| `.workbuddy/memory/*.md` | Agent 内部工作日志与长期偏好 | 系统自动维护，不手动改 |

迭代日志每条固定四段：**新增了什么 / 优化了什么 / 修复了什么 / 影响范围**（涉及文件、数据库、不兼容变更、验证、提交锚点、回滚方式）。
版本号：功能 / 界面批次 → 次版本 +1；纯修复 / 微调 → 修订号 +1；架构级改造 → 主版本 +1。文档类提交不单独占版本。
回滚优先用 `git revert <commit>`（保留历史）；`git reset --hard` 属破坏性操作，执行前必须确认工作区。

> 数据库变更提醒：代码回滚不会回滚本地 SQLite 文件。目前全部为「加列 / 加表」兼容迁移，降级安全；若以后出现删列或语义变更，必须在迭代日志中补数据回滚方案。

---

## 9. 变更索引

| 版本 | 日期 | 内容 | 提交 |
| --- | --- | --- | --- |
| 1.0.0 | 2026-12-08 | 版本基线 | `0288416` |
| 1.1.0 | 2026-12-08 | 数据 / 性能 / 工程 / 体验 / 安全全量优化 | `48010ee` |
| 1.1.1 | 2026-12-08 | 首页语音按钮加号 | `3655c00` |
| 1.2.0 | 2026-12-08 | 日历切页优化 + 分类管理页重构 | `42d8eb7` |
| 1.2.1 | 2026-12-08 | 日历二次重做 + 图标尺寸 | `3630773` |
| 1.2.2 | 2026-12-08 | 年月滚轮 + 智能分类 + 我的页性能 | `c260721` |
| 1.3.0-a | 2026-12-09 | 五项体验优化（用户自测通过） | `a29e12f` |
| 1.3.0-b | 2026-12-09 | 路由复用 / 设置页虚拟化 / 性能探针 + DEV-MEMORY 文档体系 | `665da15` |
| 1.3.1 | 2026-12-09 | 修复测试宿主启动失败；双目标构建 0 警告 + xUnit 21/21 补验证 | `db312a3` |
| 1.3.2 | 2026-12-09 | 修复分类管理页底部 72dp 空白 | `2a4f230` |
| 1.3.3 | 2026-12-09 | 分类管理类目高度缩至 3/4；我的页数据管理/更多行统一到同高 | `6e82059` |
| 1.4.0 | 2026-12-09 | 「更多设置」可实现功能全部接真实消费端；不可实现项改为说明行；UiVersion 显示偏好缓存 | `522a62f`（紧随 `6e82059`） |
| 1.4.1 | 2026-12-09 | 冷启动优化：Tab 懒加载 + DB 后台初始化 + 首帧后加载 + AOT 包；启动分段计时；3.3s → 2.15s | `58cd3ab`（紧随 `d197431`） |
| 1.4.2 | 2026-12-09 | 冷启动第二轮：样式表瘦身 + 隐藏浮层延迟实例化 + 打点零 I/O；2.15s → 1.95s（-9.3%） | `158b16d`（紧随 `58cd3ab`） |
| 1.5.0 | 2026-12-09 | 分类管理两层结构重做 + 扁平化性能治理 + 首页滚动位置记忆 | 未提交（本机无 `git`） |
| 1.5.1 | 2026-12-09 | 分类数据安全修复：IsFallback 迁移、恢复预设补回、删除引用校验、重名校验、首页指纹轻量化、版本对齐 | 未提交（本机无 `git`） |
| 1.6.0 | 2026-12-09 | 首页全账本分页列表（20 条/页触底追加、跨年日期头）+ 子分类独立默认图标与一次性回填 | 未提交（本机无 `git`） |
| 1.7.0 | 2026-12-09 | 资产页重构：账户分组 + 总览口径修正 + ⋯ 菜单/搜索/排序/隐藏 + 金额构成；信用卡/充值卡；账户详情、资产隐藏、按类型列表三页；隐藏账户不出现在记账选择 | 未提交（本机无 `git`） |
| 1.7.1 | 2026-12-10 | 账单修改入口（详情汇总卡可点进手动记账编辑）+ 首页「手动记账」入口（通栏按钮改名并指向 RecordPage） | 未提交（本机无 `git`） |
| 1.7.2 | 2026-12-10 | 语音记账优化：遮罩事件驱动与系统 UI 解耦、无界面实时反馈（音量缩放/实时文本）、入口统一麦克风权限、CurrentActivity context、30s 超时+部分结果重置、启动看门狗快速失败、按失败原因分别提示、SpeechRequestCode 改高位、[Voice] 日志定位分支 | 未提交（本机无 `git`） |
| 1.7.3 | 2026-12-10 | 应用名称改为「周家记账」：四个语言 `strings.xml`（默认/zh-CN 周家记账、zh-TW 与 ja 周家記帳）+ csproj `ApplicationTitle` | 未提交（本机无 `git`） |
| 1.8.0 | 2026-12-11 | 账单详情：日期日历弹窗 + 不计入收支/预算两列真正落库与统计口径 | 未提交（本机无 `git`） |
| 1.9.0 | 2026-12-11 | 首页汇总卡四项数据可自定义：数据设置页（26 指标、实时预览、右侧选择列表）+ HomeStatsService 统一口径 + 更多设置入口 | 未提交（本机无 `git`） |

完整记录见 `docs/DEV-MEMORY-迭代日志.md`。
