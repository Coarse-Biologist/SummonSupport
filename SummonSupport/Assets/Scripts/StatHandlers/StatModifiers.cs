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
    Combat,
}

/// <summary>Stats a being only has through temporary changes.</summary>
public enum CombatStat
{
    /// <summary>What its damage is multiplied by; 1 by itself.</summary>
    DamageDealt,
    /// <summary>What a creature's ability cooldowns are multiplied by; 1 by itself.</summary>
    AbilityCooldown,
    /// <summary>How many times over a hostile hit goes back to its attacker, who alone is hurt by it; 0 by itself (a parry).</summary>
    DamageReflected,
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
    public static StatKey Combat(CombatStat stat) => new(StatCategory.Combat, (int)stat);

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
/// A being's stats keep their base values; what a stat is right now is <see cref="Apply"/> of its base: the base plus all
/// fixed amounts, times 1 plus all percentages. Percentages add up, so their order never matters.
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
        public bool isPercent;
        public object source;
        public float remaining;
        public IEffectHolder holder;
        public Action onEnded;
    }

    private readonly LivingBeing owner;
    private readonly List<Entry> entries = new();
    private readonly Dictionary<StatKey, float> sums = new();
    private readonly Dictionary<StatKey, float> percents = new();
    private readonly List<Entry> ended = new();

    /// <summary>Raised with the stat whose total changed when a modifier is added or ends.</summary>
    public event Action<StatKey> Changed;

    public StatModifiers(LivingBeing owner)
    {
        this.owner = owner;
    }

    /// <summary>The stat right now, from its base value: with every fixed amount and percentage on it.</summary>
    public float Apply(StatKey key, float baseValue) => (baseValue + Sum(key)) * (1f + Percent(key));

    /// <summary>The total of the fixed amounts on a stat.</summary>
    public float Sum(StatKey key) => sums.TryGetValue(key, out float sum) ? sum : 0f;

    /// <summary>The total of the percentages on a stat, as a share (0.3 = 30% more).</summary>
    public float Percent(StatKey key) => percents.TryGetValue(key, out float percent) ? percent : 0f;

    /// <summary>
    /// Changes a stat by <paramref name="value"/>.
    /// </summary>
    /// <param name="source">What the change belongs to, so it can be ended early with <see cref="RemoveSource"/> (e.g. a beam).</param>
    /// <param name="duration">Seconds it lasts. Infinity lasts until its source is removed.</param>
    /// <param name="holder">If set, the modifier lasts while this holds the being and ends when it lets go; the duration is ignored.</param>
    public void Add(StatKey key, float value, object source, float duration = float.PositiveInfinity, IEffectHolder holder = null)
    {
        AddEntry(new Entry { hasStat = true, key = key, value = value, source = source, remaining = duration, holder = holder });
    }

    /// <summary>Changes a stat by a share of what it is with its fixed amounts: 0.3 = 30% more, -0.4 = 40% less.</summary>
    /// <param name="source">What the change belongs to, so it can be ended early with <see cref="RemoveSource"/>.</param>
    /// <param name="duration">Seconds it lasts. Infinity lasts until its source is removed.</param>
    public void AddPercent(StatKey key, float share, object source, float duration = float.PositiveInfinity)
    {
        AddEntry(new Entry { hasStat = true, isPercent = true, key = key, value = share, source = source, remaining = duration });
    }

    /// <summary>
    /// Makes <paramref name="share"/> the percentage this source puts on the stat until it is changed or removed (or the
    /// duration, which starts anew, is over), whatever it was before; 0 takes it off.
    /// </summary>
    public void SetPercent(StatKey key, float share, object source, float duration = float.PositiveInfinity) => Set(key, share, true, source, duration);

    /// <summary>As <see cref="SetPercent"/>, for a fixed amount.</summary>
    public void SetAmount(StatKey key, float value, object source) => Set(key, value, false, source, float.PositiveInfinity);

    private void Set(StatKey key, float value, bool isPercent, object source, float duration)
    {
        Entry existing = entries.Find(entry => entry.hasStat && entry.isPercent == isPercent && ReferenceEquals(entry.source, source) && entry.key.Equals(key));
        if (existing != null)
        {
            if (existing.value == value)
            {
                existing.remaining = duration;
                return;
            }
            entries.Remove(existing);
            End(existing);
        }
        AddEntry(new Entry { hasStat = true, isPercent = isPercent, key = key, value = value, source = source, remaining = duration });
    }

    private void AddEntry(Entry entry)
    {
        if (entry.value == 0f) return;
        entries.Add(entry);
        Dictionary<StatKey, float> totals = TotalsOf(entry);
        totals.TryGetValue(entry.key, out float total);
        totals[entry.key] = total + entry.value;
        Changed?.Invoke(entry.key);
    }

    private Dictionary<StatKey, float> TotalsOf(Entry entry) => entry.isPercent ? percents : sums;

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
            Dictionary<StatKey, float> totals = TotalsOf(entry);
            float total = totals[entry.key] - entry.value;
            // Floating point leftovers would otherwise keep a stat a hair off its base forever.
            if (Math.Abs(total) < 0.0001f) totals.Remove(entry.key);
            else totals[entry.key] = total;
            Changed?.Invoke(entry.key);
        }
        entry.onEnded?.Invoke();
    }
}
