using UnityEngine;
using System.Collections.Generic;

public class FormManager : SingletonBase<FormManager>
{
    private int currentFormIndex;
    private float switchCooldown;
    public const int MAX_FORMS = 3;
    public const int PRIMARY_FORM_SLOT = 0;

    protected override void Awake()
    {
        base.Awake();
    }

    public void SwitchForm(int index)
    {
        var forms = GameManager.Instance.Player.ownedForms;
        if (index < 0 || index >= forms.Count || switchCooldown > 0f)
        {
            return;
        }

        currentFormIndex = index;
        switchCooldown = 3f;
        EventBus.Emit(EventTypes.FormSwitched, forms[index]);
    }

    public bool TryAddForm(string newFormId)
    {
        var player = GameManager.Instance.Player;
        
        if (player.ownedForms.Contains(newFormId))
        {
            return false;
        }

        if (player.ownedForms.Count < MAX_FORMS)
        {
            player.ownedForms.Add(newFormId);
            player.currentFormId = newFormId;
            EventBus.Emit(EventTypes.FormAdded, newFormId);

            return true;
        }
        else
        {
            // ★ 合并弹窗: 槽满统一走 CompleteGameSystem 的 ShowingFormReplace 大弹窗
            // (原 FormSlotFull 事件 → 独立小弹窗已废弃)
            CompleteGameSystem.Instance?.RequestFormReplace(newFormId);

            return false;
        }
    }

    public bool CanReplaceSlot(int slotIndex)
    {
        if (slotIndex == PRIMARY_FORM_SLOT)
            return false;
        
        var player = GameManager.Instance.Player;
        return slotIndex > 0 && slotIndex < player.ownedForms.Count;
    }

    public bool ReplaceForm(int slotIndex, string newFormId)
    {
        var player = GameManager.Instance.Player;

        if (slotIndex == PRIMARY_FORM_SLOT)
        {

            return false;
        }

        if (slotIndex < 0 || slotIndex >= player.ownedForms.Count)
        {
            return false;
        }

        string oldFormId = player.ownedForms[slotIndex];
        
        player.ownedForms[slotIndex] = newFormId;
        player.currentFormId = newFormId;

        EventBus.Emit(EventTypes.FormReplaced, oldFormId);
        EventBus.Emit(EventTypes.FormSwitched, newFormId);

        // ★ 清理旧形态残留数据 —— 否则下一局会带幽灵形态恢复
        if (player.formHpMap != null) player.formHpMap.Remove(oldFormId);
        if (player.formMaxHpMap != null) player.formMaxHpMap.Remove(oldFormId);
        // 注意: deadForms 是 List<bool> (按槽位存死亡标记, 不是形态 ID 列表), 由 Initialize 重建, 这里不清理

        // ★ 通知共鸣系统器官换了 —— 签名一致 (oldId, newId)
        FormResonanceSystem.Instance?.OnFormSwitch(oldFormId, newFormId);
        // ★ 重新应用器官 stats 到 player —— 这是 BioAssemblySystem 唯一的"重算"入口
        BioAssemblySystem.Instance?.ApplyStatsToPlayer();

        return true;
    }

    public List<string> GetAvailableSlotsForReplacement()
    {
        var slots = new List<string>();
        var player = GameManager.Instance.Player;
        
        for (int i = 0; i < player.ownedForms.Count; i++)
        {
            if (i != PRIMARY_FORM_SLOT)
            {
                slots.Add(player.ownedForms[i]);
            }
        }
        
        return slots;
    }

    public int GetFormCount()
    {
        return GameManager.Instance.Player.ownedForms.Count;
    }

    public bool HasEmptySlot()
    {
        return GameManager.Instance.Player.ownedForms.Count < MAX_FORMS;
    }

    public string GetFormAtSlot(int index)
    {
        var forms = GameManager.Instance.Player.ownedForms;
        if (index >= 0 && index < forms.Count)
        {
            return forms[index];
        }
        return null;
    }

    void Update()
    {
        if (switchCooldown > 0f)
        {
            switchCooldown -= Time.deltaTime;
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
    }
}