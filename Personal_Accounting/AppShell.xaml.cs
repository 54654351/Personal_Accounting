using Microsoft.Extensions.DependencyInjection;
using Personal_Accounting.Data;
using Personal_Accounting.Pages;
using Personal_Accounting.Services;

namespace Personal_Accounting
{
    public partial class AppShell : Shell
    {
        public AppShell(IServiceProvider services)
        {
            InitializeComponent();

            HomeTab.Content = services.GetRequiredService<HomePage>();
            CalendarTab.Content = services.GetRequiredService<CalendarPage>();
            AssetsTab.Content = services.GetRequiredService<AssetsPage>();
            StatsTab.Content = services.GetRequiredService<StatsPage>();
            ProfileTab.Content = services.GetRequiredService<ProfilePage>();

            // 启动时后台生成已到期的周期账单
            _ = Task.Run(async () =>
            {
                try
                {
                    await services.GetRequiredService<AppDatabase>().EnsureInitializedAsync();
                    await services.GetRequiredService<RecurringBillService>().GenerateDueAsync();
                }
                catch
                {
                    // 生成失败不影响应用启动
                }
            });
        }
    }
}
