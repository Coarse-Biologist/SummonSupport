using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Part 10 of -mpSpecials: beams switched on and off at any moment, between other casts, without power and while stunned.
/// Whatever happens, a beam that is there must be one its caster can switch off, and it must cost power.
/// </summary>
public partial class MultiplayerSmokeTest
{
    private const BindingFlags HiddenMember = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly FieldInfo beamCaster = typeof(Beam).GetField("Caster", HiddenMember);
    private static readonly FieldInfo lightningCaster = typeof(ChainLightning).GetField("caster", HiddenMember);
    private static readonly FieldInfo switchedOn = typeof(AbilityHandler).GetField("toggledAbilitiesDict", HiddenMember);
    private static readonly MethodInfo pressSlot = typeof(PlayerAbilityHandler).GetMethod("OnSlot", HiddenMember);

    private static bool ServeBeams(string request, PlayerStats caster)
    {
        if (request.StartsWith("compare beams "))
        {
            string here = BeamsOnAt(caster), there = request.Substring("compare beams ".Length);
            if (here != there) Check("both machines show the same beams", false, $"here {here}, its caster has {there}");
            return true;
        }
        switch (request)
        {
            case "host beams": Me.StartCoroutine(SwitchBeams()); return true;
            case "stun caster": caster.SE_Handler.AlterStatusEffectList(GameCatalog.StatusEffectOfType(StatusEffectType.Stun), true, null, 0.2f); return true;
            case "electrify caster": caster.SE_Handler.AlterStatusEffectList(GameCatalog.StatusEffectOfType(StatusEffectType.Electrified), true, null, 0.5f); return true;
            case "fell caster": caster.SetAttribute(AttributeType.CurrentHitpoints, 0f); return true;
            case "raise caster": caster.Resurrect(); return true;
            case "empty caster": caster.SetAttribute(AttributeType.CurrentPower, 4f); return true;
            case "fill caster": caster.SetAttribute(AttributeType.CurrentPower, caster.GetAttribute(AttributeType.MaxPower)); return true;
            case "check beams off": Check("no beam is left here", BeamsOf(caster).Count == 0 && !caster.abilityHandler.ActiveBeams.Any(), BeamsNow(caster)); return true;
            case "check beam on": Check("the beam is on here, and drains", BeamsOf(caster).Count > 0 && DrainOf(caster) < 0f, BeamsNow(caster)); return true;
        }
        return false;
    }

    // On the host for its own player, otherwise (or for a client's) through the one who decides it.
    private static void Do(string request)
    {
        if (role == "host") ServeBeams(request, Me);
        else Ask(request);
    }

