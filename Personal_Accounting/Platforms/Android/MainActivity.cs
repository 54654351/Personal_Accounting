using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;

namespace Personal_Accounting
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, WindowSoftInputMode = SoftInput.AdjustResize, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        // P2-1：取高位值，避开 MauiAppCompatActivity 内部占用的 requestCode 区间
        internal const int SpeechRequestCode = 0x5102;
        internal static TaskCompletionSource<Intent?>? SpeechResultSource;

        protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
        {
            base.OnActivityResult(requestCode, resultCode, data);
            if (requestCode != SpeechRequestCode) return;

            var source = SpeechResultSource;
            SpeechResultSource = null;
            source?.TrySetResult(resultCode == Result.Ok ? data : null);
        }
    }
}
