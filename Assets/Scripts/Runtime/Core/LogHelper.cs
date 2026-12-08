using System;

/// <summary>
/// 条件编译日志包装类。
/// — UNITY_EDITOR / DEVELOPMENT_BUILD 下：完整 UnityEngine.Debug.Log 输出
/// — Release 包下：Debug / Warn 被 [Conditional] 裁剪（零 GC Alloc、零字符串分配），
///                 Error / Exception 仍走 Analytics 静态方法上报（生产错误可追踪）
/// 用法：LogHelper.Debug("msg") / LogHelper.Warn("msg") / LogHelper.Error("msg") / LogHelper.Exception(e)
/// </summary>
public static class LogHelper
{
    // ════════════════════════════════════════════════════════════════
    // Info / Warning — Editor + DevBuild 输出，Release 裁剪
    // ════════════════════════════════════════════════════════════════

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    public static void Debug(object msg) => UnityEngine.Debug.Log(msg);

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    public static void Debug(string fmt, params object[] args) => UnityEngine.Debug.Log(string.Format(fmt, args));

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    public static void Warn(object msg) => UnityEngine.Debug.LogWarning(msg);

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    public static void Warn(string fmt, params object[] args) => UnityEngine.Debug.LogWarning(string.Format(fmt, args));

    // ════════════════════════════════════════════════════════════════
    // Error — Release 仍输出（Analytics 上报）
    // ════════════════════════════════════════════════════════════════

    /// <summary>生产错误上报：Editor/DevBuild 下同时 Debug.LogError + Analytics。Release 包只走 Analytics。</summary>
    public static void Error(object msg)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        UnityEngine.Debug.LogError(msg);
#endif
        try { Analytics.Error(msg?.ToString() ?? "null"); } catch { }
    }

    public static void Error(string fmt, params object[] args)
    {
        var msg = string.Format(fmt, args);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        UnityEngine.Debug.LogError(msg);
#endif
        try { Analytics.Error(msg); } catch { }
    }

    // ════════════════════════════════════════════════════════════════
    // Exception — 未捕获异常上报
    // ════════════════════════════════════════════════════════════════

    public static void Exception(Exception e, string context = null)
    {
        if (e == null) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        UnityEngine.Debug.LogError($"[LogHelper] {context ?? "Unhandled"}: {e}");
#endif
        try { Analytics.Exception(e); } catch { }
    }
}