    // The effects that go on by themselves, near the player.
    private static HashSet<ParticleSystem> EffectsOn() => FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)
        .Where(system => system.isPlaying && system.main.loop && Vector3.Distance(system.transform.position, Me.transform.position) < 40f).ToHashSet();

    private static string BeamsOnAt(PlayerStats caster) => $"[{string.Join(", ", caster.abilityHandler.ActiveBeams.Select(beam => beam.Name).OrderBy(name => name))}]";

    private static string PathOf(Transform part) => part.parent == null ? part.name : $"{PathOf(part.parent)}/{part.name}";

    private static List<Transform> BeamsOf(LivingBeing caster) =>
        FindObjectsByType<Beam>(FindObjectsSortMode.None).Where(beam => (LivingBeing)beamCaster.GetValue(beam) == caster).Select(beam => beam.transform)
        .Concat(FindObjectsByType<ChainLightning>(FindObjectsSortMode.None).Where(beam => (LivingBeing)lightningCaster.GetValue(beam) == caster).Select(beam => beam.transform)).ToList();

    private static float DrainOf(LivingBeing caster) => caster.Modifiers.Sum(StatKey.Regeneration(AttributeType.CurrentPower));

    private static string BeamsNow(LivingBeing caster) =>
        $"{BeamsOf(caster).Count} beams ({string.Join(", ", BeamsOf(caster).Select(beam => $"{beam.name} on {beam.parent}"))}), switched on: {string.Join(", ", caster.abilityHandler.ActiveBeams.Select(beam => beam.Name))}, drain {DrainOf(caster):0.##}";

    // What is wrong with the local player's beams right now, or null.
    private static string BeamFault()
    {
        Dictionary<BeamAbility, GameObject> on = (Dictionary<BeamAbility, GameObject>)switchedOn.GetValue(Me.abilityHandler);
        if (BeamsOf(Me).Any(beam => !on.Values.Any(group => group != null && beam.IsChildOf(group.transform)))) return "a beam nobody can switch off";
        if (on.Values.Any(group => group == null)) return "a beam that is gone counts as on";
        if (on.Count > 0 != DrainOf(Me) < 0f) return "the drain doesn't fit";
        return null;
    }

    private static IEnumerator SwitchBeams()
    {
        Ability[] slots = { Ordinary("Beam_Fungi"), Ordinary("Beam_Heat"), Special<Ability>(Element.Psychic), Special<Ability>(Element.Electricity), Special<Ability>(Element.Plant), Shot() };
        PlayerAbilityHandler handler = (PlayerAbilityHandler)Me.abilityHandler;
        foreach (Ability ability in slots) SummonSupportEvents.EventDeclarer.PlayerLearnedAbility?.Invoke(ability);
        yield return Seconds(1f);
        for (int i = 0; i < slots.Length; i++)
        {
            handler.SlotAbility(i, slots[i]);
            AbilityModHandler.Instance.RequestModAttribute(slots[i], AbilityModTypes.Cooldown, -(role == "offline" || i > 1 ? 1000f : 2f) * slots[i].Cooldown); // online the beams keep some, which the host checks
        }
        yield return Seconds(1f);
        void Press(int slot) => pressSlot.Invoke(handler, new object[] { slot });

        FieldInfo move = typeof(PlayerMovement).GetField("moveInput", HiddenMember);
        MethodInfo dash = typeof(PlayerMovement).GetMethod("OnUseDash", HiddenMember);
        PlayerMovement movement = Me.GetComponent<PlayerMovement>();
        Ability[] specials = GameCatalog.Current.SpecialEntries.Select(entry => entry.Ability).Where(ability => ability is not BeamAbility).ToArray();
        int seed = System.Environment.TickCount;
        System.Random random = new(seed);
        Log($"SPECIALS beams, seed {seed}");
        Queue<string> history = new();
        int presses = 0, faults = 0, starts = 0, lasted = 0;
        string worst = null;
        for (float until = Time.realtimeSinceStartup + 35f; Time.realtimeSinceStartup < until;)
        {
            int dice = random.Next(100);
            string action;
            bool wasOn = handler.ActiveBeams.Any();
            if (dice < 3) { if (role != "offline") Do("fell caster"); action = "fall"; } // offline it ends the game
            else if (dice < 8) { Do("raise caster"); action = "raise"; }
            else if (dice < 12) { Do("electrify caster"); action = "electrify"; }
            else if (dice < 16) { move.SetValue(movement, Vector2.up); dash.Invoke(movement, new object[] { default(UnityEngine.InputSystem.InputAction.CallbackContext) }); move.SetValue(movement, Vector2.zero); action = "dash"; }
            else if (dice < 20) { handler.SlotAbility(5, specials[random.Next(specials.Length)]); action = $"slot {handler.GetAbilityInSlot(5).Name}"; }
            else if (dice < 48) { Press(0); action = "beam 1"; }
            else if (dice < 60) { Press(1); action = "beam 2"; }
            else if (dice < 65) { Press(3); action = "lightning"; }
            else if (dice < 70) { Press(2); action = "link"; }
            else if (dice < 75) { Press(4); action = "parry"; }
            else if (dice < 80) { Press(5); action = "shot"; }
            else if (dice < 85) { Do("stun caster"); action = "stun"; }
            else if (dice < 90) { Do("empty caster"); action = "empty"; }
            else if (dice < 95) { Do("fill caster"); action = "fill"; }
            else { int a = random.Next(2); handler.SlotAbility(a, slots[1 - a]); handler.SlotAbility(1 - a, slots[a]); handler.SlotAbility(0, slots[0]); handler.SlotAbility(1, slots[1]); action = "slots"; }
            presses++;
            if (!wasOn && handler.ActiveBeams.Any()) starts++;
            history.Enqueue($"{Time.frameCount} {action} ({(handler.ActiveBeams.Any() ? "on" : "off")})");
            if (history.Count > 12) history.Dequeue();
            if (role == "client" && presses % 12 == 0)
            {
                Do("raise caster");
                Do("fill caster");
                yield return Seconds(1.5f);
                Log($"SPECIALS beams on: {BeamsOnAt(Me)}, after {string.Join(" > ", history)}");
                Ask($"compare beams {BeamsOnAt(Me)}");
                yield return Seconds(0.3f);
            }
            for (int wait = random.Next(4) == 0 ? random.Next(20, 60) : random.Next(1, 6); wait > 0; wait--)
            {
                yield return null;
                string fault = BeamFault();
                if (fault == null) { lasted = 0; continue; }
                if (++lasted < 2) continue; // what is destroyed this frame is gone in the next
                faults++;
                worst ??= $"{fault}: {BeamsNow(Me)}, after {string.Join(" > ", history)}";
            }
        }
        Check("a beam that is there can be switched off and costs power", faults == 0 && starts > 5, $"{presses} presses, {starts} starts, {faults} bad frames. {worst}");

        Do("raise caster");
        Do("fill caster");
        yield return Seconds(1f);
        for (int i = 0; i < 2; i++) if (handler.IsToggledOn((BeamAbility)slots[i])) Press(i);
        if (handler.IsToggledOn((BeamAbility)slots[3])) Press(3);
        if (role == "host") yield break; // the client looks at what is left
        yield return Seconds(1f);
        Check("all beams are off", BeamsOf(Me).Count == 0 && !handler.ActiveBeams.Any() && DrainOf(Me) == 0f, BeamsNow(Me));
        if (role != "host") Ask("check beams off");
        yield return Seconds(0.5f);
        HashSet<ParticleSystem> effects = EffectsOn();
        Press(0);
        yield return Seconds(1f);
        Check("the beam is on", BeamsOf(Me).Count > 0 && BeamFault() == null, BeamsNow(Me));
        if (role != "host") Ask("check beam on");
        yield return Seconds(0.5f);
        handler.SlotAbility(0, slots[1]); // at a bench, with the beam on
        yield return Seconds(1f);
        Check("a beam taken off its key goes off", BeamsOf(Me).Count == 0, BeamsNow(Me));
        handler.SlotAbility(0, slots[0]);
        if (handler.IsToggledOn((BeamAbility)slots[0])) Press(0);
        yield return Seconds(1f);
        Check("the beam is off", BeamsOf(Me).Count == 0, BeamsNow(Me));
        yield return Seconds(5.5f); // hit effects last 5 s
        Check("no effect of the beam goes on", !EffectsOn().Except(effects).Any(), string.Join(", ", EffectsOn().Except(effects).Select(system => PathOf(system.transform))));
        if (role != "host") Ask("check beams off");
        yield return Seconds(0.5f);
        if (role != "client" || port > 8100) yield break; // once is enough, without delay
        Ask("host beams");
        for (float until = Time.realtimeSinceStartup + 47f; Time.realtimeSinceStartup < until;) yield return null;
        PlayerStats host = FindObjectsByType<PlayerStats>(FindObjectsSortMode.None).First(player => player != Me);
        Check("none of the host's beams is left here", BeamsOf(host).Count == 0 && !host.abilityHandler.ActiveBeams.Any(), BeamsNow(host));
    }
}
