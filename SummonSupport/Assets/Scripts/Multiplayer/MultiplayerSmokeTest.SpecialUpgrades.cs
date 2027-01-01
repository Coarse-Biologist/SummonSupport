using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Parts 4 and 5 of -mpSpecials: what the ability upgrades (AbilityModHandler) do to the special abilities. The caster makes
/// each upgrade as the bench does, so online the host has to share it before it works. Most compare a cast before and after.
/// </summary>
public partial class MultiplayerSmokeTest
{
    private static IEnumerator Upgrade(Ability ability, params (AbilityModTypes type, float change)[] upgrades)
    {
        List<AbilityModTypes> offered = AbilityModHandler.Instance.GetModableAttributes(ability);
        foreach ((AbilityModTypes type, float change) in upgrades)
        {
            Check($"{ability.Name} takes {type}", offered.Contains(type), $"offered {string.Join(", ", offered)}");
            AbilityModHandler.Instance.RequestModAttribute(ability, type, change);
        }
        yield return Seconds(0.6f); // to the host and back
        foreach ((AbilityModTypes type, float _) in upgrades)
            if (AbilityModHandler.Instance.GetModAttributeByType(ability, type) == 0) Check($"{ability.Name} got {type}", false, "still 0");
    }

    // How much more health they have after some seconds.
    private static IEnumerator Gains(LivingBeing[] beings, float seconds, float[] gains)
    {
        float[] before = beings.Select(Health).ToArray();
        yield return Seconds(seconds);
        for (int i = 0; i < beings.Length; i++) gains[i] = Health(beings[i]) - before[i];
    }

    private static Aura[] AurasOf(string cast) => FindObjectsByType<Aura>(FindObjectsSortMode.None)
        .Where(aura => aura.transform.parent != null && aura.transform.parent.name.StartsWith(cast)).ToArray();

    // Part 4: tethers, lightning, mushrooms and the swap.
    private static IEnumerator UpgradeTheAimed(EnemyStats first, List<EnemyStats> dummies, MinionStats minion)
    {
        float[] before = new float[3], after = new float[3];

        CheckOffers();
        yield return UpgradedParry(first);

        TetherAbility tether = Special<TetherAbility>(Element.Earth);
        yield return StandFrom(first, 7f);
        Ask("minion beside the aim");
        yield return Upgrade(tether, (AbilityModTypes.Number, 1));
        bool cast = CastAt(tether, first.transform.position);
        yield return Seconds(0.5f);
        int tethers = FindObjectsByType<Tether>(FindObjectsSortMode.None).Length;
        Check("tether number: two enemies, and not the minion between them", cast && tethers == 2 && Tether.SharerOf(minion, out _) == null, $"cast={cast}, {tethers} tethers");
        Ask("check tethers");
        yield return Photo("upgrade-tethers", first);

        ChainBeamAbility chain = Special<ChainBeamAbility>(Element.Electricity);
        cast = CastAt(chain, first.transform.position);
        yield return Seconds(0.3f);
        yield return Losses(dummies, 2f, before);
        yield return Upgrade(chain, (AbilityModTypes.DamageOverTime, 5));
        yield return Losses(dummies, 2f, after);
        CastAt(chain, first.transform.position); // off
        Check("chain lightning damage over time", cast && before[0] > 1f && after[0] > before[0] * 1.5f, $"cast={cast}, {Listed(before)} before, {Listed(after)} after");
        yield return Seconds(1f);
        yield return UpgradedBeam(first, dummies);
        yield return Seconds(3f); // until its burn is over
        yield return UpgradedSlash(first, dummies);
        yield return Seconds(2.5f); // until its burn is over

        MeleeTurretAbility ring = Special<MeleeTurretAbility>(Element.Fungi);
        yield return StandFrom(first, 15f); // the ring grows 6 m from the caster, too far for it to reach even a wide enemy
        cast = CastAt(ring, first.transform.position);
        yield return Seconds(1f);
        yield return Losses(dummies, 2f, before);
        yield return Upgrade(ring, (AbilityModTypes.Size, 5));
        yield return Losses(dummies, 2.5f, after);
        float wide = first.GetComponent<Collider>().bounds.extents.x;
        float nearest = FindObjectsByType<TurretStats>(FindObjectsSortMode.None).Min(turret => Flat(turret.transform.position - first.transform.position).magnitude);
        Check("mushroom size: they reach farther", cast && before[0] <= 0.5f && after[0] > 1f, $"cast={cast}, nearest {nearest:0.0} m, enemy {wide:0.0} m wide each way, {Listed(before)} before, {Listed(after)} after");
        yield return Upgrade(ring, (AbilityModTypes.DamageOverTime, 10));
        after.CopyTo(before, 0);
        yield return Losses(dummies, 2.5f, after);
        Check("mushroom damage over time", after[0] > before[0] * 1.5f, $"{Listed(before)} before, {Listed(after)} after");

        SwapAbility swap = Special<SwapAbility>(Element.Light);
        yield return StandFrom(first, 7f);
        yield return Seconds(8f); // until the mushrooms are gone
        LivingBeing[] both = { Me, first };
        Ask("wound");
        yield return Seconds(0.6f);
        yield return Gains(both, 4f, before); // health regenerates about once a second
        yield return Upgrade(swap, (AbilityModTypes.HealOverTime, 20));
        cast = CastAt(swap, first.transform.position);
        yield return Seconds(1f); // the heal itself is over
        yield return Gains(both, 4f, after);
        Check("swap heals both over time", cast && after[0] > before[0] + 10f && after[1] > before[1] + 10f, // 20 a tick, and the player's ticks are 2 s apart
             $"cast={cast}, {Listed(before.Take(2))} before, {Listed(after.Take(2))} after");
    }

