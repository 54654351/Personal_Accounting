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
            InitializeComponent();

            HomeTab.Content = services.GetRequiredService<HomePage>();
            CalendarTab.Content = services.GetRequiredService<CalendarPage>();
            AssetsTab.Content = services.GetRequiredService<AssetsPage>();
            StatsTab.Content = services.GetRequiredService<StatsPage>();
            ProfileTab.Content = services.GetRequiredService<ProfilePage>();

            ApplyNavText(services.GetRequiredService<AppSettings>().ShowNavText);
        }

        /// <summary>底部导航文字显隐，可在设置里即时切换，无需重启应用。</summary>
        public void ApplyNavText(bool show)
        {
            var tabs = new[] { HomeTab, CalendarTab, AssetsTab, StatsTab, ProfileTab };
            for (var i = 0; i < tabs.Length; i++)
                tabs[i].Title = show ? TabTitles[i] : "";
        }
    }
}
