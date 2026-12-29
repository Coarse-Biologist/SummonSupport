using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Owns every pooled effect, the pooled impact lights and the pooled copies of the abilities' own on-hit prefabs.
/// One hidden object (DontDestroyOnLoad) with a single LateUpdate that moves following effects and recycles finished
/// ones, so no effect runs its own Update and nothing is Instantiated or Destroyed per hit once the pools are warm.
/// </summary>
[DefaultExecutionOrder(1000)]
public class AbilityVfxRunner : MonoBehaviour
{
    static AbilityVfxRunner instance;

    public static AbilityVfxRunner Instance
    {
        get
        {
            if (instance != null) return instance;
            if (!Application.isPlaying) return null;
            GameObject go = new("[AbilityVFX]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AbilityVfxRunner>();
            return instance;
        }
    }

    readonly Dictionary<VfxKind, Stack<VfxInstance>> free = new();
    readonly Dictionary<VfxKind, List<VfxInstance>> live = new();
    readonly List<VfxInstance> active = new();

    class LightSlot
    {
        public Light Light;
        public float StartedAt;
        public float Duration;
        public float Peak;
    }
    readonly List<LightSlot> lights = new();

    class LegacySlot
    {
        public GameObject Prefab;
        public GameObject Instance;
        public ParticleSystem[] Systems;
        public float[] BaseSpeeds;      // each system's simulation speed on the prefab
        public Transform Follow;
        public bool Attached;           // moves and turns with Follow as if parented to it; otherwise only moves
        public Vector3 Offset;          // from Follow: in world space, or in Follow's own space when attached
        public Quaternion LocalRotation;
        public float ExpiresAt;
    }
    readonly Dictionary<GameObject, bool> poolablePrefabs = new();
    readonly Dictionary<GameObject, Stack<LegacySlot>> legacyFree = new();
    readonly List<LegacySlot> legacyActive = new();
    const int MaxLegacyPerPrefab = 16;

    public int ActiveCount => active.Count + legacyActive.Count;

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ---------------------------------------------------------------- kit effects

    /// <param name="endless">A following effect lives until what it follows is gone; if false, only as long as any other.</param>
    public VfxInstance Play(VfxKind kind, Vector3 position, Quaternion rotation, ElementPalette palette, float scale,
        Transform follow = null, float linger = -1f, bool endless = true, Vector3 followOffset = default)
    {
        VfxInstance fx = Get(kind);
        if (fx == null) return null;

        Transform root = fx.Root.transform;
        root.SetPositionAndRotation(position, rotation);
        root.localScale = Vector3.one * Mathf.Max(0.05f, scale);

        for (int i = 0; i < fx.Systems.Length; i++)
        {
            ParticleSystem ps = fx.Systems[i];
            var main = ps.main;
            main.startColor = ToneColor(fx.Tones[i], palette);

            // Glow goes through shared material variants (one per glow level), not property blocks, so particle
            // systems of the same element keep batching together.
            if (fx.Glows[i])
                fx.Renderers[i].sharedMaterial = VfxTemplates.GlowVariant(fx.BaseMaterials[i], GlowToIntensity(palette.Glow));
        }

        fx.Root.SetActive(true);
        for (int i = 0; i < fx.Systems.Length; i++)
        {
            fx.Systems[i].Clear(false);
            fx.Systems[i].Play(false);
        }

        fx.Active = true;
        fx.Stopped = false;
        fx.Follow = follow;
        fx.FollowOffset = followOffset;
        fx.StartedAt = Time.time;
        fx.Linger = linger > 0f ? linger : fx.BaseLifetime;
        // Following effects (trails) live until their target goes away; the rest expire on their own.
        fx.ExpiresAt = follow != null && endless ? float.MaxValue : Time.time + fx.BaseLifetime;
        active.Add(fx);
        return fx;
    }

    /// <summary>Palette glow (0.5-6) to shader HDR intensity. Kept low so colours survive Bloom and tonemapping.</summary>
    static float GlowToIntensity(float glow) => 1.1f + glow * 0.28f;

    static ParticleSystem.MinMaxGradient ToneColor(VfxTone tone, ElementPalette palette)
    {
        switch (tone)
        {
            case VfxTone.Dark: return new ParticleSystem.MinMaxGradient(palette.Dark);
            case VfxTone.Light: return new ParticleSystem.MinMaxGradient(palette.Light);
            case VfxTone.Accent: return new ParticleSystem.MinMaxGradient(palette.Accent);
            case VfxTone.MidAccent: return new ParticleSystem.MinMaxGradient(palette.Mid, palette.Accent);
            default: return new ParticleSystem.MinMaxGradient(palette.Mid);
        }
    }

    VfxInstance Get(VfxKind kind)
    {
        if (!free.TryGetValue(kind, out Stack<VfxInstance> stack)) free[kind] = stack = new Stack<VfxInstance>();
        if (!live.TryGetValue(kind, out List<VfxInstance> liveList)) live[kind] = liveList = new List<VfxInstance>();

        while (stack.Count > 0)
        {
            VfxInstance pooled = stack.Pop();
            if (pooled.Root == null) continue;
            return pooled;
        }

        int cap = AbilityVfx.Settings != null ? AbilityVfx.Settings.MaxInstancesPerKind : 32;
        if (liveList.Count >= cap)
        {
            // Out of budget: recycle the oldest live instance of this kind instead of growing.
            VfxInstance oldest = null;
            foreach (VfxInstance fx in liveList)
                if (fx.Active && (oldest == null || fx.StartedAt < oldest.StartedAt)) oldest = fx;
            if (oldest != null)
            {
                Release(oldest, returnToPool: false);
                return oldest;
            }
        }

        VfxInstance built = VfxTemplates.Build(kind, transform);
        if (built != null) liveList.Add(built);
        return built;
    }

    void Release(VfxInstance fx, bool returnToPool = true)
    {
        fx.Active = false;
        fx.Follow = null;
        active.Remove(fx);
        if (fx.Root == null) return;
        for (int i = 0; i < fx.Systems.Length; i++) fx.Systems[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        fx.Root.SetActive(false);
        fx.Root.transform.SetParent(transform, false);
        if (returnToPool) free[fx.Kind].Push(fx);
    }

    /// <summary>
    /// Effects following <paramref name="target"/> stop emitting and fade out, as when it is destroyed. Pooled objects
    /// (projectiles) call this when they are put away, so a reused one never carries its last trail.
    /// </summary>
    public void Unfollow(Transform target)
    {
        float now = Time.time;
        foreach (VfxInstance fx in active)
            if (fx.Follow == target && !fx.Stopped) StopFollowing(fx, now);
    }

    void StopFollowing(VfxInstance fx, float now)
    {
        fx.Stopped = true;
        fx.Follow = null;
        for (int s = 0; s < fx.Systems.Length; s++) fx.Systems[s].Stop(false, ParticleSystemStopBehavior.StopEmitting);
        fx.ExpiresAt = now + fx.Linger;
    }

    // ---------------------------------------------------------------- impact lights

    public void FlashLight(Vector3 position, Color color, float range, float peak, float duration)
    {
        AbilityVfxSettings settings = AbilityVfx.Settings;
        int max = settings != null ? settings.MaxImpactLights : 4;
        if (max <= 0) return;

        LightSlot slot = null;
        foreach (LightSlot s in lights)
            if (!s.Light.enabled) { slot = s; break; }
        if (slot == null)
        {
            if (lights.Count < max)
            {
                GameObject go = new("ImpactLight");
                go.transform.SetParent(transform, false);
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.Auto;
                light.enabled = false;
                slot = new LightSlot { Light = light };
                lights.Add(slot);
            }
            else
            {
                // All lights busy: reuse the one that started first.
                slot = lights[0];
                foreach (LightSlot s in lights) if (s.StartedAt < slot.StartedAt) slot = s;
            }
        }

        slot.Light.transform.position = position;
        slot.Light.color = color;
        slot.Light.range = range;
        slot.Light.intensity = peak;
        slot.Light.enabled = true;
        slot.StartedAt = Time.time;
        slot.Duration = duration;
        slot.Peak = peak;
    }

    // ---------------------------------------------------------------- the abilities' own on-hit prefabs

    /// <summary>
    /// Plays an existing on-hit prefab. Prefabs made only of particle systems are pooled; anything with scripts is
    /// Instantiated and Destroyed as before, since its scripts may expect a fresh object.
    /// </summary>
    /// <param name="attach">Move and turn with <paramref name="follow"/> as if parented to it, instead of only moving with it.</param>
    /// <param name="speed">Multiplies the prefab's particle simulation speed.</param>
    public void PlayLegacy(GameObject prefab, Vector3 position, Quaternion rotation, Transform follow, float lifetime,
        bool attach = false, float speed = 1f)
    {
        if (prefab == null) return;
        if (!IsPoolable(prefab))
        {
            GameObject spawned = follow != null ? Instantiate(prefab, position, rotation, follow) : Instantiate(prefab, position, rotation);
            if (speed != 1f)
                foreach (ParticleSystem ps in spawned.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var spawnedMain = ps.main;
                    spawnedMain.simulationSpeed *= speed;
                }
            Destroy(spawned, lifetime);
            return;
        }

        if (!legacyFree.TryGetValue(prefab, out Stack<LegacySlot> stack)) legacyFree[prefab] = stack = new Stack<LegacySlot>();
        LegacySlot slot = null;
        while (stack.Count > 0 && slot == null)
        {
            slot = stack.Pop();
            if (slot.Instance == null) slot = null;
        }
        if (slot == null)
        {
            int liveOfPrefab = 0;
            foreach (LegacySlot s in legacyActive) if (s.Prefab == prefab) liveOfPrefab++;
            if (liveOfPrefab >= MaxLegacyPerPrefab)
            {
                slot = legacyActive.Find(s => s.Prefab == prefab);
                legacyActive.Remove(slot);
            }
            else
            {
                GameObject go = Instantiate(prefab, transform);
                go.SetActive(false);
                slot = new LegacySlot { Prefab = prefab, Instance = go, Systems = go.GetComponentsInChildren<ParticleSystem>(true) };
                slot.BaseSpeeds = new float[slot.Systems.Length];
                for (int i = 0; i < slot.Systems.Length; i++) slot.BaseSpeeds[i] = slot.Systems[i].main.simulationSpeed;
            }
        }

        slot.Instance.transform.SetPositionAndRotation(position, rotation);
        slot.Follow = follow;
        slot.Attached = attach && follow != null;
        if (slot.Attached)
        {
            slot.Offset = follow.InverseTransformVector(position - follow.position);
            slot.LocalRotation = Quaternion.Inverse(follow.rotation) * rotation;
        }
        else slot.Offset = follow != null ? position - follow.position : Vector3.zero;
        slot.ExpiresAt = Time.time + lifetime;
        slot.Instance.SetActive(true);
        for (int i = 0; i < slot.Systems.Length; i++)
        {
            ParticleSystem ps = slot.Systems[i];
            var main = ps.main;
            main.simulationSpeed = slot.BaseSpeeds[i] * speed;
            ps.Clear(false);
            ps.Play(false);
        }
        legacyActive.Add(slot);
    }

    bool IsPoolable(GameObject prefab)
    {
        if (poolablePrefabs.TryGetValue(prefab, out bool poolable)) return poolable;
        poolable = prefab.GetComponentInChildren<ParticleSystem>(true) != null
                   && prefab.GetComponentsInChildren<MonoBehaviour>(true).Length == 0
                   && prefab.GetComponentInChildren<Collider>(true) == null;
        poolablePrefabs[prefab] = poolable;
        return poolable;
    }

    // ---------------------------------------------------------------- per frame

    void LateUpdate()
    {
        float now = Time.time;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            VfxInstance fx = active[i];
            if (fx.Root == null)
            {
                active.RemoveAt(i);
                continue;
            }
            if (fx.Follow != null && fx.Follow.gameObject.activeInHierarchy)
            {
                fx.Root.transform.position = fx.Follow.position + fx.FollowOffset;
            }
            else if (fx.ExpiresAt == float.MaxValue && !fx.Stopped)
            {
                // The projectile is gone: stop emitting and let the trail finish on its own.
                StopFollowing(fx, now);
            }
            if (now >= fx.ExpiresAt) Release(fx);
        }

        for (int i = legacyActive.Count - 1; i >= 0; i--)
        {
            LegacySlot slot = legacyActive[i];
            if (slot.Instance == null)
            {
                legacyActive.RemoveAt(i);
                continue;
            }
            if (slot.Follow != null)
            {
                if (slot.Attached)
                    slot.Instance.transform.SetPositionAndRotation(slot.Follow.position + slot.Follow.TransformVector(slot.Offset), slot.Follow.rotation * slot.LocalRotation);
                else slot.Instance.transform.position = slot.Follow.position + slot.Offset;
            }
            if (now >= slot.ExpiresAt)
            {
                slot.Instance.SetActive(false);
                legacyActive.RemoveAt(i);
                legacyFree[slot.Prefab].Push(slot);
            }
        }

        foreach (LightSlot slot in lights)
        {
            if (!slot.Light.enabled) continue;
            float t = (now - slot.StartedAt) / Mathf.Max(0.01f, slot.Duration);
            if (t >= 1f)
            {
                slot.Light.enabled = false;
                continue;
            }
            // Pixel-art friendly: hold, then drop in two hard steps instead of a smooth falloff.
            slot.Light.intensity = slot.Peak * (t < 0.4f ? 1f : t < 0.75f ? 0.5f : 0.2f);
        }
    }
}