    private static Ability Ordinary(string asset) => GameCatalog.Current.Abilities.First(ability => ability.name == asset);

    // What would do nothing or harm is not for sale.
    private static void CheckOffers()
    {
        void Without(Ability ability, params AbilityModTypes[] unfit)
        {
            List<AbilityModTypes> offered = AbilityModHandler.Instance.GetModableAttributes(ability);
            Check($"{ability.Name} offers nothing useless", offered.Count > 0 && !offered.Intersect(unfit).Any(), $"offered {string.Join(", ", offered)}");
        }
        AbilityModTypes heal = AbilityModTypes.Heal, healing = AbilityModTypes.HealOverTime, pierce = AbilityModTypes.MaxPierce, split = AbilityModTypes.MaxSplit;
        Without(Special<ConjureAbility>(Element.Cold), heal, healing, pierce, split);
        Without(Special<ChainBeamAbility>(Element.Electricity), heal, healing, AbilityModTypes.Duration);
        Without(Special<MeleeTurretAbility>(Element.Fungi), heal, healing, pierce, split, AbilityModTypes.MaxRicochet);
        Without(Special<ChasingAuraAbility>(Element.Virus), heal, healing, pierce);
        Without(Ordinary("Aura_Bacteria"), pierce, heal, healing);
        Without(Ordinary("Trap_Heat"), pierce, heal, healing);
        Without(Ordinary("Beam_Heat"), heal, healing);
        foreach (string heals in new[] { "GraspingVines", "Beam_Heal" }) // the caster, and allies
            Check($"{heals} still offers healing", AbilityModHandler.Instance.GetModableAttributes(Ordinary(heals)).Contains(heal), "");
    }

