using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Personal_Accounting.Data;
using Personal_Accounting.PageModels;
using Personal_Accounting.Pages;
using Personal_Accounting.Services;

namespace Personal_Accounting
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            StartupTrace.Mark("MauiProgram: enter");
            AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrashLog(e.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (_, e) => WriteCrashLog(e.Exception);

            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiCommunityToolkit()
                .ConfigureMauiHandlers(handlers =>
                {
#if IOS || MACCATALYST
                    handlers.AddHandler<Microsoft.Maui.Controls.CollectionView, Microsoft.Maui.Controls.Handlers.Items2.CollectionViewHandler2>();
#endif
                })
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                    fonts.AddFont("SegoeUI-Semibold.ttf", "SegoeSemibold");
                    fonts.AddFont("FluentSystemIcons-Regular.ttf", FluentUI.FontFamily);
                });

            // 数据库
            builder.Services.AddSingleton<AppDatabase>();
            builder.Services.AddSingleton<TransactionRepository>();
            builder.Services.AddSingleton<AccountRepository>();
            builder.Services.AddSingleton<CategoryRepository>();
            builder.Services.AddSingleton<TagRepository>();
            builder.Services.AddSingleton<SmartKeywordRepository>();
            builder.Services.AddSingleton<LedgerRepository>();
            builder.Services.AddSingleton<BudgetRepository>();
            builder.Services.AddSingleton<RecurringBillRepository>();

            // 服务
            builder.Services.AddSingleton<AppSettings>();
            builder.Services.AddSingleton<VoiceInput>();
            builder.Services.AddSingleton<LedgerContext>();
            builder.Services.AddSingleton<QuickRecordParser>();
            builder.Services.AddSingleton<RecurringBillService>();
            builder.Services.AddSingleton<HomeStatsService>();
            builder.Services.AddSingleton<BackupService>();
            builder.Services.AddSingleton<StartupWorkService>();
            builder.Services.AddSingleton<AppLockGuard>();
#if ANDROID
            builder.Services.AddSingleton<IAppLockService, AndroidAppLockService>();
#elif WINDOWS
            builder.Services.AddSingleton<IAppLockService, WindowsAppLockService>();
#endif

            // 页面模型
            builder.Services.AddSingleton<HomePageModel>();
            builder.Services.AddSingleton<CalendarPageModel>();
            builder.Services.AddSingleton<AssetsPageModel>();
            builder.Services.AddSingleton<StatsPageModel>();
            builder.Services.AddSingleton<ProfilePageModel>();

            // 页面
            builder.Services.AddSingleton<HomePage>();
            builder.Services.AddSingleton<CalendarPage>();
            builder.Services.AddSingleton<AssetsPage>();
            builder.Services.AddSingleton<StatsPage>();
            builder.Services.AddSingleton<ProfilePage>();

            builder.Services.AddTransientWithShellRoute<RecordPage, RecordPageModel>("record");
            builder.Services.AddTransientWithShellRoute<BillDetailPage, BillDetailPageModel>("detail");
            builder.Services.AddTransientWithShellRoute<QuickAddPage, QuickAddPageModel>("quickadd");
            builder.Services.AddTransientWithShellRoute<AccountEditPage, AccountEditPageModel>("account");
            builder.Services.AddTransientWithShellRoute<AccountDetailPage, AccountDetailPageModel>("assetdetail");
            builder.Services.AddTransientWithShellRoute<AssetHidePage, AssetHidePageModel>("assethide");
            builder.Services.AddTransientWithShellRoute<AssetListPage, AssetListPageModel>("assetlist");
            builder.Services.AddTransientWithShellRoute<CategoryEditPage, CategoryEditPageModel>("categoryedit");
            builder.Services.AddTransientWithShellRoute<SmartKeywordListPage, SmartKeywordListPageModel>("keywords");
            builder.Services.AddTransientWithShellRoute<SmartKeywordEditPage, SmartKeywordEditPageModel>("keywordedit");
            builder.Services.AddTransientWithShellRoute<BudgetPage, BudgetPageModel>("budget");
            builder.Services.AddTransientWithShellRoute<DataSettingsPage, DataSettingsPageModel>("datasettings");
            builder.Services.AddTransientWithShellRoute<PlaceholderPage, PlaceholderPageModel>("placeholder");
            builder.Services.AddTransientWithShellRoute<AboutPage, AboutPageModel>("about");
            builder.Services.AddTransientWithShellRoute<ImportExportPage, ImportExportPageModel>("importexport");
            builder.Services.AddTransientWithShellRoute<BillImportPage, BillImportPageModel>("billimport");
            builder.Services.AddTransientWithShellRoute<BillExportPage, BillExportPageModel>("billexport");
            builder.Services.AddTransientWithShellRoute<SearchPage, SearchPageModel>("search");
            builder.Services.AddTransientWithShellRoute<RecurringListPage, RecurringListPageModel>("recurring");
            builder.Services.AddTransientWithShellRoute<RecurringEditPage, RecurringEditPageModel>("recurringedit");
            builder.Services.AddTransientWithShellRoute<BackupPage, BackupPageModel>("backup");
            builder.Services.AddTransientWithShellRoute<BackupFilesPage, BackupFilesPageModel>("backupfiles");

            // 「分类管理」「更多设置」控件多，改成页面实例复用（见 CachedRouteFactory）：路由在 Build 之后注册
            builder.Services.AddTransient<ManageListPage>();
            builder.Services.AddTransient<ManageListPageModel>();
            builder.Services.AddTransient<SettingsPage>();
            builder.Services.AddTransient<SettingsPageModel>();

            // 应用锁页每次加锁新建，避免保留上一次验证状态。
            builder.Services.AddTransient<AppLockPage>();
            builder.Services.AddTransient<AppLockPageModel>();

            // 外观页无 PageModel，直接走 DI 解析。
            builder.Services.AddTransient<AppearancePage>();

            builder.Services.AddSingleton<AppShell>();

            var app = builder.Build();
            StartupTrace.Mark("MauiProgram: Build done");

            Routing.RegisterRoute("manage", new CachedRouteFactory<ManageListPage>(app.Services));
            Routing.RegisterRoute("settings", new CachedRouteFactory<SettingsPage>(app.Services));
            Routing.RegisterRoute("appearance", typeof(AppearancePage));

            // 数据库建表 / 列迁移 / 首次播种放到后台线程，与首屏 XAML 构建并行。
            // 首页 LoadAsync 会 await 同一个 EnsureInitializedAsync，内部 SemaphoreSlim 幂等保护，不会重复执行。
            _ = Task.Run(async () =>
                await app.Services.GetRequiredService<AppDatabase>().EnsureInitializedAsync());

            StartupTrace.Mark("MauiProgram: return");
            return app;
        }

        private static void WriteCrashLog(Exception? ex) =>
            AppDiagnostics.Log("未捕获异常。", ex);
    }
}
