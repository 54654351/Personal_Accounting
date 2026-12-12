using Microsoft.Extensions.DependencyInjection;
using Personal_Accounting.Services;

namespace Personal_Accounting
{
    public partial class App : Application
    {
        private readonly IServiceProvider _services;
        private readonly AppSettings _settings;

        public App(IServiceProvider services, AppSettings settings)
        {
            StartupTrace.Mark("App: ctor enter");
            InitializeComponent();
            StartupTrace.Mark("App: XAML done");
            // 「跟随系统」时 UserAppTheme 默认即 Unspecified，跳过赋值，
            // 避免冷启动对全部 AppThemeBinding 触发一次无谓的主题重算。
            if (settings.ThemeRaw != "system")
                UserAppTheme = settings.Theme;
            _services = services;
            _settings = settings;
            StartupTrace.Mark("App: ctor done");
        }

        /// <summary>定时主题：跨过浅色/深色时段边界时切换 UserAppTheme。</summary>
        private void ApplyScheduledTheme()
        {
            if (_settings.ThemeRaw != "auto") return;
            var want = _settings.Theme;
            if (UserAppTheme != want) UserAppTheme = want;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            StartupTrace.Mark("App: CreateWindow enter");
            var window = new Window(_services.GetRequiredService<AppShell>());
            StartupTrace.Mark("App: CreateWindow done");

#if WINDOWS
            // 界面按手机竖屏设计，桌面端给一个接近手机比例的独立窗口，避免铺满整屏。
            window.Width = 430;
            window.Height = 880;
            window.MinimumWidth = 380;
            window.MinimumHeight = 600;
#endif

            // 周期账单 / 自动预算等启动后台工作延后到首屏稳定之后，避免与首帧争 DB 与 CPU。
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(800),
                () => _ = _services.GetRequiredService<StartupWorkService>().RunOnceAsync());

            // 「本地自动备份」：Android 没有可靠的“退出应用”回调，返回键退出也只是切后台，
            // 因此把触发点放在窗口停止/销毁（切到后台、返回桌面、关闭窗口）上，由服务内部做 10 分钟节流。
            var backup = _services.GetRequiredService<BackupService>();
            window.Stopped += (_, _) =>
            {
                _ = backup.RunBackgroundBackupAsync();
                _services.GetRequiredService<AppLockGuard>().OnWindowBackgrounded();
            };
            window.Destroying += (_, _) => _ = backup.RunBackgroundBackupAsync();

            // 冷启动与从系统验证 / 后台返回时检查应用锁；Guard 内部会去重，不会叠多个锁页。
            window.Activated += (_, _) =>
            {
                _ = _services.GetRequiredService<AppLockGuard>().OnWindowActivatedAsync();
                ApplyScheduledTheme();
            };
#if WINDOWS
            // Windows 最小化 / 失去焦点（切到其他应用）后，重新激活时也要上锁。
            window.Deactivated += (_, _) => _services.GetRequiredService<AppLockGuard>().OnWindowBackgrounded();
#endif

            // 定时主题：应用在前台时每 30 秒检查一次是否跨过浅色/深色边界（后台由 Activated 兜底）。
            Dispatcher.StartTimer(TimeSpan.FromSeconds(30), () =>
            {
                ApplyScheduledTheme();
                return true;
            });

            return window;
        }
    }
}
