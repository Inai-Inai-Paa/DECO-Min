using UnityEngine;

public class PanelAnimationEvent : MonoBehaviour
{
    // 中継用のスクリプト
    public void CallPanelAnimation()
    {
        MissionOrderSystem.Instance.PlayTitleEffect();
    }
}
