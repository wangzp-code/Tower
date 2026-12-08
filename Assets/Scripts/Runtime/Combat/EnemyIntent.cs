using UnityEngine;

// IntentType 枚举统一定义在 MonsterIntentSystem.cs 中，此处直接引用

public class EnemyIntent : MonoBehaviour
{
    public IntentType currentIntent;
    public int intentValue;

    public void UpdateIntent()
    {
    }

    public void SetIntent(IntentType intent, int value)
    {
        currentIntent = intent;
        intentValue = value;
    }
}
