using UnityEngine;

/// <summary>
/// Android 原生分享助手 — 零第三方插件依赖, 纯 Unity 标准 JNI API.
/// 修复: 旧实现反射调用不存在的 com.parasite.tower.ShareBridge → 真机点分享无任何反应.
/// 现方案: MediaStore 注册图片拿 content:// URI → ACTION_SEND 拉起系统分享面板.
/// </summary>
public static class NativeShareHelper
{
#if UNITY_ANDROID && !UNITY_EDITOR
    /// <summary>
    /// 分享图片+文本. imagePath 必须是已落盘的 PNG 路径.
    /// 返回 true = 系统分享面板已拉起.
    /// </summary>
    public static bool ShareImageWithText(string imagePath, string text)
    {
        try
        {
            using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = up.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (activity == null) return false;

                // Android 7+ 禁止跨 app 传 file:// — 必须经 MediaStore 换 content:// URI
                string uriStr;
                using (var cr = activity.Call<AndroidJavaObject>("getContentResolver"))
                using (var media = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
                {
                    uriStr = media.CallStatic<string>("insertImage",
                        cr, imagePath, "flesh_tower_poster", "血肉拼装塔分享海报");
                }
                if (string.IsNullOrEmpty(uriStr))
                {
                    LogHelper.Warn("[NativeShare] insertImage returned null");
                    return false;
                }

                using (var uri = new AndroidJavaClass("android.net.Uri").CallStatic<AndroidJavaObject>("parse", uriStr))
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                {
                    intent.Call<AndroidJavaObject>("setAction", "android.intent.action.SEND");
                    intent.Call<AndroidJavaObject>("setType", "image/png");
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.STREAM", uri);
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text);
                    // FLAG_GRANT_READ_URI_PERMISSION — 目标 app 读取 content URI 必需
                    intent.Call<AndroidJavaObject>("addFlags", 0x10000000);
                    using (var chooser = new AndroidJavaClass("android.content.Intent")
                        .CallStatic<AndroidJavaObject>("createChooser", intent, "分享海报"))
                    {
                        activity.Call<AndroidJavaObject>("startActivity", chooser);
                    }
                }
                return true;
            }
        }
        catch (System.Exception ex)
        {
            LogHelper.Warn($"[NativeShare] image share failed: {ex.Message}");
            return false;
        }
    }

    /// <summary>纯文本分享 (图片分享失败时的兜底)</summary>
    public static bool ShareText(string text)
    {
        try
        {
            using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = up.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (activity == null) return false;
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                {
                    intent.Call<AndroidJavaObject>("setAction", "android.intent.action.SEND");
                    intent.Call<AndroidJavaObject>("setType", "text/plain");
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text);
                    using (var chooser = new AndroidJavaClass("android.content.Intent")
                        .CallStatic<AndroidJavaObject>("createChooser", intent, "分享"))
                    {
                        activity.Call<AndroidJavaObject>("startActivity", chooser);
                    }
                }
                return true;
            }
        }
        catch (System.Exception ex)
        {
            LogHelper.Warn($"[NativeShare] text share failed: {ex.Message}");
            return false;
        }
    }
#else
    public static bool ShareImageWithText(string imagePath, string text) => false;
    public static bool ShareText(string text) => false;
#endif
}
