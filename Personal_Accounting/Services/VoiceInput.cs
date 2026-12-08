using System.Text.RegularExpressions;
using Personal_Accounting.Models;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.Services;

/// <summary>语音记账：调用系统语音识别；不可用时返回 null，由界面降级为键盘输入</summary>
public class VoiceInput
{
    private static readonly Regex NumberPattern = new(@"\d+(\.\d{1,2})?", RegexOptions.Compiled);

    /// <summary>当前平台是否支持系统语音识别。</summary>
    public bool IsSupported =>
#if ANDROID
        true;
#else
        false;
#endif

    public async Task<string?> ListenAsync()
    {
#if ANDROID
        return await ListenAndroidAsync();
#else
        await Task.CompletedTask;
        return null;
#endif
    }

    /// <summary>从识别文本中抽取金额（分）</summary>
    public static long ExtractAmount(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;

        var match = NumberPattern.Match(text);
        if (match.Success && Money.TryParseToCents(match.Value, out var cents))
            return cents;

        if (ChineseNumber.TryFind(text, out var chineseCents))
            return chineseCents;

        return 0;
    }

#if ANDROID
    /// <summary>优先调起手机自带的语音识别界面，不可用时回退到无界面识别</summary>
    private static async Task<string?> ListenAndroidAsync()
    {
        var activity = Platform.CurrentActivity;
        if (activity == null) return null;

        var intent = BuildSpeechIntent();
        if (intent.ResolveActivity(activity.PackageManager!) != null)
            return await ListenWithSystemUiAsync(activity, intent);

        return await ListenWithSpeechRecognizerAsync();
    }

    private static Android.Content.Intent BuildSpeechIntent()
    {
        var intent = new Android.Content.Intent(Android.Speech.RecognizerIntent.ActionRecognizeSpeech);
        intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguageModel, Android.Speech.RecognizerIntent.LanguageModelFreeForm);
        intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguage, "zh-CN");
        intent.PutExtra(Android.Speech.RecognizerIntent.ExtraLanguagePreference, "zh-CN");
        intent.PutExtra(Android.Speech.RecognizerIntent.ExtraPrompt, "请说出要记的账，例如：午餐二十五元");
        intent.PutExtra(Android.Speech.RecognizerIntent.ExtraMaxResults, 3);
        return intent;
    }

    /// <summary>调起系统语音识别界面并等待识别结果</summary>
    private static async Task<string?> ListenWithSystemUiAsync(Android.App.Activity activity, Android.Content.Intent intent)
    {
        var tcs = new TaskCompletionSource<Android.Content.Intent?>(TaskCreationOptions.RunContinuationsAsynchronously);
        MainActivity.SpeechResultSource = tcs;

        try
        {
            activity.StartActivityForResult(intent, MainActivity.SpeechRequestCode);
        }
        catch
        {
            MainActivity.SpeechResultSource = null;
            return null;
        }

        var finished = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(60)));
        if (finished != tcs.Task)
        {
            MainActivity.SpeechResultSource = null;
            return null;
        }

        var data = await tcs.Task;
        var matches = data?.GetStringArrayListExtra(Android.Speech.RecognizerIntent.ExtraResults);
        return matches != null && matches.Count > 0 ? matches[0] : null;
    }

    /// <summary>无界面识别（系统没有识别界面时的回退方案）</summary>
    private static async Task<string?> ListenWithSpeechRecognizerAsync()
    {
        var status = await Permissions.RequestAsync<Permissions.Microphone>();
        if (status != PermissionStatus.Granted) return null;

        var context = Android.App.Application.Context;
        if (context == null) return null;
        if (!Android.Speech.SpeechRecognizer.IsRecognitionAvailable(context)) return null;

        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var listener = new SpeechListener(tcs);
        Android.Speech.SpeechRecognizer? recognizer = null;

        // 语音识别对象必须在主线程创建、启动与销毁
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                recognizer = Android.Speech.SpeechRecognizer.CreateSpeechRecognizer(context);
                if (recognizer == null) { tcs.TrySetResult(null); return; }
                recognizer.SetRecognitionListener(listener);
                recognizer.StartListening(BuildSpeechIntent());
            }
            catch { tcs.TrySetResult(null); }
        });

        var finished = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(15)));
        var result = finished == tcs.Task ? await tcs.Task : null;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try { recognizer?.StopListening(); } catch { }
            try { recognizer?.Destroy(); } catch { }
            listener.Dispose();
        });

        return result;
    }

    private sealed class SpeechListener : Java.Lang.Object, Android.Speech.IRecognitionListener
    {
        private readonly TaskCompletionSource<string?> _tcs;
        public SpeechListener(TaskCompletionSource<string?> tcs) => _tcs = tcs;

        public void OnResults(Android.OS.Bundle? results)
        {
            var matches = results?.GetStringArrayList(Android.Speech.SpeechRecognizer.ResultsRecognition);
            _tcs.TrySetResult(matches != null && matches.Count > 0 ? matches[0] : null);
        }

        public void OnError([Android.Runtime.GeneratedEnum] Android.Speech.SpeechRecognizerError error) =>
            _tcs.TrySetResult(null);

        public void OnReadyForSpeech(Android.OS.Bundle? @params) { }
        public void OnBeginningOfSpeech() { }
        public void OnRmsChanged(float rmsdB) { }
        public void OnBufferReceived(byte[]? buffer) { }
        public void OnEndOfSpeech() { }
        public void OnPartialResults(Android.OS.Bundle? partialResults) { }
        public void OnEvent(int eventType, Android.OS.Bundle? @params) { }
    }
#endif
}
