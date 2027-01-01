using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Parts 6 and 7 of -mpSpecials, each with its upgrades: Dissolve and the Flying Dash, and the Giant Bacterium.
/// </summary>
public partial class MultiplayerSmokeTest
{
    private static EnemyStats frail; // host or offline: one with so little health that a share of it is less than the most

    private static BacteriumStats[] Bacteria => FindObjectsByType<BacteriumStats>(FindObjectsSortMode.None).Where(being => !being.Dead).ToArray();

    // What the host does and knows for these parts; false if the request is another's.
    private static bool ServeThrown(string request, PlayerStats caster, List<EnemyStats> dummies)
    {
        switch (request)
        {
            case "make frail":
                frail = dummies[2];
                frail.SetAttribute(AttributeType.MaxHitpoints, 200f);
                frail.SetAttribute(AttributeType.CurrentHitpoints, 200f);
                return true;
            case "check marked": Check("the acid is on it here too", DissolveMark.IsOn(frail), ""); return true;
            case "check not marked": Check("the acid is gone here too", !DissolveMark.IsOn(frail), ""); return true;
            case "check loot":
                CheckDoubleLoot(frail);
                return true;
            case "fell frail": CombatStatHandler.TakeEnvironmentalDamage(frail, Element.None, 1000000f); return true;
            case "wound bacterium":
                BacteriumStats hurt = Bacteria[0];
                hurt.SetAttribute(AttributeType.CurrentHitpoints, 10f);
                return true;
            case "check bacterium":
                BacteriumStats fed = Bacteria[0];
                Check("the bacterium follows its thrower", fed.Leader == caster, $"leader {fed.Leader}");
                float grown = fed.GetAttribute(AttributeType.MaxHitpoints) / 40f;
                CheckNear("its damage grew like its health", fed.DamageScale, grown);
                return true;
            case "check upgraded bacteria":
                Check("bacterium damage: twice as strong from the start", Bacteria.Length == 2 && Bacteria.All(one => Near(one.DamageScale, 2f * one.GetAttribute(AttributeType.MaxHitpoints) / 40f)), string.Join(", ", Bacteria.Select(one => one.DamageScale.ToString("0.##"))));
                return true;
        }
        return false;
    }

    // Rolls a creature's loot many times, with the acid on it and without.
    private static LootableAlchemyMaterial[] LyingLoot => FindObjectsByType<LootableAlchemyMaterial>(FindObjectsSortMode.None); // one on each thing dropped

    private static void CheckDoubleLoot(EnemyStats enemy)
    {
        const int Times = 5;
        if (NetworkSession.IsOnline) return; // it would flood the client
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        LootSpawnHandler loot = LootSpawnHandler.Instance;
        FieldInfo given = typeof(LootSpawnHandler).GetField("nextLootId", Hidden);
        MethodInfo drop = typeof(LootSpawnHandler).GetMethod("DecideDropLoot", Hidden);
        HashSet<LootableAlchemyMaterial> before = new(LyingLoot);
        float[] drops = new float[2];
        for (int marked = 0; marked < 2; marked++)
        {
            foreach (DissolveMark mark in FindObjectsByType<DissolveMark>(FindObjectsSortMode.None)) DestroyImmediate(mark.gameObject);
            if (marked == 1) DissolveMark.Put(Special<DissolveAbility>(Element.Acid), enemy, 5f);
            uint start = (uint)given.GetValue(loot);
            for (int i = 0; i < Times; i++) drop.Invoke(loot, new object[] { enemy });
            drops[marked] = (uint)given.GetValue(loot) - start;
        }
        foreach (LootableAlchemyMaterial dropped in LyingLoot) if (!before.Contains(dropped)) Destroy(dropped.gameObject);
        Check("a dissolved enemy drops twice the loot", drops[0] > 0f && drops[1] > drops[0] * 1.5f && drops[1] < drops[0] * 2.6f, $"{drops[0]} drops from {Times}, {drops[1]} dissolved");
    }

