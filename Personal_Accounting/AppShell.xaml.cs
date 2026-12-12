using Microsoft.Extensions.DependencyInjection;
using Personal_Accounting.Pages;
using Personal_Accounting.Services;

namespace Personal_Accounting
{
    public partial class AppShell : Shell
    {
        private static readonly string[] TabTitles = { "首页", "日历", "资产", "统计", "我的" };

        public AppShell(IServiceProvider services)
        {
            StartupTrace.Mark("AppShell: ctor enter");
            InitializeComponent();
            StartupTrace.Mark("AppShell: XAML done");

            // 首页立即创建；其余 4 个 Tab 交给 Shell 的 ContentTemplate 延迟到首次切换时再创建，
            // 避免冷启动一次性解析 5 份复杂 XAML、构建 5 棵控件树（含日历 42 格 / 统计 / 九宫格）。
            HomeTab.Content = services.GetRequiredService<HomePage>();
            CalendarTab.ContentTemplate = LazyPage("Calendar", () => services.GetRequiredService<CalendarPage>());
            AssetsTab.ContentTemplate = LazyPage("Assets", () => services.GetRequiredService<AssetsPage>());
            StatsTab.ContentTemplate = LazyPage("Stats", () => services.GetRequiredService<StatsPage>());
            ProfileTab.ContentTemplate = LazyPage("Profile", () => services.GetRequiredService<ProfilePage>());

            ApplyNavText(services.GetRequiredService<AppSettings>().ShowNavText);

            // 外观（背景色/壁纸）应用到每个新出现的页面，保证导航栈里的页都有当前外观。
            Navigated += (_, _) => AppearanceService.ApplyAll();

            StartupTrace.Mark("AppShell: ctor done");
        }

        /// <summary>延迟创建 Tab 页面；打点用于验证 Shell 是否真的把创建推迟到首次切换。</summary>
        private static DataTemplate LazyPage(string name, Func<Page> factory) =>
            new(() =>
            {
                StartupTrace.Mark($"AppShell: create {name}");
                return factory();
            });

        /// <summary>底部导航文字显隐，可在设置里即时切换，无需重启应用。</summary>
        public void ApplyNavText(bool show)
        {
            var tabs = new[] { HomeTab, CalendarTab, AssetsTab, StatsTab, ProfileTab };
            for (var i = 0; i < tabs.Length; i++)
                tabs[i].Title = show ? TabTitles[i] : "";
        }
    }
}
