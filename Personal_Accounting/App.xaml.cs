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

            // 周期账单 / 自动预算等启动后台工作延后到首屏稳定之后，避免与首帧争 DB 与 CPU。
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(800),
                () => _ = _services.GetRequiredService<StartupWorkService>().RunOnceAsync());

            return window;
        }
    }
}
