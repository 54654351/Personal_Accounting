using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using AndroidX.Activity;
using Personal_Accounting.Services;

namespace Personal_Accounting
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, WindowSoftInputMode = SoftInput.AdjustResize, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        // P2-1：取高位值，避开 MauiAppCompatActivity 内部占用的 requestCode 区间
        internal const int SpeechRequestCode = 0x5102;
        internal const int BackupFolderRequestCode = 0x5103;
        internal static TaskCompletionSource<Intent?>? SpeechResultSource;
        internal static TaskCompletionSource<Android.Net.Uri?>? BackupFolderSource;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            // 兼容 Android 13+ 预测式返回；传统返回路径由下面的 OnBackPressed 优先处理主页逻辑。
            OnBackPressedDispatcher.AddCallback(this, new ExitBackCallback(this));
        }

        public override void OnBackPressed()
        {
            if (IsAppLockVisible()) return;

            if (IsRootPage())
            {
                HandleRootBack();
                return;
            }
#pragma warning disable CS0612 // 兼容尚未迁移到 OnBackPressedDispatcher 的 Shell 导航
            base.OnBackPressed();
#pragma warning restore CS0612
        }

        private static bool IsAppLockVisible() =>
            IPlatformApplication.Current?.Services.GetService(typeof(AppLockGuard)) as AppLockGuard
            is { IsLockPageVisible: true };

        private static bool IsRootPage()
        {
            var nav = Shell.Current?.Navigation;
            return nav != null
                   && (nav.NavigationStack?.Count ?? 1) <= 1
                   && (nav.ModalStack?.Count ?? 0) == 0;
        }

        private long _lastBackMs;
        private Toast? _exitToast;

        /// <summary>返回键在主页时的行为：双击退出，或一次回到桌面（后台运行）。</summary>
        internal void HandleRootBack()
        {
            var confirmExit = Preferences.Default.Get("set_exit_confirm", true);
            if (!confirmExit)
            {
                MoveTaskToBack(true);
                return;
            }

            var now = SystemClock.ElapsedRealtime();
            if (now - _lastBackMs <= 2000)
            {
                _exitToast?.Cancel();
                _exitToast = null;
                FinishAffinity();
                return;
            }

            _lastBackMs = now;
            _exitToast?.Cancel();
            _exitToast = Toast.MakeText(this, "再按一次返回键退出应用", ToastLength.Short);
            _exitToast?.Show();
        }

        protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
        {
            base.OnActivityResult(requestCode, resultCode, data);
            if (requestCode == SpeechRequestCode)
            {
                var source = SpeechResultSource;
                SpeechResultSource = null;
                source?.TrySetResult(resultCode == Result.Ok ? data : null);
                return;
            }

            if (requestCode == BackupFolderRequestCode)
            {
                var source = BackupFolderSource;
                BackupFolderSource = null;
                var uri = resultCode == Result.Ok ? data?.Data : null;
                if (uri != null)
                {
                    try
                    {
                        // 持久化目录授权，重启应用后仍可向该目录写入备份。
                        ContentResolver?.TakePersistableUriPermission(
                            uri,
                            ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);
                    }
                    catch
                    {
                        // 部分系统不支持持久授权，仍允许本次使用，重启后可能需要重新选择。
                    }
                }
                source?.TrySetResult(uri);
            }
        }

        /// <summary>主页返回键：开启“退出时提示”时双击退出，关闭时一次返回桌面（后台运行）。</summary>
        private sealed class ExitBackCallback : OnBackPressedCallback
        {
            private readonly MainActivity _activity;

            public ExitBackCallback(MainActivity activity) : base(enabled: true)
            {
                _activity = activity;
            }

            public override void HandleOnBackPressed()
            {
                if (MainActivity.IsAppLockVisible()) return;

                if (MainActivity.IsRootPage())
                {
                    _activity.HandleRootBack();
                    return;
                }

                // 子页面：临时禁用自己，把返回键交给 Shell 的默认导航回调。
                Enabled = false;
                _activity.OnBackPressedDispatcher.OnBackPressed();
                Enabled = true;
            }
        }
    }
}
