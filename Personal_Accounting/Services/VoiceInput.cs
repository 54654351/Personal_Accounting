using System.Diagnostics;
using System.Text.RegularExpressions;
using Personal_Accounting.Models;
using Personal_Accounting.Utilities;

namespace Personal_Accounting.Services;

/// <summary>语音识别所处阶段，用于驱动界面遮罩（仅无界面识别才显示 App 遮罩）。</summary>
public enum VoicePhase
{
    Idle,
    /// <summary>正在调起系统自带的语音识别界面，系统界面会盖住 App，不显示 App 遮罩。</summary>
    LaunchingSystemUi,
    /// <summary>无界面识别中（系统没有识别界面时的回退），显示 App 遮罩并反馈音量/实时文本。</summary>
    ListeningNoUi,
}

/// <summary>语音识别结果：成功时 Text 非空且 FailReason 为 null；失败时 FailReason 说明原因。</summary>
public sealed record VoiceResult(string? Text, string? FailReason)
{
    public bool Succeeded => FailReason is null;
    public static VoiceResult Ok(string text) => new(text, null);
    public static VoiceResult Fail(string reason) => new(null, reason);
}

/// <summary>语音记账：调用系统语音识别；不可用时返回失败结果，由界面降级为键盘输入。</summary>
public class VoiceInput
{
    private static readonly Regex NumberPattern = new(@"\d+(\.\d{1,2})?", RegexOptions.Compiled);

    /// <summary>识别阶段变化（主线程触发）：VM 据此控制遮罩显隐。</summary>
    public event EventHandler<VoicePhase>? PhaseChanged;

    /// <summary>无界面识别时的麦克风音量（已归一化到 0~1），用于驱动 mic 图标缩放。</summary>
#pragma warning disable CS0067 // 仅 Android 的华为 ASR 分支会触发；Windows 分支只订阅不触发
    public event EventHandler<float>? RmsChanged;

    /// <summary>无界面识别时的实时（部分）识别文本。</summary>
    public event EventHandler<string>? PartialResult;
#pragma warning restore CS0067

    /// <summary>当前平台是否支持系统语音识别。</summary>
    public bool IsSupported =>
#if ANDROID
        true;
#else
        false;
#endif

    private void RaisePhase(VoicePhase phase)
    {
        Debug.WriteLine($"[Voice] phase -> {phase}");
        PhaseChanged?.Invoke(this, phase);
    }

