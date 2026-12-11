using Microsoft.UI.Xaml;

namespace Personal_Accounting.WinUI
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    public partial class App : MauiWinUIApplication
    {
        /// <summary>
        /// Initializes the singleton application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
            // WinUI 渲染/弹窗阶段的异常不会经过 Android 那套全局钩子，这里补一层日志便于排查。
            UnhandledException += (_, e) =>
                Personal_Accounting.Services.AppDiagnostics.Log("WinUI 未处理异常。", e.Exception);

            this.InitializeComponent();
        }

        protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
    }

}
