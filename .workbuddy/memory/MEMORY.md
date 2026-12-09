# 项目长期笔记

## 项目概况
- .NET MAUI (.NET 9) 记账 App；主项目 `Personal_Accounting/`，xUnit 测试 `Tests/Personal_Accounting.Tests/`。
- 双目标：`net9.0-android`、`net9.0-windows10.0.19041.0`；Android 调试包为 `Personal_Accounting/bin/Debug/net9.0-android/com.sherry.accounting-Signed.apk`。
- 真机：荣耀 PGT-AN00（AHPB023308001761）。adb 用 `C:/Users/admin/AppData/Local/Android/platform-tools/adb.exe`（37.0.3，34.0.5 不兼容 Android 17）。
- 安装流程：Git Bash 下加 `MSYS_NO_PATHCONV=1`，`adb push <apk> /data/local/tmp/app.apk` → `adb shell pm install -r -d /data/local/tmp/app.apk` → `am force-stop` + `am start -n com.sherry.accounting/crc64a336a13a5030dbc6.MainActivity`。
- 荣耀机 USB 连接不稳：`adb reconnect` 会把设备踢掉且不易恢复；用 kill-server/start-server 抢在线窗口，并先 `settings put global stay_on_while_plugged_in 3` + `KEYCODE_WAKEUP` 保持屏幕常亮。HonorSuiteService64 须停止。

## 用户协作偏好（2026-12-09 起）
- **后续只需：改代码 → 构建验证 → 安装到手机**，不要逐项截图核对；用户自己手动测试更快。
- 用户习惯一次给多个编号优化点，按编号逐项落地、最后统一构建安装即可。
- 视觉细节（图标大小、间距、颜色）用户很敏感，改动要小步、对齐参考图。

## 文档体系（2026-12-09 起）
- 根目录 `DEV-MEMORY.md` 是**新对话必读主入口**（当前进度/待办/技术栈/代码结构，≤300 行）；`docs/DEV-MEMORY-迭代日志.md` 是逐次变更台账（每批次追加一条：新增/优化/修复/影响范围 + 提交锚点 + 回滚方式）。
- 每完成一个交付批次：更新主入口「快速状态/进度/待办」，并在迭代日志末尾追加新条目、同步文件头「当前版本速览」。版本号：功能批次涨次版本、纯修复涨修订号、架构改造涨主版本。
- 与 `.workbuddy/memory/` 分工：后者是 Agent 内部工作记忆（系统维护），前者是面向人和 AI 的项目文档（手动维护），不互相替代。

## 技术约定与踩坑
- FluentUI 字体只有 Regular，`FontAttributes=Bold` 会让字形消失；小加号用两个 BoxView 画（9dp 臂 / 2dp 线宽）。
- ImageButton 想精确控制可见大小：`Aspect="Center"` + 调 FontImageSource 的 Size；`AspectFit` 会把字形放大填满按钮。
- MAUI FlexLayout：`Basis="25%"` + 水平 Padding 会溢出导致 4 列变 3 列、整行被裁；用 `Basis="24%" Grow=1 Shrink=1` 且水平 Padding=0。
- 父容器挂 SwipeGestureRecognizer 会吞掉子控件 Tap；日历点击改为在 DaysGrid 上用 `e.GetPosition` 换算行列索引。
- 切页卡顿的通用解法：集合只建一次并整体赋值、按 Repository 静态 DataVersion 缓存、重活 `Dispatcher.DispatchDelayed(120ms)` 挪到转场动画之后。
- 数据库加列必须同时写 `CREATE TABLE` 与 `EnsureColumnAsync` 迁移；`RestoreFromFileAsync` 会把 `_ready=false`，下次初始化补列。
- Windows 目标 0 警告是硬要求（XC0025 编译绑定告警需清零）；提交前跑 `dotnet test`。
