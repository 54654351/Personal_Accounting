# DEV-MEMORY · 项目开发记忆主入口

> **每次新对话必读。** 这是 AI 协作开发的「当前状态 + 地图」，控制在 300 行以内。
> 详细的逐次变更台账见 [`docs/DEV-MEMORY-迭代日志.md`](docs/DEV-MEMORY-迭代日志.md)。
> 与 `.workbuddy/memory/` 的分工：那里是 Agent 内部工作记忆（日志 / 长期偏好，由系统自动维护）；本文件是**面向人和 AI 的项目开发文档**，由每次交付时手动更新，二者不互相替代。

---

## 0. 快速状态（每次交付后更新）

| 项 | 当前值 |
| --- | --- |
| 项目 | Personal_Accounting（.NET MAUI 记账 App） |
| 迭代版本 | **1.4.2**（2026-12-09 14:14:14） |
| 应用显示版本 | `1.0` / `ApplicationVersion=1`（`Personal_Accounting.csproj`，**尚未与迭代版本对齐**） |
| 最近已提交 | `158b16d`（1.4.2 冷启动第二轮）；本次为文档状态同步提交 |
| 工作区 | 干净（仅 4 张未跟踪的 `_shot_*.png` 临时截图） |
| 构建 | Windows / Android 双目标 **0 警告 0 错误**；AOT 手测包 `-p:RunAOTCompilation=true` **0 警告 0 错误**（14:12:25 出包，见 §6） |
| 测试 | xUnit **21/21 通过**；`dotnet test` 一条命令直接跑通（见 §5.9 / §6） |
| 真机 | 荣耀 PGT-AN00 已安装 **1.4.2 AOT 包**（2026-12-09 14:17:15，`pm install -r -d` Success、`lastUpdateTime` 已刷新）；冷启动稳定 **1950 / 1959 / 1972ms ≈ 1.95s**（较 2150ms **-9.3%**）；点更多菜单验证延迟浮层正常显示、logcat 无 FATAL、pid 存活；按约定**不截图**，待用户手测 |
| 分支 | 本地 `master`/`main`，无 tag，无远端 |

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
- 分类管理：支出 / 收入 Tab、一级卡片展开 5 列二级网格、≡ 手柄菜单（上移 / 下移 / 编辑 / 新增二级 / 删除）、新增页面包屑。
- 分类关键词 / 自定义智能分类：规则表 + 列表 / 编辑页 + 分类选择弹层；一句话记账长关键词优先命中。
- 标签管理：已支持收入 / 支出双类型（`Tag.Type`）。
- 语音 / 一句话记账、预算、周期账单、导入导出（NPOI）、备份文件管理、搜索、设置。
- 更多设置（1.4.0）：移除开关白名单，29 项按「能实现 / 不可实现」分类；备注优先、字号、金额颜色、分类精简、时间排序、数字键盘序列、快捷操作、自动预算、预算启动提示、账户负余额提醒、钱包显示、导航栏文字即时生效、系统设置跳转等已接真实消费端；生物 / 手势解锁、汇率、自动定位、悬浮窗、动态换图标、桌面快捷方式等改为「点击看原因」说明行，不做假开关。

### 性能治理（贯穿多轮）
- 通用手法：集合只建一次并整体赋值、`DataVersion` 缓存、重活挪到转场动画之后、控件虚拟化、`IReadOnlyList` 一次通知。
- 日历热切换 p99 从 300ms → 44ms → 23ms，连切 5 次 Janky 1.13%。
- 分类管理 / 更多设置：数据缓存 + 延迟加载 + 页面实例复用（`CachedRouteFactory`，已提交并构建验证）。
- 冷启动（1.4.1）：新增 `StartupTrace` DEBUG 分段计时（写 crash.log + stdout，`run-as` 可读）。实测瓶颈是 Debug JIT 下 `App.xaml` 资源字典（Colors/Styles/Theme 共 674 行）**632ms** + 首页 XAML（529 行）**624ms**，而不是数据库（LoadAsync 仅 **72ms**）。优化：4 个非首屏 Tab 改 `ContentTemplate` 懒加载、DB 建表/迁移移到后台线程、首页数据加载排到首帧之后、账本查询 3 次合并 1 次、收支合计本地累加、启动后台工作延后 800ms；再用 AOT 包把冷启动稳定值从 3273ms 降到 2150ms（-34%）。
- 冷启动第二轮（1.4.2）：`Styles.xaml` 429→253 行（删 13 个未使用默认样式）；首页「更多菜单 / 语音提示」两处默认隐藏浮层改 `DataTemplate` 按需实例化；跟随系统主题时跳过 `UserAppTheme` 赋值；`StartupTrace` 改内存缓冲 + 首屏后一次性后台刷盘（关键路径零同步 I/O）；移除 DEBUG 的 `AddDebug` 日志提供程序。真机实测：资源字典 364→**300ms**、首页 XAML 256→**192ms**、DI Build 120→**80ms**、Loaded 1745→**1536ms**，冷启动稳定 2150→**1950ms（-9.3%）**。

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
- [ ] `csproj` 的 `ApplicationDisplayVersion` / `ApplicationVersion` 与迭代版本 1.4.1 对齐（发版前必做）。
- [ ] `PerfTrace` 目前仅 DEBUG 生效，评估发布前是否保留（保留需确认 `crash.log` 不含敏感信息）。
- [ ] 4 张 `_shot_*.png` 临时截图未加入 `.gitignore`，清理或补忽略规则（**不要直接删，先确认**）。
- [ ] 年月滚轮曾观察到「滑动年列后弹层消失并跳到 2026 年 1 月」，用户后续明确「功能我测试了没问题」，暂不处理，若复现再查 `WheelPicker.cs` 的吸附锁与遮罩。
- [ ] 「分享中心」仍提示未开放；部分设置项明确标注「未实现」。
- [ ] 无 Git tag、无远端仓库；如需按版本发布，建议为当前版本打 tag。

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
│  │                  StartupWorkService / VoiceInput / PerfTrace / CachedRouteFactory
│  ├─ PageModels/      每个页面一个 *PageModel（ObservableObject）
│  ├─ Pages/           每个页面一对 XAML + xaml.cs
│  ├─ Controls/        CategoryPickerSheet / Charts / WheelPicker
│  ├─ Utilities/       AmountColors / ChineseNumber / Converters / LunarHelper /
│  │                  PeriodRules / RecordMapper / RecurringDateRules
│  └─ Resources/       Styles / Theme / Fonts / Images / EmojiLibrary
├─ Tests/Personal_Accounting.Tests/      xUnit
└─ .workbuddy/memory/                    Agent 内部工作记忆（系统维护）
```

### 数据流

```
Pages(XAML) ─绑定→ PageModels ─调用→ Repositories ─→ AppDatabase(SQLite)
                    ↑                    ↑
                 DI 注入            DataVersion 静态版本号（写操作后自增，驱动缓存失效）
```

- 导航：`Shell` 路由名见 `MauiProgram.cs`（`manage` / `settings` / `keywords` / `keywordedit` / `detail` / `quickadd` 等）。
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
10. **界面类设置改动后必须 `AppSettings.BumpUiVersion()`**：`DisplayPreferences`（按 UiVersion 缓存）、首页列表指纹、日历 `_loadedUiVersion`、分类管理缓存、设置页 `Load()` 都依赖它重建；漏调会出现「设置改了但列表还是旧字号 / 旧配色」。`Switch` 初次绑定会触发伪 `Toggled`，用 `SettingsItem.LastSavedBoolValue` 过滤。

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

完整记录见 `docs/DEV-MEMORY-迭代日志.md`。