    #region Dissolve
    private static IEnumerator Dissolve(EnemyStats first, List<EnemyStats> dummies)
    {
        const float Healed = 2.5f; // an enemy regains 1 health a second, up to twice while a check waits
        DissolveAbility dissolve = Special<DissolveAbility>(Element.Acid);
        float[] losses = new float[3];
        yield return StandFrom(first, 7f);
        yield return Upgrade(dissolve, (AbilityModTypes.Cooldown, -1000f * dissolve.Cooldown)); // so as not to wait for it

        float[] before = dummies.Select(Health).ToArray();
        bool cast = CastAt(dissolve, first.transform.position);
        yield return Seconds(0.2f);
        yield return Photo("dissolve-bubble", first);
        yield return Seconds(0.3f);
        yield return Photo("dissolve-stream", first);
        yield return Seconds(0.5f);
        for (int i = 0; i < 3; i++) losses[i] = before[i] - Health(dummies[i]);
        Check("dissolve: at most 40", cast && Mathf.Abs(losses[0] - 40f) < Healed && losses[1] < 1f && losses[2] < 1f, $"cast={cast}, losses {Listed(losses)}");
        Check("dissolve: the acid is on it", DissolveMark.IsOn(first), "");

        yield return Upgrade(dissolve, (AbilityModTypes.Damage, 20), (AbilityModTypes.Number, 1));
        yield return Seconds(2f);
        before = dummies.Select(Health).ToArray();
        cast = CastAt(dissolve, (first.transform.position + dummies[1].transform.position) / 2f);
        yield return Seconds(1.2f);
        for (int i = 0; i < 3; i++) losses[i] = before[i] - Health(dummies[i]);
        float more = 40f + 20f * (1f - Mathf.Exp(-1f));
        Check("dissolve damage and number: two enemies, up to 53 each", cast && losses.Count(loss => Mathf.Abs(loss - more) < Healed) == 2 && losses.Min() < 1f, $"cast={cast}, losses {Listed(losses)}, expected {more:0.#}");

        // One with 200 health loses a tenth of it (with the upgrade, a bit more), and nothing of the acid is left after a while.
        EnemyStats weak = dummies[2];
        Ask("make frail");
        yield return Seconds(1.5f);
        yield return StandFrom(weak, 6f);
        float had = Health(weak);
        cast = CastAt(dissolve, weak.transform.position);
        if (!cast) LogBetween(weak);
        yield return Seconds(1.2f);
        Check("dissolve: a share of its health", cast && Mathf.Abs(had - Health(weak) - 20f * more / 40f) < Healed, $"cast={cast}, took {had - Health(weak):0.#} of {had:0}");
        Ask("check marked");
        yield return Seconds(dissolve.Duration);
        Ask("check not marked");
        Check("dissolve: the acid wears off", !DissolveMark.IsOn(weak), "");
        Ask("check loot");
        yield return Seconds(0.5f);
        cast = CastAt(dissolve, weak.transform.position);
        if (!cast) LogBetween(weak);
        yield return Seconds(0.9f);
        int lying = LyingLoot.Length;
        Ask("fell frail");
        for (float until = Time.realtimeSinceStartup + 2f; weak != null && !weak.Dead && Time.realtimeSinceStartup < until;) yield return null;
        yield return Seconds(0.1f);
        int left = LyingLoot.Length;
        Check("one kill leaves a handful of loot", lying == 0 && left > 0 && left <= 6, $"{lying} lay there before, {left} after");
        yield return Photo("dissolve-death", weak);
        Check("dissolve: it falls with the acid on it", cast && (weak == null || weak.Dead), $"cast={cast}");
    }
    #endregion

    private static string Below(Vector3 position) => string.Join(", ", Physics.RaycastAll(position + Vector3.up * 3f, Vector3.down, 10f).OrderBy(hit => hit.distance)
        .Select(hit => $"{hit.collider.name} at y {hit.point.y:0.00}{(hit.collider.isTrigger ? " (trigger)" : "")}"));

    private static void LogBetween(LivingBeing target)
    {
        Aim aim = Me.abilityHandler.GetAim();
        Vector3 way = target.GetComponent<Collider>().bounds.center - aim.Origin;
        string between = string.Join(", ", Physics.RaycastAll(aim.Origin, way, way.magnitude).Select(hit => $"{hit.collider.name} at {hit.distance:0.0}{(hit.collider.isTrigger ? " (trigger)" : "")}"));
        Log($"SPECIALS no target: I am at {Me.transform.position:0.0}, aim {aim.Origin:0.0} towards {aim.Direction:0.00}, it is at {target.transform.position:0.0} (dead={target.Dead}, health {Health(target):0}), way {way.normalized:0.00}; between: {between}; can act={Me.SE_Handler.CanAct}, stopped={PauseGameHandler.TimeStopped}");
    }

