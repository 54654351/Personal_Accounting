#if ANDROID
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading;
using Android.Content;
using Android.OS;
using Android.Runtime;
using Com.Huawei.Hms.Mlsdk.Asr;
using Debug = System.Diagnostics.Debug;

namespace Personal_Accounting.Platforms.Android;

/// <summary>
/// 华为 ML Kit 实时语音识别封装。
/// 需要设备已安装 HMS Core（华为/荣耀机型自带；其它机型可安装 HMS Core APK）。
/// 中文/英文识别在所有机型可用，且无需系统语音识别界面。
/// </summary>
internal static class HuaweiAsrHelper
{
    // 以下键值取自 ml-computer-voice-asr 3.15.1.301 的绑定元数据（MLAsrConstants/MLAsrRecognizer 常量）
    private const string ActionRecognizeSpeech = "com.huawei.hms.mlsdk.action.RECOGNIZE_SPEECH";
    private const string ExtraLanguage = "LANGUAGE";
    private const string ResultsRecognized = "results_recognized";
    private const string ResultsRecognizing = "results_recognizing";
    // MLAsrConstants.FEATURE = "FEATURE"；FEATURE_ALLINONE = 12（识别完成后经 onResults 一次性返回）
    private const string ExtraFeature = "FEATURE";
    private const int FeatureAllInOne = 12;

    /// <summary>
    /// 识别期间对 listener 的强引用。
    /// Java 侧仅以 JNI 弱引用持有托管 peer，若无强引用，GC 可能在回调到达前回收 AsrListener；
    /// 之后 SDK 回调时运行时会用 native handle 重新激活托管实例，缺激活构造函数即抛
    /// NotSupportedException（"Unable to activate instance"）→ 主线程 FATAL → 闪退。
    /// </summary>
    private static AsrListener? _activeListener;

    /// <summary>AGC 配置灌入只需一次（进程内幂等）。</summary>
    private static int _agcOverlayDone;