    public async Task<VoiceResult> ListenAsync()
    {
#if ANDROID
        return await ListenAndroidAsync();
#else
        await Task.CompletedTask;
        return VoiceResult.Fail("unsupported_platform");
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
    /// <summary>入口：先统一请求麦克风权限，再决定走系统界面还是无界面回退。</summary>
    private async Task<VoiceResult> ListenAndroidAsync()
    {
        var activity = Platform.CurrentActivity;
        if (activity == null)
        {
            Debug.WriteLine("[Voice] no current activity");
            return VoiceResult.Fail("no_activity");
        }

        // P1-1：两个分支共用，入口统一请求麦克风权限，避免系统界面因权限被拒而静默返回。
        var perm = await Permissions.RequestAsync<Permissions.Microphone>();
        if (perm != PermissionStatus.Granted)
        {
            Debug.WriteLine($"[Voice] microphone permission denied: {perm}");
            return VoiceResult.Fail("permission_denied");
        }

        // ===== 优先：华为 ML Kit 实时语音识别（HMS Core） =====
        // 返回 null 表示引擎不可用（无 HMS Core / 初始化失败），继续走系统识别兜底。
        var huawei = await TryHuaweiAsrAsync();
        if (huawei != null)
            return huawei;

        // ===== 回退：系统语音识别 =====
        var intent = BuildSpeechIntent();
        var resolve = intent.ResolveActivity(activity.PackageManager!);
        Debug.WriteLine($"[Voice] ResolveActivity = {resolve?.ClassName ?? "null"}");

        if (resolve != null)
            return await ListenWithSystemUiAsync(activity, intent);

        Debug.WriteLine("[Voice] fallback to SpeechRecognizer (no UI)");
        return await ListenWithSpeechRecognizerAsync();
    }

    /// <summary>
    /// 尝试华为 ML Kit 实时语音识别：成功/明确失败返回结果；引擎未启动返回 null（交由系统识别兜底）。
    /// </summary>
    private async Task<VoiceResult?> TryHuaweiAsrAsync()
    {
        RaisePhase(VoicePhase.ListeningNoUi);
        try
        {
            var outcome = await Platforms.Android.HuaweiAsrHelper.ListenAsync(
                onRms: v => RmsChanged?.Invoke(this, v),
                onPartial: s => PartialResult?.Invoke(this, s),
                timeout: TimeSpan.FromSeconds(30));

            RaisePhase(VoicePhase.Idle);

            if (outcome.Succeeded)
                return VoiceResult.Ok(outcome.Text!);

            if (!outcome.Started)
            {
                Debug.WriteLine($"[Voice] Huawei ASR not started ({outcome.ErrorCode}: {outcome.ErrorMessage}), fallback to system");
                return null;
            }

            Debug.WriteLine($"[Voice] Huawei ASR failed ({outcome.ErrorCode}: {outcome.ErrorMessage})");
            return VoiceResult.Fail(outcome.ErrorCode == -3 ? "huawei_timeout" : "huawei_error");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Voice] Huawei ASR threw: {ex}");
            RaisePhase(VoicePhase.Idle);
            return null;
        }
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

    /// <summary>调起系统语音识别界面并等待识别结果（系统界面会盖住 App，不显示 App 遮罩）。</summary>
    private async Task<VoiceResult> ListenWithSystemUiAsync(Android.App.Activity activity, Android.Content.Intent intent)
    {
        RaisePhase(VoicePhase.LaunchingSystemUi);

        var tcs = new TaskCompletionSource<Android.Content.Intent?>(TaskCreationOptions.RunContinuationsAsynchronously);
        MainActivity.SpeechResultSource = tcs;

        try
        {
            activity.StartActivityForResult(intent, MainActivity.SpeechRequestCode);
        }
        catch (Exception ex)
        {
            MainActivity.SpeechResultSource = null;
            RaisePhase(VoicePhase.Idle);
            Debug.WriteLine($"[Voice] StartActivityForResult failed: {ex.Message}");
            return VoiceResult.Fail("system_ui_launch_failed");
        }

        var finished = await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(60)));
        RaisePhase(VoicePhase.Idle);

        if (finished != tcs.Task)
        {
            MainActivity.SpeechResultSource = null;
            Debug.WriteLine("[Voice] system UI timeout (60s)");
            return VoiceResult.Fail("system_ui_timeout");
        }

