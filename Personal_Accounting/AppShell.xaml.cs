using Microsoft.Extensions.DependencyInjection;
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

            if (!services.GetRequiredService<AppSettings>().ShowNavText)
            {
                HomeTab.Title = "";
                CalendarTab.Title = "";
                AssetsTab.Title = "";
                StatsTab.Title = "";
                ProfileTab.Title = "";
            }
        }
    }
}