    /// <summary>
    /// 非 Gradle(AGCP) 工程：AGC SDK 不会自动读取 assets/agconnect-services.json，
    /// AGConnectServicesConfig 的 client/app_id、api_key 等全为 null（真机日志 region / project_id: null），
    /// ML Kit 云端 ASR 因而拿不到 appId、退化上报包名 → 服务端 "appId is invalid" / 11203(subError 3002)。
    /// 用官方 AGConnectServicesConfig.fromContext(...).overlayWith(InputStream) 把配置灌进默认实例。
    /// agconnect-core 以 Bind=false 引入、无 C# 绑定，故走 Java 反射；幂等，失败不影响主流程。
    /// </summary>
    private static void EnsureAgcConfig(Context context)
    {
        if (Interlocked.Exchange(ref _agcOverlayDone, 1) != 0) return;
        try
        {
            byte[] bytes;
            using (var s = context.Assets!.Open("agconnect-services.json"))
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                bytes = ms.ToArray();
            }

            var ctxCls = Java.Lang.Class.ForName("android.content.Context")!;
            var inCls = Java.Lang.Class.ForName("java.io.InputStream")!;
            var cfgCls = Java.Lang.Class.ForName("com.huawei.agconnect.config.AGConnectServicesConfig")!;
            var cfg = cfgCls.GetMethod("fromContext", ctxCls)?.Invoke(null, context);
            if (cfg == null)
            {
                Debug.WriteLine("[HuaweiASR] AGConnectServicesConfig.fromContext returned null");
                return;
            }
            var overlay = cfgCls.GetMethod("overlayWith", inCls);
            if (overlay == null)
            {
                Debug.WriteLine("[HuaweiASR] AGConnectServicesConfig.overlayWith(InputStream) not found");
                return;
            }
            using var jIn = new Java.IO.ByteArrayInputStream(bytes);
            overlay.Invoke(cfg, jIn);
            Debug.WriteLine("[HuaweiASR] AGC config overlaid from assets (app_id available)");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[HuaweiASR] AGC config overlay failed: {ex}");
        }
    }

    /// <summary>识别结果。Started=false 表示引擎未成功启动（可回退系统识别）。</summary>
    public sealed record Outcome(bool Started, string? Text, int ErrorCode, string? ErrorMessage)
    {
        public bool Succeeded => Started && !string.IsNullOrWhiteSpace(Text);
    }

    /// <summary>
    /// 云端 ASR 需要 api_key。本工程 AGC 自动读取链路未生效（真机日志 region / project_id 均为 null，
    /// 最终报 "please set your app apiKey"），故直接从 assets 配置取 client/api_key，
    /// 经 Java 反射调用 MLApplication.getInstance().setApiKey() 显式注入。
    /// ml-computer-commonutils-inner 以 Bind=false 引入、没有 C# 绑定，因此走反射；幂等，失败不影响主流程。
    /// </summary>
    private static void EnsureApiKey(Context context)
    {
        try
        {
            string apiKey;
            using (var stream = context.Assets!.Open("agconnect-services.json"))
            using (var reader = new StreamReader(stream))
            {
                using var doc = JsonDocument.Parse(reader.ReadToEnd());
                apiKey = doc.RootElement.GetProperty("client").GetProperty("api_key").GetString() ?? "";
            }
            if (string.IsNullOrEmpty(apiKey))
            {
                Debug.WriteLine("[HuaweiASR] client/api_key missing in assets config");
                return;
            }

            var cls = Java.Lang.Class.ForName("com.huawei.hms.mlsdk.common.MLApplication");
            if (cls == null)
            {
                Debug.WriteLine("[HuaweiASR] MLApplication class not found");
                return;
            }
            var instance = cls.GetMethod("getInstance")?.Invoke(null);
            var stringCls = Java.Lang.Class.ForName("java.lang.String");
            if (instance == null || stringCls == null)
            {
                Debug.WriteLine("[HuaweiASR] failed to resolve MLApplication instance");
                return;
            }
            cls.GetMethod("setApiKey", stringCls)?.Invoke(instance, new Java.Lang.String(apiKey));
            Debug.WriteLine("[HuaweiASR] api_key injected via MLApplication.setApiKey");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[HuaweiASR] api_key injection failed: {ex}");
        }
    }

    /// <summary>启动一次识别并等待最终结果；onPartial 收到内容时自动重置超时计时。</summary>
    public static async Task<Outcome> ListenAsync(
        Action<float>? onRms = null,
        Action<string>? onPartial = null,
        TimeSpan? timeout = null)
    {
        var context = Platform.CurrentActivity ?? global::Android.App.Application.Context;
        if (context == null)
            return new Outcome(false, null, -1, "no_context");

        var wait = timeout ?? TimeSpan.FromSeconds(30);
        var tcs = new TaskCompletionSource<Outcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(wait);

        var listener = new AsrListener(
            tcs,
            onRms: v => onRms?.Invoke(v),
            onPartial: s =>
            {
                // 已说出的内容说明识别正常进行，重置计时，避免长句被中途截断
                try { cts.CancelAfter(wait); } catch { }
                onPartial?.Invoke(s);
            });
        // 全程保持强引用，避免托管 peer 被 GC 后 Java 回调无法激活（闪退）
        _activeListener = listener;

        MLAsrRecognizer? recognizer = null;
        var started = false;

        // 华为识别器必须在主线程创建、启动与销毁
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                // 非 AGCP 工程先把 agconnect-services.json 灌进 AGC 配置，否则 client/app_id 读不到
                EnsureAgcConfig(context);
                // 云端能力要求显式注入 api_key，否则 getApiKey() 抛 NPE（"please set your app apiKey"）
                EnsureApiKey(context);
                recognizer = MLAsrRecognizer.CreateAsrRecognizer(context);
                if (recognizer == null)
                {
                    tcs.TrySetResult(new Outcome(false, null, -2, "create_null"));
                    return;
                }
                recognizer.SetAsrListener(listener);
                var intent = new Intent(ActionRecognizeSpeech);
                intent.PutExtra(ExtraLanguage, "zh-CN");
                // 不设 FEATURE 时华为默认 FEATURE_WORDFLUX（结果只走 OnRecognizingResults），
                // 而本封装仅从 OnResults 取最终结果 → 显式指定 ALLINONE，让识别完成后回调 OnResults。
                intent.PutExtra(ExtraFeature, FeatureAllInOne);
                recognizer.StartRecognizing(intent);
                started = true;
                Debug.WriteLine("[HuaweiASR] StartRecognizing issued");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[HuaweiASR] init failed: {ex}");
                tcs.TrySetResult(new Outcome(false, null, -2, ex.Message));
            }
        });

        var finished = await Task.WhenAny(tcs.Task, Task.Delay(Timeout.Infinite, cts.Token));

        Outcome outcome;
        if (finished == tcs.Task)
        {
            outcome = await tcs.Task;
        }
        else
        {
            Debug.WriteLine("[HuaweiASR] timeout");
            outcome = new Outcome(started, null, -3, "timeout");
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try { recognizer?.Destroy(); } catch { }
            listener.Dispose();
            if (ReferenceEquals(_activeListener, listener))
                _activeListener = null;
        });

        return outcome;
    }

    private sealed class AsrListener : Java.Lang.Object, IMLAsrListener
    {
        private readonly TaskCompletionSource<Outcome>? _tcs;
        private readonly Action<float>? _onRms;
        private readonly Action<string>? _onPartial;

        public AsrListener(TaskCompletionSource<Outcome> tcs, Action<float>? onRms, Action<string>? onPartial)
        {
            _tcs = tcs;
            _onRms = onRms;
            _onPartial = onPartial;
        }

        /// <summary>
        /// 供 Java 侧通过 native handle 重新激活托管 peer 时使用；缺少此构造函数会在回调时抛
        /// NotSupportedException（"Unable to activate instance"）导致闪退。
        /// 由该构造函数激活出的实例不含业务字段，故下方回调对 _tcs 做空值防御。
        /// </summary>
        public AsrListener(IntPtr handle, JniHandleOwnership transfer) : base(handle, transfer) { }

        public void OnResults(Bundle? results)
        {
            var text = results?.GetString(ResultsRecognized);
            Debug.WriteLine($"[HuaweiASR] OnResults: {text}");
            _tcs?.TrySetResult(new Outcome(true, text, 0, null));
        }

        public void OnError(int error, string? errorMessage)
        {
            Debug.WriteLine($"[HuaweiASR] OnError {error}: {errorMessage}");
            _tcs?.TrySetResult(new Outcome(true, null, error, errorMessage));
        }

        public void OnState(int state, Bundle? @params) =>
            Debug.WriteLine($"[HuaweiASR] OnState: {state}");

        public void OnVoiceDataReceived(byte[]? data, float energy, Bundle? @params)
        {
            // 华为给的 energy 量级约 0~100，归一化到 0~1 供界面缩放使用
            _onRms?.Invoke(Math.Clamp(energy / 100f, 0f, 1f));
        }

        public void OnRecognizingResults(Bundle? partialResults)
        {
            var text = partialResults?.GetString(ResultsRecognizing);
            if (!string.IsNullOrEmpty(text))
            {
                Debug.WriteLine($"[HuaweiASR] OnRecognizingResults: {text}");
                _onPartial?.Invoke(text!);
            }
        }

        public void OnStartListening() => Debug.WriteLine("[HuaweiASR] OnStartListening");

        public void OnStartingOfSpeech() => Debug.WriteLine("[HuaweiASR] OnStartingOfSpeech");
    }
}
#endif
