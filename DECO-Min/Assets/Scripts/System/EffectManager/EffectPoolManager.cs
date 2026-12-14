using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class EffectPoolManager : MonoBehaviour
{
    public static EffectPoolManager Instance { get; private set; }

    [Serializable]
    private sealed class EffectPoolEntry
    {
        public string key;
        public ParticleSystem prefab;

        [Min(1)]
        public int maxCount = 8;
    }

    [SerializeField]
    private List<EffectPoolEntry> effects = new List<EffectPoolEntry>();

    private readonly Dictionary<string, EffectPool> pools =
        new Dictionary<string, EffectPool>(StringComparer.Ordinal);

    private sealed class EffectPool
    {
        public readonly ParticleSystem Prefab;
        public readonly int MaxCount;

        public readonly Stack<ParticleSystem> Available =
            new Stack<ParticleSystem>();

        public readonly List<PlayingEffect> Playing =
            new List<PlayingEffect>();

        public EffectPool(ParticleSystem prefab, int maxCount)
        {
            Prefab = prefab;
            MaxCount = maxCount;
        }
    }

    private struct PlayingEffect
    {
        public ParticleSystem Instance;
        public int StartedFrame;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        foreach (EffectPoolEntry entry in effects)
        {
            if (entry == null ||
                string.IsNullOrWhiteSpace(entry.key) ||
                entry.prefab == null ||
                entry.maxCount < 1)
            {
                Debug.LogError("エフェクトのキー、Prefab、最大数を確認してください。", this);
                continue;
            }

            if (pools.ContainsKey(entry.key))
            {
                Debug.LogError($"エフェクトのキーが重複しています: {entry.key}", this);
                continue;
            }

            pools.Add(entry.key, new EffectPool(entry.prefab, entry.maxCount));
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public ParticleSystem Play(string key, Vector3 position, Quaternion rotation)
    {
        if (string.IsNullOrEmpty(key) || !pools.TryGetValue(key, out EffectPool pool))
        {
            Debug.LogWarning($"エフェクトのキーが登録されていません: {key}", this);
            return null;
        }

        // 同じフレーム内でも、すでに再生が終わった個体は再利用する。
        RecycleFinishedEffects(pool);

        ParticleSystem instance = null;
        while (instance == null && pool.Available.Count > 0)
        {
            instance = pool.Available.Pop();
        }

        if (instance == null)
        {
            if (pool.Playing.Count >= pool.MaxCount)
            {
                return null;
            }

            instance = Instantiate(pool.Prefab, position, rotation, transform);
        }

        instance.transform.SetPositionAndRotation(position, rotation);
        instance.gameObject.SetActive(true);
        instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        instance.Play(true);

        pool.Playing.Add(new PlayingEffect
        {
            Instance = instance,
            StartedFrame = Time.frameCount
        });

        return instance;
    }

    private void LateUpdate()
    {
        foreach (EffectPool pool in pools.Values)
        {
            RecycleFinishedEffects(pool);
        }
    }

    private static void RecycleFinishedEffects(EffectPool pool)
    {
        for (int i = pool.Playing.Count - 1; i >= 0; i--)
        {
            PlayingEffect effect = pool.Playing[i];
            ParticleSystem instance = effect.Instance;

            if (instance == null)
            {
                pool.Playing.RemoveAt(i);
                continue;
            }

            // 再生直後は、まだ粒子が生成されていないことがある。
            if (effect.StartedFrame == Time.frameCount || instance.IsAlive(true))
            {
                continue;
            }

            pool.Playing.RemoveAt(i);
            instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            instance.gameObject.SetActive(false);
            pool.Available.Push(instance);
        }
    }
}