    // As many upgrades as used to make it free and without a cooldown; and it lasts longer, but not by seconds.
    private static IEnumerator UpgradedParry(EnemyStats first)
    {
        ParryAbility parry = Special<ParryAbility>(Element.Plant);
        yield return Upgrade(parry, (AbilityModTypes.Cost, -parry.Cost), (AbilityModTypes.Cooldown, -parry.Cooldown), (AbilityModTypes.Duration, 20));
        float less = 1f / (1f + Mathf.Log(2f));
        CheckNear("parry cost", Me.abilityHandler.GetModifiedCost(parry), parry.Cost * less);
        CheckNear("parry cooldown", Me.abilityHandler.GetCooldownDuration(parry), parry.Cooldown * less);
        CheckNear("parry seconds", ResolvedAbility.For(parry, Me).DurationOf(parry.Duration, parry.SecondsPerUpgrade), 0.3f * (1f + Mathf.Log(1f + 2f / 0.3f)));
        CastAt(parry, first.transform.position);
        yield return Seconds(0.6f); // twice as long as without
        Ask("check still parrying");
        yield return Seconds(0.6f);
    }

    // An ordinary ability without a duration of its own burns too.
    private static IEnumerator UpgradedSlash(EnemyStats first, List<EnemyStats> dummies)
    {
        Ability slash = GameCatalog.Current.defaultAttack;
        SummonSupportEvents.EventDeclarer.PlayerLearnedAbility?.Invoke(slash);
        yield return StandFrom(first, 1.5f);
        yield return Upgrade(slash, (AbilityModTypes.DamageOverTime, 10));
        bool cast = CastAt(slash, first.transform.position);
        yield return Seconds(0.5f);
        float[] burnt = new float[3];
        yield return Losses(dummies, 2f, burnt);
        Check("an ordinary hit's damage over time burns on", cast && slash.Duration == 0f && burnt.Max() > 1f, $"cast={cast}, {Listed(burnt)}");
    }

    private static IEnumerator UpgradedBeam(EnemyStats first, List<EnemyStats> dummies)
    {
        Ability beam = Ordinary("Beam_Heat");
        SummonSupportEvents.EventDeclarer.PlayerLearnedAbility?.Invoke(beam);
        yield return StandFrom(first, 5f);
        Ask("minion beside the aim"); // in the beam's way, which has to go past it
        yield return Seconds(0.6f);
        yield return Upgrade(beam, (AbilityModTypes.DamageOverTime, 10));
        yield return Seconds(1f);
        float[] hit = new float[3], burnt = new float[3];
        bool cast = CastAt(beam, first.transform.position);
        yield return Losses(dummies, 1.5f, hit);
        CastAt(beam, first.transform.position); // off
        yield return Seconds(0.5f);
        bool off = !Me.abilityHandler.IsToggledOn((BeamAbility)beam);
        yield return Losses(dummies, 2f, burnt);
        Check("an ordinary beam's damage over time burns on", cast && off && burnt.Max() > 1f, $"cast={cast}, off={off}, during {Listed(hit)}, after {Listed(burnt)}");
    }

    // Part 5: what works through minions and auras.
    private static IEnumerator UpgradeTheRest(EnemyStats first, List<EnemyStats> dummies, MinionStats minion)
    {
        float[] before = new float[3], after = new float[3];
        LivingBeing[] own = { minion };

        EmpowerMinionsAbility overcharge = Special<EmpowerMinionsAbility>(Element.Radiation);
        Ask("wound");
        yield return Seconds(0.6f);
        yield return Gains(own, 3f, before);
        yield return Upgrade(overcharge, (AbilityModTypes.Heal, 100), (AbilityModTypes.HealOverTime, 20));
        float health = Health(minion);
        bool cast = CastAt(overcharge, first.transform.position);
        yield return Seconds(0.6f);
        float healed = Health(minion) - health;
        yield return Gains(own, 3f, after);
        Check("overcharge heals, also over time", cast && healed > 95f && after[0] > before[0] + 20f, $"cast={cast}, healed {healed:0.#}, then {before[0]:0.#} before, {after[0]:0.#} after");

        yield return UpgradedPhoenix(dummies, minion);

        ChasingAuraAbility plague = Special<ChasingAuraAbility>(Element.Virus);
        yield return StandFrom(dummies[1], 9f);
        yield return Upgrade(plague, (AbilityModTypes.MaxSplit, 1));
        cast = CastAt(plague, dummies[1].transform.position);
        yield return Seconds(5f);
        Aura[] clouds = AurasOf(plague.Name);
        float[] astray = clouds.Select(cloud => dummies.Min(dummy => Flat(cloud.transform.position - dummy.transform.position).magnitude)).ToArray();
        Check("plague clouds split, and the splits hunt", cast && clouds.Length == plague.Count * 2 && astray.All(distance => distance < 0.7f), $"cast={cast}, {clouds.Length} clouds, {Listed(astray)} m from an enemy");
        yield return Photo("upgrade-plague", dummies[1]);
        yield return Seconds(6f);

        yield return UpgradedPollution(dummies, minion);
        yield return UpgradedBulwark(first);
    }

