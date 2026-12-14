using System.Collections.Generic;
using UnityEngine;

public sealed class EffectPool : MonoBehaviour
{
    [SerializeField, Min(0)]
    private int maxCachedPerPrefab = 16;

    private readonly Dictionary<ParticleSystem, Stack<ParticleSystem>> available =
        new Dictionary<ParticleSystem, Stack<ParticleSystem>>();

    private readonly List<ActiveEffect> activeEffects = new List<ActiveEffect>();

    private struct ActiveEffect
    {
        public ParticleSystem Prefab;
        public ParticleSystem Instance;
        public int StartedFrame;
    }

    public ParticleSystem Play(
        ParticleSystem prefab,
        Vector3 position,
        Quaternion rotation)
    {
        if (prefab == null)
        {
            Debug.LogWarning("エフェクトの Prefab が設定されていません。", this);
            return null;
        }

        if (!available.TryGetValue(prefab, out var pool))
        {
            pool = new Stack<ParticleSystem>();
            available.Add(prefab, pool);
        }

        ParticleSystem instance = null;
        while (pool.Count > 0 && instance == null)
        {
            instance = pool.Pop();
        }

        if (instance == null)
        {
            instance = Instantiate(prefab, position, rotation, transform);
        }

        instance.transform.SetPositionAndRotation(position, rotation);
        instance.gameObject.SetActive(true);
        instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        instance.Play(true);

        activeEffects.Add(new ActiveEffect
        {
            Prefab = prefab,
            Instance = instance,
            StartedFrame = Time.frameCount
        });

        return instance;
    }

    private void LateUpdate()
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            ActiveEffect effect = activeEffects[i];

            if (effect.Instance == null)
            {
                activeEffects.RemoveAt(i);
                continue;
            }

            // 再生を開始したフレームでは回収しない。
            if (effect.StartedFrame == Time.frameCount || effect.Instance.IsAlive(true))
            {
                continue;
            }

            activeEffects.RemoveAt(i);
            ReturnToPool(effect);
        }
    }

    private void ReturnToPool(ActiveEffect effect)
    {
        effect.Instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        effect.Instance.gameObject.SetActive(false);

        if (effect.Prefab != null &&
            available.TryGetValue(effect.Prefab, out var pool) &&
            pool.Count < maxCachedPerPrefab)
        {
            pool.Push(effect.Instance);
        }
        else
        {
            Destroy(effect.Instance.gameObject);
        }
    }
}