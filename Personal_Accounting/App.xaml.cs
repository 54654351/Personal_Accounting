using Microsoft.Extensions.DependencyInjection;
using Personal_Accounting.Services;

namespace Personal_Accounting
{
    public partial class App : Application
    {
        private readonly IServiceProvider _services;

        public App(IServiceProvider services, AppSettings settings)
        {
            InitializeComponent();
            UserAppTheme = settings.Theme;
            _services = services;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(_services.GetRequiredService<AppShell>());
        }
    }
}