    // The minion falls twice, the second time with a stronger burst that keeps burning.
    private static IEnumerator UpgradedPhoenix(List<EnemyStats> dummies, MinionStats minion)
    {
        PhoenixAbility phoenix = Special<PhoenixAbility>(Element.Heat);
        yield return Upgrade(phoenix, (AbilityModTypes.Cooldown, -1000f * phoenix.Cooldown));
        float[] burst = new float[2], burnt = new float[2], losses = new float[3];
        for (int i = 0; i < 2; i++)
        {
            Ask("minion among the dummies");
            if (i == 1) yield return Upgrade(phoenix, (AbilityModTypes.Damage, 100), (AbilityModTypes.DamageOverTime, 20));
            yield return Seconds(1f);
            bool cast = CastAt(phoenix, minion.transform.position);
            yield return Seconds(0.6f);
            float start = Health(dummies[0]);
            Ask("fell minion");
            for (float until = Time.realtimeSinceStartup + 2f; !minion.Dead && Time.realtimeSinceStartup < until;) yield return null;
            Check($"phoenix cast {i + 1}", cast && minion.Dead, $"cast={cast}, dead={minion.Dead}");
            yield return Seconds(0.35f);
            burst[i] = start - Health(dummies[0]);
            yield return Losses(dummies, 2.5f, losses);
            burnt[i] = losses[0];
            for (float until = Time.realtimeSinceStartup + 3f; minion.Dead && Time.realtimeSinceStartup < until;) yield return null;
        }
        Check("phoenix damage", burst[0] > 1f && burst[1] > burst[0] * 1.8f && burst[1] < burst[0] * 2.6f, $"{burst[0]:0.#} before, {burst[1]:0.#} after");
        Check("phoenix damage over time", burnt[0] <= 0.5f && burnt[1] > burnt[0] + 10f, $"{burnt[0]:0.#} before, {burnt[1]:0.#} after");
        yield return Seconds(9f); // the enemies burn on
    }

    private static IEnumerator UpgradedPollution(List<EnemyStats> dummies, MinionStats minion)
    {
        AllyAurasAbility pollution = Special<AllyAurasAbility>(Element.Poison);
        yield return Upgrade(pollution, (AbilityModTypes.Cooldown, -1000f * pollution.Cooldown));
        Ask("minion among the dummies");
        float[] before = new float[3], after = new float[3], sizes = new float[2];
        bool lasted = false, ended = false;
        for (int i = 0; i < 2; i++)
        {
            if (i == 1) yield return Upgrade(pollution, (AbilityModTypes.Size, 2), (AbilityModTypes.Duration, 2), (AbilityModTypes.Damage, 20), (AbilityModTypes.DamageOverTime, 30));
            yield return Seconds(1f);
            CastAt(pollution, minion.transform.position);
            yield return Seconds(0.5f);
            Aura worn = minion.GetComponentInChildren<Aura>();
            sizes[i] = worn == null ? 0f : worn.transform.localScale.x;
            yield return Losses(dummies, 4f, i == 0 ? before : after);
            yield return Seconds(pollution.AllyAura.Duration - 3.5f); // a second longer than it lasts by itself
            if (i == 0) ended = minion.GetComponentInChildren<Aura>() == null;
            else lasted = minion.GetComponentInChildren<Aura>() != null;
        }
        AuraAbility aura = pollution.AllyAura;
        CheckNear("pollution size", sizes[1] / sizes[0], (1f + (aura.Radius + 2f) * 0.1f) / (1f + aura.Radius * 0.1f));
        Check("pollution duration", ended && lasted, $"over in time without: {ended}, still there with: {lasted}");
        Check("pollution damage", before[0] > 1f && after[0] > before[0] * 1.4f, // twice as strong, but 4 s hold 3 or 4 ticks
            $"{Listed(before)} before, {Listed(after)} after");
        Ability ordinary = GameCatalog.Current.Abilities.First(ability => ability.name == "Aura_Poison");
        Check("the ordinary poison aura is left alone", AbilityModHandler.Instance.GetModAttributeByType(ordinary, AbilityModTypes.Damage) == 0, "");
        yield return Seconds(2f);
    }

