using UnityEngine;

public sealed class CrabBossDefeatAnimationEvents : MonoBehaviour
{
    private CrabBoss2_0 boss;

    internal void Initialize(CrabBoss2_0 owner)
    {
        boss = owner;
    }

    public void OnDefeatFallFinished()
    {
        if (boss != null)
        {
            boss.OnDefeatFallFinished();
        }
    }
}