    #region Flying dash
    // How a flight goes: its greatest height, its length and its seconds in the air.
    private static IEnumerator Flight(System.Func<bool> start, float[] flight, string photo = null)
    {
        PlayerMovement movement = Me.GetComponent<PlayerMovement>();
        Vector3 from = Me.transform.position;
        float feet = from.y - Targeting.GroundAt(from).y; // how high the player's own position is while it stands
        bool flew = start();
        float began = Time.time, highest = 0f, landed = -1f;
        bool pictured = false;
        while (flew && Time.time - began < 2.5f)
        {
            highest = Mathf.Max(highest, Me.transform.position.y - from.y);
            if (landed < 0f && !movement.Flying) landed = Time.time - began;
            if (photo != null && !pictured && Time.time - began > 0.3f)
            {
                pictured = true;
                ScreenShot(photo);
            }
            yield return null;
        }
        flight[0] = highest;
        flight[1] = Flat(Me.transform.position - from).magnitude;
        flight[2] = landed;
        flight[3] = Me.transform.position.y - Targeting.GroundAt(Me.transform.position).y - feet;
        if (Mathf.Abs(flight[3]) >= 0.3f)
        {
            Vector3 at = Me.transform.position;
            Log($"SPECIALS landed oddly at {at:0.00}; took off {feet:0.00} above the ground at {from:0.00}, under which: {Below(from)}; under the landing: {Below(at)}");
            yield return Seconds(1f);
            Log($"SPECIALS a second later at {Me.transform.position:0.00}: {Below(Me.transform.position)}");
        }
    }

    private static IEnumerator FlyingDash(EnemyStats first)
    {
        FlyingDashAbility dash = Special<FlyingDashAbility>(Element.Air);
        float[] flight = new float[4];
        yield return Upgrade(dash, (AbilityModTypes.Cooldown, -1000f * dash.Cooldown));
        float reach = first.GetComponent<Collider>().bounds.extents.z;
        yield return StandFrom(first, Mathf.Max(2f, reach + 1f));
        Vector3 stood = first.transform.position;
        float health = Health(first);
        yield return Flight(() => CastAt(dash, first.transform.position), flight, "flying-dash");
        Check("flying dash: over the enemy", Mathf.Abs(flight[1] - dash.Range) < 1.5f && flight[0] > 2f && flight[0] < 3.2f && flight[2] > 0.7f && flight[2] < 1.1f && Mathf.Abs(flight[3]) < 0.3f,
            $"{flight[1]:0.0} m far, {flight[0]:0.0} m high, {flight[2]:0.00} s, lands {flight[3]:0.00} m above the ground");
        float pushed = Flat(first.transform.position - stood).magnitude;
        Check("flying dash: its wind pushes the enemy and doesn't hurt it", pushed > 1.5f && health - Health(first) < 1f, $"pushed {pushed:0.0} m, lost {health - Health(first):0.#}");

        yield return Seconds(1f);
        yield return StandFrom(first, 6f); // beyond the burst's reach without the upgrade
        yield return Upgrade(dash, (AbilityModTypes.Speed, 5), (AbilityModTypes.Size, 4));
        stood = first.transform.position;
        yield return Flight(() => CastAt(dash, first.transform.position), flight);
        pushed = Flat(first.transform.position - stood).magnitude;
        Check("flying dash speed and size", flight[1] > dash.Range * 1.3f && flight[1] < dash.Range * 1.65f && flight[2] < 1.1f && pushed > 1.5f, $"{flight[1]:0.0} m in {flight[2]:0.00} s, pushed one 6 m away {pushed:0.0} m");
        yield return AgainstTheWall();
    }

