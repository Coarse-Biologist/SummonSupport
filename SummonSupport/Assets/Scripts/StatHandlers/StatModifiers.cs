using System;
using System.Collections.Generic;

/// <summary>Which group of stats a <see cref="StatKey"/> belongs to.</summary>
public enum StatCategory
{
    Attribute,      // maximum hitpoints and power
    Regeneration,   // hitpoint and power regeneration, keyed by the resource they refill
    Affinity,
    Physical,
    Movement,
}

/// <summary>One stat that modifiers can change, e.g. maximum hitpoints, cold affinity or movement speed.</summary>
public readonly struct StatKey : IEquatable<StatKey>
{
    public readonly StatCategory Category;
    public readonly int Id;

    private StatKey(StatCategory category, int id)
    {
        Category = category;
        Id = id;
    }

    public static StatKey Attribute(AttributeType attribute) => new(StatCategory.Attribute, (int)attribute);
    /// <param name="resource">CurrentHitpoints for health regeneration, CurrentPower for power regeneration.</param>
    public static StatKey Regeneration(AttributeType resource) => new(StatCategory.Regeneration, (int)resource);
    public static StatKey Affinity(Element element) => new(StatCategory.Affinity, (int)element);
    public static StatKey Physical(PhysicalType physical) => new(StatCategory.Physical, (int)physical);
    public static StatKey Movement(MovementAttributes movement) => new(StatCategory.Movement, (int)movement);

    public bool Equals(StatKey other) => Category == other.Category && Id == other.Id;
    public override bool Equals(object obj) => obj is StatKey other && Equals(other);
    public override int GetHashCode() => ((int)Category * 397) ^ Id;
    public override string ToString() => $"{Category} {Id}";
}

/// <summary>
/// Something whose effects last exactly as long as it holds the being, for example an aura or trap the being stands in:
/// a burn from it runs while the being is inside and ends as soon as it lets go (the being leaves, or it is destroyed).
/// </summary>
public interface IEffectHolder
{
    bool IsHolding(LivingBeing being);
}

/// <summary>
/// The temporary changes to one being's stats: buffs, debuffs, damage and heal over time, and a beam's power drain.
///
/// A being's stats keep their base values; what a stat is right now is its base plus <see cref="Sum"/>.
/// Each modifier knows its own amount, so it ends by being removed, never by undoing a change to the stat.
/// That means overlapping effects cannot overwrite each other, an effect that never gets the chance to undo
/// itself cannot leave a permanent change, and saving or sharing a being's stats can tell base values from buffs.
///
/// Durations count down in <see cref="Tick"/>, which the owning being calls every frame.
/// </summary>
public class StatModifiers
{
    private class Entry
    {
        public bool hasStat;
        public StatKey key;
        public float value;
        public object source;
        public float remaining;
        public IEffectHolder holder;
        public Action onEnded;
    }

    private readonly LivingBeing owner;
    private readonly List<Entry> entries = new();
    private readonly Dictionary<StatKey, float> sums = new();
    private readonly List<Entry> ended = new();

    /// <summary>Raised with the stat whose total changed when a modifier is added or ends.</summary>
    public event Action<StatKey> Changed;

    public StatModifiers(LivingBeing owner)
    {
        this.owner = owner;
    }

    /// <summary>The total of all modifiers on a stat.</summary>
    public float Sum(StatKey key)
    {
        return sums.TryGetValue(key, out float sum) ? sum : 0f;
    }

    /// <summary>
    /// Changes a stat by <paramref name="value"/>.
    /// </summary>
    /// <param name="source">What the change belongs to, so it can be ended early with <see cref="RemoveSource"/> (e.g. a beam).</param>
    /// <param name="duration">Seconds it lasts. Infinity lasts until its source is removed.</param>
    /// <param name="holder">If set, the modifier lasts while this holds the being and ends when it lets go; the duration is ignored.</param>
    public void Add(StatKey key, float value, object source, float duration = float.PositiveInfinity, IEffectHolder holder = null)
    {
        if (value == 0f) return;
        entries.Add(new Entry { hasStat = true, key = key, value = value, source = source, remaining = duration, holder = holder });
        sums[key] = Sum(key) + value;
        Changed?.Invoke(key);
    }

    /// <summary>
    /// Runs <paramref name="onEnded"/> once the duration is over (or the holder lets go), counted the same way as a modifier's. For changes that
    /// cannot be a modifier, such as temporary overshield, which is a pool that damage uses up.
    /// </summary>
    public void Schedule(float duration, IEffectHolder holder, Action onEnded)
    {
        if (onEnded == null) return;
        entries.Add(new Entry { hasStat = false, remaining = duration, holder = holder, onEnded = onEnded });
    }

    /// <summary>Ends every modifier that belongs to <paramref name="source"/> straight away.</summary>
    public void RemoveSource(object source)
    {
        if (source == null) return;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (!ReferenceEquals(entries[i].source, source)) continue;
            Entry entry = entries[i];
            entries.RemoveAt(i);
            End(entry);
        }
    }

    public void Tick(float deltaTime)
    {
        if (entries.Count == 0) return;

        ended.Clear();
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Entry entry = entries[i];
            if (entry.holder != null)
            {
                if (IsHeld(entry)) continue;
            }
            else
            {
                if (float.IsPositiveInfinity(entry.remaining)) continue;
                entry.remaining -= deltaTime;
                if (entry.remaining > 0f) continue;
            }
            entries.RemoveAt(i);
            ended.Add(entry);
        }
        // Ended after the loop, so a callback that adds a modifier cannot disturb the iteration.
        foreach (Entry entry in ended) End(entry);
        ended.Clear();
    }

    private bool IsHeld(Entry entry)
    {
        // A destroyed holder (e.g. an aura that ran out) lets go of everything it held.
        if (entry.holder is UnityEngine.Object unityObject && unityObject == null) return false;
        return entry.holder.IsHolding(owner);
    }

    private void End(Entry entry)
    {
        if (entry.hasStat)
        {
            float sum = Sum(entry.key) - entry.value;
            // Floating point leftovers would otherwise keep a stat a hair off its base forever.
            if (Math.Abs(sum) < 0.0001f) sums.Remove(entry.key);
            else sums[entry.key] = sum;
            Changed?.Invoke(entry.key);
        }
        entry.onEnded?.Invoke();
    }
}