        var data = await tcs.Task;
        var matches = data?.GetStringArrayListExtra(Android.Speech.RecognizerIntent.ExtraResults);
        if (matches == null || matches.Count == 0)
        {
            Debug.WriteLine("[Voice] system UI returned no result");
            return VoiceResult.Fail("no_result");
        }
        return VoiceResult.Ok(matches[0]);
    }

    /// <summary>无界面识别（系统没有识别界面时的回退方案）：显示 App 遮罩，反馈音量与实时文本。</summary>
    private async Task<VoiceResult> ListenWithSpeechRecognizerAsync()
    {
        // P1-2：优先用 Activity context，部分国产 ROM 上 SpeechRecognizer 需要 Activity context 才能正常回调。
        var context = Platform.CurrentActivity ?? Android.App.Application.Context;
        if (context == null)
        {
            Debug.WriteLine("[Voice] no context for SpeechRecognizer");
            return VoiceResult.Fail("no_context");
        }
        if (!Android.Speech.SpeechRecognizer.IsRecognitionAvailable(context))
        {
            Debug.WriteLine("[Voice] SpeechRecognizer not available");
            return VoiceResult.Fail("recognizer_unavailable");
        }

        RaisePhase(VoicePhase.ListeningNoUi);

        // P1-3：30 秒超时；收到部分识别结果后重置计时，避免长句被中途打断。
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromSeconds(30));

        var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var listener = new SpeechListener(tcs,
            onPartial: s =>
            {
                PartialResult?.Invoke(this, s);
                try { cts.CancelAfter(TimeSpan.FromSeconds(30)); } catch { }
            },
            onRms: v => RmsChanged?.Invoke(this, v));

        // 启动看门狗：部分 ROM（如荣耀）的识别服务对第三方不可用，StartListening 后永不回调，
        // 会让用户干等 30 秒。若 4 秒内未收到 OnReadyForSpeech 且无任何结果，判定识别服务不可用，提前失败。
        var startupFailed = false;
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(TimeSpan.FromSeconds(4), cts.Token); }
            catch (TaskCanceledException) { return; }
            if (!listener.Ready && !tcs.Task.IsCompleted)
            {
                startupFailed = true;
                Debug.WriteLine("[Voice] recognizer not ready within 4s (service unavailable?)");
                try { cts.Cancel(); } catch { }
            }
        });

        Android.Speech.SpeechRecognizer? recognizer = null;

        // 语音识别对象必须在主线程创建、启动与销毁
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                recognizer = Android.Speech.SpeechRecognizer.CreateSpeechRecognizer(context);
                if (recognizer == null)
                {
                    Debug.WriteLine("[Voice] CreateSpeechRecognizer returned null");
                    tcs.TrySetResult(null);
                    return;
                }
                recognizer.SetRecognitionListener(listener);
                recognizer.StartListening(BuildSpeechIntent());
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Voice] StartListening exception: {ex.Message}");
                tcs.TrySetResult(null);
            }
        });

        var delayTask = Task.Delay(Timeout.Infinite, cts.Token);
        var finished = await Task.WhenAny(tcs.Task, delayTask);
        var result = finished == tcs.Task ? await tcs.Task : null;
        var timedOut = finished != tcs.Task;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try { recognizer?.StopListening(); } catch { }
            try { recognizer?.Destroy(); } catch { }
            listener.Dispose();
        });

        RaisePhase(VoicePhase.Idle);

        if (timedOut)
        {
            Debug.WriteLine(startupFailed ? "[Voice] recognizer not ready (startup watchdog)" : "[Voice] no-UI recognizer timeout (30s)");
            return VoiceResult.Fail(startupFailed ? "recognizer_not_ready" : "timeout");
        }
        if (result is null)
        {
            Debug.WriteLine("[Voice] no-UI recognizer returned null (error or empty)");
            return VoiceResult.Fail("recognizer_error");
        }
        return VoiceResult.Ok(result);
    }

    private sealed class SpeechListener : Java.Lang.Object, Android.Speech.IRecognitionListener
    {
        private readonly TaskCompletionSource<string?> _tcs;
        private readonly Action<string>? _onPartial;
        private readonly Action<float>? _onRms;

        public SpeechListener(TaskCompletionSource<string?> tcs, Action<string>? onPartial = null, Action<float>? onRms = null)
        {
            _tcs = tcs;
            _onPartial = onPartial;
            _onRms = onRms;
        }

        public void OnResults(Android.OS.Bundle? results)
        {
            var matches = results?.GetStringArrayList(Android.Speech.SpeechRecognizer.ResultsRecognition);
            Debug.WriteLine($"[Voice] OnResults count={matches?.Count ?? 0}");
            _tcs.TrySetResult(matches != null && matches.Count > 0 ? matches[0] : null);
        }

        public void OnPartialResults(Android.OS.Bundle? partialResults)
        {
            var matches = partialResults?.GetStringArrayList(Android.Speech.SpeechRecognizer.ResultsRecognition);
            if (matches != null && matches.Count > 0)
            {
                Debug.WriteLine($"[Voice] OnPartialResults: {matches[0]}");
                _onPartial?.Invoke(matches[0]);
            }
        }

        public void OnRmsChanged(float rmsdB)
        {
            // rmsdB 大致在 -2 ~ 10 区间，归一化到 0~1
            var level = Math.Clamp((rmsdB + 2f) / 12f, 0f, 1f);
            _onRms?.Invoke(level);
        }

        public void OnError([Android.Runtime.GeneratedEnum] Android.Speech.SpeechRecognizerError error)
        {
            Debug.WriteLine($"[Voice] OnError: {error}");
            _tcs.TrySetResult(null);
        }

        public volatile bool Ready;
        public void OnReadyForSpeech(Android.OS.Bundle? @params)
        {
            Ready = true;
            Debug.WriteLine("[Voice] OnReadyForSpeech");
        }
        public void OnBeginningOfSpeech() => Debug.WriteLine("[Voice] OnBeginningOfSpeech");
        public void OnBufferReceived(byte[]? buffer) { }
        public void OnEndOfSpeech() => Debug.WriteLine("[Voice] OnEndOfSpeech");
        public void OnEvent(int eventType, Android.OS.Bundle? @params) { }
    }
#endif
}