    // From higher than a wall the player flies straight at it, and stays inside.
    private static IEnumerator AgainstTheWall()
    {
        PlayerMovement movement = Me.GetComponent<PlayerMovement>();
        Vector3 chest = Me.transform.position + Vector3.up;
        RaycastHit wall = default;
        for (int angle = 0; angle < 360; angle += 5)
            foreach (RaycastHit hit in Physics.RaycastAll(chest, Quaternion.Euler(0f, angle, 0f) * Vector3.forward, 150f))
                if (hit.collider.name.EndsWith("walls") && (wall.collider == null || hit.distance < wall.distance)) wall = hit;
        if (wall.collider == null)
        {
            Check("the walls hold a flying player", false, "found no wall");
            yield break;
        }
        float top = wall.point.y;
        while (top < wall.point.y + 30f && Physics.Raycast(new Vector3(wall.point.x, top, wall.point.z) + wall.normal, -wall.normal, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) top += 0.25f;
        Vector3 inwards = Flat(wall.normal).normalized;
        LookAlong(-inwards);
        yield return Seconds(0.3f);
        movement.Teleport(new Vector3(wall.point.x, top + 0.5f, wall.point.z) + inwards * 3f, Quaternion.LookRotation(-inwards));
        yield return null;
        movement.Fly(10f, 2.5f, 0.9f);
        float outside = float.MinValue, highest = 0f;
        string under = "";
        bool escaped = false;
        for (float until = Time.time + 2.5f; Time.time < until;)
        {
            outside = Mathf.Max(outside, -Vector3.Dot(Me.transform.position - wall.point, inwards));
            highest = Mathf.Max(highest, Me.transform.position.y - top);
            string ground = GroundUnder(Me.transform.position);
            if (ground != under) Log($"SPECIALS against the wall: over {ground} at {Me.transform.position:0.0}, {outside:0.0} m past its face");
            under = ground;
            if (!ground.EndsWith(" ground")) escaped = true;
            yield return null;
        }
        // Walls run in steps, so beside the face it flew at the player may get farther and still be on the map.
        Check("the walls hold a flying player", !escaped && outside > -1.5f && highest > 1f, $"wall {top - wall.point.y + 1f:0.0} m high, {highest:0.0} m above it, {-outside:0.0} m from it at the nearest, ends over {under}");
    }

    // The map's regions and what lies outside each have a ground of their own (WorldGenerator).
    private static string GroundUnder(Vector3 position) =>
        Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 60f, LayerMask.GetMask("AbilityIgnore"), QueryTriggerInteraction.Ignore) ? hit.collider.name : "nothing";
    #endregion

    #region Worn auras
    // An aura's ring runs around the body of whoever wears it, and the aura reaches farther. Only this machine shows these.
    private static IEnumerator WornAuras(EnemyStats enemy, MinionStats minion)
    {
        yield return StandFrom(enemy, 9f);
        foreach (string name in new[] { "Aura_Poison", "Aura_Heat", "Aura_Virus" })
        {
            AuraAbility aura = (AuraAbility)GameCatalog.Current.Abilities.First(ability => ability.name == name);
            LivingBeing[] wearers = { Me, minion, enemy };
            foreach (LivingBeing wearer in wearers) aura.PutOn(wearer, wearer);
            yield return Seconds(3.5f);
            yield return Photo(name, enemy);
            foreach (LivingBeing wearer in wearers)
            {
                Aura worn = wearer.GetComponentsInChildren<Aura>().First(one => one.name.StartsWith(aura.AuraObject.name));
                ParticleSystem system = worn.GetComponent<ParticleSystem>();
                ParticleSystem.Particle[] particles = new ParticleSystem.Particle[system.particleCount];
                int count = system.GetParticles(particles);
                // Their places are in the system's own space, which scales with its own transform alone.
                float ring = particles.Take(count).Average(particle => Flat(worn.transform.rotation * (particle.position * worn.transform.localScale.x)).magnitude);
                Collider body = wearer.GetComponent<Collider>();
                Vector3 size = body is BoxCollider box ? Vector3.Scale(box.size, box.transform.lossyScale) : body.bounds.size;
                float half = Mathf.Max(size.x, size.z) / 2f, reach = worn.GetComponent<Collider>().bounds.extents.x;
                Check($"{name} on {wearer.name}", count > 5 && Mathf.Abs(ring - half) < 0.25f * half && reach > half + 0.9f, $"ring {ring:0.00} m from the middle, body {half:0.00}, reach {reach:0.0}, {count} particles");
            }
            yield return Seconds(aura.Duration - 3f);
        }
    }
    #endregion