    // The wall's upgrades reach the cold around it.
    private static IEnumerator UpgradedBulwark(EnemyStats first)
    {
        ConjureAbility bulwark = Special<ConjureAbility>(Element.Cold);
        Ask("heal");
        yield return StandFrom(first, 5f);
        yield return Upgrade(bulwark, (AbilityModTypes.Duration, 5f - bulwark.Duration)); // shorter, so as not to wait for it
        float[] took = new float[2], sizes = new float[2];
        for (int i = 0; i < 2; i++)
        {
            if (i == 1) yield return Upgrade(bulwark, (AbilityModTypes.Size, 2), (AbilityModTypes.Damage, 100));
            float health = Health(first);
            CastAt(bulwark, first.transform.position);
            yield return Seconds(1f);
            took[i] = health - Health(first);
            Aura[] parts = AurasOf(bulwark.Name);
            Aura chill = parts.FirstOrDefault(part => part.name.StartsWith(bulwark.AuraAround.AuraObject.name));
            sizes[i] = chill == null ? 0f : chill.transform.localScale.x;
            Check($"bulwark {i + 1}", parts.Length == 2 && chill != null, $"{parts.Length} parts");
            yield return Photo($"upgrade-bulwark{i}", first);
            yield return Seconds(4.7f);
            Check($"bulwark {i + 1} duration: the wall and its cold end together", AurasOf(bulwark.Name).Length == 0, $"{AurasOf(bulwark.Name).Length} left");
        }
        float radius = bulwark.AuraAround.Radius;
        CheckNear("bulwark size: its cold", sizes[1] / sizes[0], (1f + (radius + 2f) * 0.1f) / (1f + radius * 0.1f));
        // 100 more from the wall and 100 more from the cold; the wall may push it out and hit it again when it touches it again.
        float more = (took[1] - took[0]) / CombatStatHandler.CasterAffinityDamageScale(Me.GetAffinity(Element.Cold));
        Check("bulwark damage: the wall and its cold", more > 150f && more < 360f, $"{took[0]:0.#} before, {took[1]:0.#} after, {more:0} more at full affinity");

        // They have grown to twice the length by now, so they stand twice as far apart: in one line without overlapping.
        yield return Upgrade(bulwark, (AbilityModTypes.Number, 1));
        CastAt(bulwark, first.transform.position);
        yield return Seconds(1f);
        Aura[] walls = AurasOf(bulwark.Name).Where(part => !part.name.StartsWith(bulwark.AuraAround.AuraObject.name)).ToArray();
        float apart = walls.Length == 2 ? Flat(walls[0].transform.position - walls[1].transform.position).magnitude : 0f;
        Check("bulwark number: side by side", walls.Length == 2 && AurasOf(bulwark.Name).Length == 4 && Mathf.Abs(apart - bulwark.Spacing * 2f) < 1f, $"{walls.Length} walls, {apart:0.0} m apart");
        yield return Photo("upgrade-bulwark-two", first);
        yield return Seconds(1f);
    }
}
