using Microsoft.Extensions.DependencyInjection;
using Personal_Accounting.Services;

namespace Personal_Accounting
{
    public partial class App : Application
    {
        private readonly IServiceProvider _services;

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
            StartupTrace.Mark("App: ctor done");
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
            window.Stopped += (_, _) => _ = backup.RunBackgroundBackupAsync();
            window.Destroying += (_, _) => _ = backup.RunBackgroundBackupAsync();

            return window;
        }
    }
}