    #region Bacterium
    private static IEnumerator Bacterium(EnemyStats first, List<EnemyStats> dummies)
    {
        BacteriumAbility ability = Special<BacteriumAbility>(Element.Bacteria);
        yield return StandFrom(first, 8f);
        yield return Upgrade(ability, (AbilityModTypes.Cooldown, -1000f * ability.Cooldown), (AbilityModTypes.Duration, 25f - ability.Duration)); // so as not to wait for them
        Vector3 hand = Me.transform.position;
        bool cast = CastAt(ability, first.transform.position);
        float highest = 0f, smallest = 1f, thrown = Time.realtimeSinceStartup, landed = -1f, far = 0f;
        bool pictured = false;
        while (landed < 0f && Time.realtimeSinceStartup - thrown < 3f)
        {
            yield return null;
            BacteriumStats flying = Bacteria.FirstOrDefault();
            if (flying == null) continue;
            highest = Mathf.Max(highest, flying.transform.position.y - hand.y);
            smallest = Mathf.Min(smallest, flying.transform.localScale.x);
            if (!pictured && flying.transform.localScale.x > 0.45f)
            {
                pictured = true;
                ScreenShot("bacterium-flying");
            }
            if (flying.Airborne) continue;
            landed = Time.realtimeSinceStartup - thrown;
            far = Flat(flying.transform.position - hand).magnitude;
        }
        float ready = Time.realtimeSinceStartup;
        Check("bacterium: thrown in an arc, growing", cast && Bacteria.Length == 1 && landed > 0.5f && landed < 1.6f && highest > 1.8f && smallest < 0.5f && Mathf.Abs(far - ability.Range) < 1.5f,
            $"cast={cast}, {Bacteria.Length} there, {landed:0.00} s, {far:0.0} m far, {highest:0.0} m high, from {smallest:0.00} of its size");
        if (Bacteria.Length == 0) yield break;
        BacteriumStats bacterium = Bacteria[0];

        Ask("wound bacterium");
        yield return Seconds(0.4f);
        float[] losses = new float[3];
        yield return Losses(dummies, 8f, losses);
        yield return Photo("bacterium-fighting", bacterium);
        yield return Losses(dummies, 2f, new float[3]);
        float most = bacterium.GetAttribute(AttributeType.MaxHitpoints), size = bacterium.transform.localScale.x;
        Check("bacterium: it bites", losses.Max() > 9f && losses.Max() < 200f, $"losses {Listed(losses)}");
        Check("bacterium: its bites make it stronger and larger", most > 43f && most < 80f && size > 1.01f && size < 1.3f, $"max health {most:0.#}, {size:0.00} of its first size");
        Check("bacterium: its bites heal it", Health(bacterium) > 18f, $"{Health(bacterium):0.#} health after being put at 10");
        Ask("check bacterium");

        // It has lived some 11 s; 25 s less 60 makes its life 25 s.
        yield return Seconds(25f - (Time.realtimeSinceStartup - ready) - 2f);
        bool still = Bacteria.Length == 1;
        yield return Seconds(3.5f);
        Check("bacterium: it lives for its time", still && Bacteria.Length == 0, $"there until the end: {still}, after it: {Bacteria.Length}");

        yield return StandFrom(first, 8f);
        yield return Upgrade(ability, (AbilityModTypes.Number, 1), (AbilityModTypes.Damage, 10));
        cast = CastAt(ability, first.transform.position);
        yield return Seconds(1.6f);
        int there = Bacteria.Length;
        Check("bacterium number: two", cast && there == 2, $"cast={cast}, {there} there");
        Ask("check upgraded bacteria");
        yield return Photo("bacterium-two", first);
        yield return Seconds(4f);
        cast = CastAt(ability, first.transform.position);
        yield return Seconds(1.6f);
        Check("bacterium: new ones replace the old", cast && Bacteria.Length == 2, $"cast={cast}, {Bacteria.Length} there");
    }
    #endregion
}
