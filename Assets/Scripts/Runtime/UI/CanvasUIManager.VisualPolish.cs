using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 精品化视觉精修 helpers — 卡片投影 / 顶部受光 / 渐变面板
/// 目标: 用 SoftShadowSprite / PanelSprite 基元把"平涂+硬描边"升级为
/// 精品手游的"羽化投影 + 顶部受光 + 渐变立体"质感。
/// </summary>
public partial class CanvasUIManager
{
    /// <summary>
    /// 给卡片加柔和 drop shadow — 投影 Image 作为兄弟节点插到卡片渲染层级之下.
    /// ★ 关键: UGUI 中 child 永远画在 parent 之上, 投影不能做 child (会盖住卡片内部),
    ///   必须以同级兄弟插到卡片前面, 中心被卡片本体遮住, 只露出外扩 14px 的羽化边缘.
    /// ⚠️ 卡片父容器若是 LayoutGroup 请勿使用 (插入 sibling 会打乱布局).
    /// </summary>
    Image AddCardShadow(GameObject card, float alpha = 0.42f, float offsetY = -4f, float expand = 14f)
    {
        if (card == null || SoftShadowSprite == null) return null;
        var rt = card.GetComponent<RectTransform>();
        if (rt == null || card.transform.parent == null) return null;

        var shadowGo = new GameObject(card.name + "_Shadow", typeof(RectTransform), typeof(Image));
        shadowGo.transform.SetParent(card.transform.parent, false);
        shadowGo.transform.SetSiblingIndex(card.transform.GetSiblingIndex());   // 紧贴卡片之下

        var sRT = shadowGo.GetComponent<RectTransform>();
        sRT.anchorMin = rt.anchorMin;
        sRT.anchorMax = rt.anchorMax;
        sRT.pivot = rt.pivot;
        if (rt.anchorMin != rt.anchorMax)
        {
            // stretch 锚点: offset 向外扩 + 下移
            sRT.offsetMin = rt.offsetMin + new Vector2(-expand, -expand + offsetY);
            sRT.offsetMax = rt.offsetMax + new Vector2(expand, expand + offsetY);
        }
        else
        {
            // 点锚: 外扩尺寸 + 平移
            sRT.sizeDelta = rt.sizeDelta + new Vector2(expand * 2f, expand * 2f);
            sRT.anchoredPosition = rt.anchoredPosition + new Vector2(0f, offsetY);
        }

        var img = shadowGo.GetComponent<Image>();
        img.sprite = SoftShadowSprite;
        img.type = Image.Type.Sliced;
        img.color = new Color(0f, 0f, 0f, alpha);
        img.raycastTarget = false;

        // ★ 生命周期镜像: 卡片单独 SetActive/销毁时, 兄弟投影节点同步隐藏/销毁
        var mirror = card.AddComponent<SiblingShadowMirror>();
        mirror.Shadow = shadowGo;
        return img;
    }

    /// <summary>
    /// 卡片顶部受光 — 顶部 2px 白色→透明渐变高光条, 模拟顶部打光.
    /// 渲染在卡片最上层 (SetAsLastSibling), raycast 关闭不挡交互.
    /// </summary>
    Image AddTopSheen(GameObject card, float alpha = 0.10f)
    {
        if (card == null) return null;
        var rt = card.GetComponent<RectTransform>();
        if (rt == null) return null;

        var sheenGo = new GameObject("TopSheen", typeof(RectTransform), typeof(Image));
        sheenGo.transform.SetParent(card.transform, false);
        sheenGo.transform.SetAsLastSibling();

        var sRT = sheenGo.GetComponent<RectTransform>();
        sRT.anchorMin = new Vector2(0.04f, 1f);
        sRT.anchorMax = new Vector2(0.96f, 1f);
        sRT.pivot = new Vector2(0.5f, 1f);
        sRT.sizeDelta = new Vector2(0f, 2.5f);
        sRT.anchoredPosition = new Vector2(0f, -2f);

        var img = sheenGo.GetComponent<Image>();
        img.sprite = WhiteSprite;
        img.color = new Color(1f, 1f, 1f, alpha);
        img.raycastTarget = false;
        return img;
    }

    /// <summary>
    /// 把纯色 Image 升级为渐变卡片底 — 换 PanelSprite (垂直亮度渐变),
    /// 保持原色相, 顶部自然提亮产生立体感. 仅对纯色底生效, 有 sprite 的跳过.
    /// </summary>
    void ApplyGradientPanel(Image img)
    {
        if (img == null || PanelSprite == null) return;
        if (img.sprite != null && img.sprite != RoundedSprite) return;   // 已有自定义 sprite 不覆盖
        img.sprite = PanelSprite;
        img.type = Image.Type.Sliced;
    }
}

/// <summary>
/// 兄弟投影节点的生命周期镜像 — 挂在卡片本体上.
/// 卡片 SetActive(false)/销毁时, 同步隐藏/销毁旁边的投影节点, 避免投影残留悬浮.
/// </summary>
class SiblingShadowMirror : MonoBehaviour
{
    public GameObject Shadow;

    void OnEnable()
    {
        if (Shadow != null) Shadow.SetActive(true);
    }

    void OnDisable()
    {
        if (Shadow != null) Shadow.SetActive(false);
    }

    void OnDestroy()
    {
        if (Shadow != null) Destroy(Shadow);
    }
}
