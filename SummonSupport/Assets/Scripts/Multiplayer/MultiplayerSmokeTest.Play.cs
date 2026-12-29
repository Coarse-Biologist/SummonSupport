using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SummonSupportEvents;
using Unity.Cinemachine;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// -mpPlay: every machine's player plays the first village as a new character would, with its real stats, through a
/// keyboard of the test's own (walking, casting and interacting go through the game's input) and the bench's own buttons:
/// it reads the village's note (the host, or offline), spends its skill point, crafts or upgrades a minion, learns and slots
/// what it can afford, presses "All ready", supports its minions in the storm (orders, heals, and attacks if it knows any),
/// picks up loot, revives the other player, and does so again until every storm is cleared, everyone is down, or
/// -mpPlayMinutes have passed. The host logs who dealt the storm's damage (DAMAGE lines): minions, guards or players. -mpElement is the element it starts with (Heat for the
/// host, Cold for a client), -mpDifficulty (host or offline) the game's difficulty (e.g. Master; Novice if left out). Every machine logs PLAY lines: what its player does and has, and how things stand and move there.
/// -mpCommand: it also sends its minions where it looks every few seconds, with the middle mouse button, and logs and
/// photographs (next to the log) the rings that mark the spot (COMMAND lines).
/// </summary>
public partial class MultiplayerSmokeTest
{
    private static bool play;
    private static float playMinutes = 15f;
    private static Element playElement;

    private static Keyboard keys;
    private static readonly HashSet<Key> held = new();
    private static CinemachineOrbitalFollow orbit;
    private static CinemachineBasicMultiChannelPerlin cameraNoise;
    private static float peakShake; // the camera's strongest shake since the last PLAY line
    private static string goal = "starting";
    private static Vector3? lookAt;
    private static bool partyDown;
    private static int casts, supports, downs, revives, stuckCount;
    private static readonly Dictionary<string, int> problems = new();

    // The keys of slots 2 to 5; the mouse buttons (0 and 1) are not used, so a real mouse can't get in the way.
    private static readonly Key[] SlotKeys = { Key.None, Key.None, Key.Digit1, Key.Q, Key.E, Key.F };
    private const int HealSlot = 5;
    private const int SupportSlot = 4;

    private static PlayerStats Me => PlayerStats.Instance;

    private static void ReadPlayArguments(string[] args)
    {
        play = args.Contains("-mpPlay");
        if (!play) return;
        string minutes = ArgValue(args, "-mpPlayMinutes");
        if (!string.IsNullOrEmpty(minutes)) float.TryParse(minutes, out playMinutes);
        playElement = Enum.TryParse(ArgValue(args, "-mpElement"), out Element element) ? element : role == "client" ? Element.Cold : Element.Heat;
        if (role != "client" && Enum.TryParse(ArgValue(args, "-mpDifficulty"), out Difficulty difficulty)) GameSession.Begin(GameSession.NoSlot, difficulty, null);
        CharacterSelection.Confirm(new CharacterCreationData($"{role} {playElement}", playElement));
    }

    private IEnumerator PlayTheVillage(NetworkManager nm)
    {
        Application.logMessageReceived += CountProblems;
        EventDeclarer.PlayerDead?.AddListener(_ => partyDown = true);
        // Offline a level up opens the pause menu: this player reads it and resumes.
        EventDeclarer.PlayerLevelUp?.AddListener(_ => { if (role == "offline") StartCoroutine(ResumeAfterLevelUp()); });
        if (role == "offline") SceneManager.LoadScene(scene);
        else if (role == "host")
        {
            nm.StartHost();
            yield return new WaitForSecondsRealtime(3f);
            nm.SceneManager.LoadScene(scene, LoadSceneMode.Single);
        }
        else
        {
            yield return new WaitForSecondsRealtime(clientDelay);
            nm.StartClient();
        }

        while (Me == null || VillageStorms.Instance == null || PartyLessons.Instance == null || FindFirstObjectByType<AlchemyBenchUI>() == null
               || WorldGenerator.Instance == null || WorldGenerator.Instance.Layout == null || (role == "host" && nm.ConnectedClientsIds.Count < 2))
            yield return new WaitForSecondsRealtime(0.5f);
        yield return new WaitForSecondsRealtime(6f);

        // Clients have no NavMesh (the host runs the creatures), but the test player finds its way by it.
        if (role == "client")
        {
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var built = (System.Collections.IDictionary)typeof(WorldGenerator).GetField("builtVillages", hidden).GetValue(WorldGenerator.Instance);
            foreach (object village in built.Values)
                yield return typeof(WorldGenerator).GetMethod("BuildNavMeshAsync", hidden).Invoke(WorldGenerator.Instance, new[] { village });
        }

        // A keyboard of the test's own, heard though the window isn't in front.
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        keys = InputSystem.AddDevice<Keyboard>("SmokeKeyboard");
        orbit = FindFirstObjectByType<CinemachineOrbitalFollow>();
        cameraNoise = FindFirstObjectByType<CinemachineBasicMultiChannelPerlin>();
        if (orbit.TryGetComponent(out CinemachineInputAxisController mouseLook)) Destroy(mouseLook);

        Log($"PLAY new character: {Me.Name} level={Me.Progression.CurrentLevel} skillPoints={Me.Progression.SkillPoints} hp={Me.MaxHP:F0} power={Me.MaxPower:F0} {Potential()} " +
            $"knowledge={AlchemyInventory.Local.GetElementalKnowledge(playElement)} affinity={Me.GetAffinity(playElement):F0} minions={AlchemyHandler.Instance.activeMinions.Count} abilities=[{Known()}]");
        StartCoroutine(PlayStatus());
        if (Environment.GetCommandLineArgs().Contains("-mpCommand")) StartCoroutine(CommandMinions());
        if (NetworkSession.IsAuthority)
        {
            CombatStatHandler.HitDealt += CountHit;
            EventDeclarer.EnemyDefeated?.AddListener(NoteDefeat);
            StartCoroutine(CountOtherLosses());
        }

        // The note teaches the whole party.
        LoreNote note = FindObjectsByType<LoreNote>(FindObjectsSortMode.None).FirstOrDefault(n => n.Place.IsFirstOfGame);
        if (role != "client" && note != null)
        {
            yield return WalkTo(() => note.transform.position, 1.2f, 40f, "to the note");
            yield return Hold(Key.Z, 0.3f);
        }
        for (float wait = 0f; !KnowsAKind() && wait < 60f; wait += 0.5f) yield return new WaitForSecondsRealtime(0.5f);
        Log($"PLAY {NotesStatus()}");

        float end = Time.realtimeSinceStartup + playMinutes * 60f;
        bool begun = false;
        int storm = 0;
        while (Time.realtimeSinceStartup < end && !partyDown)
        {
            if (VillageStorms.Instance.CountingDown)
            {
                begun = true;
                storm++;
                yield return UseTheBench(storm);
                for (float wait = 0f; VillageStorms.Instance.CountingDown && wait < 90f; wait += 0.25f) yield return new WaitForSecondsRealtime(0.25f);
                if (VillageStorms.Instance.CountingDown) Log("PLAY FAIL the storm did not come though this player was ready");
            }
            else if (begun && GateDoor(WorldGenerator.Instance, onward: true, arena: false) is DoorHandler gate && !gate.Locked)
            {
                Log($"PLAY every storm is cleared after {storm}");
                break;
            }
            else yield return FightTheStorm(storm, end);
        }
        Press();
        goal = "done";
        Log($"PLAY RESULT storms={storm} partyDown={partyDown} level={Me.Progression.CurrentLevel} xp={Me.Progression.CurrentXP:F0}/{Me.Progression.MaxXP:F0} skillPoints={Me.Progression.SkillPoints} {Potential()} " +
            $"casts={casts} supports={supports} timesDown={downs} revivedOthers={revives} stuck={stuckCount} villagersDead={VillagerStats.All.Count(v => v.Dead)}/{VillagerStats.All.Count} guardsDown={GuardStats.All.Count(g => g.Dead)}/{GuardStats.All.Count}");
        foreach (KeyValuePair<string, int> problem in problems.OrderByDescending(p => p.Value)) Log($"PLAY PROBLEM x{problem.Value} {problem.Key}");
        // The host stays a little, so a client ends by itself.
        yield return new WaitForSecondsRealtime(role == "host" ? 15f : 5f);
    }

    private static IEnumerator ResumeAfterLevelUp()
    {
        yield return new WaitForSecondsRealtime(2f);
        PauseGameHandler.RequestPauseMenu(false);
        Log($"PLAY levelled up to {Me.Progression.CurrentLevel}: timeScale after Resume={Time.timeScale}");
    }

    #region At the bench
    private IEnumerator UseTheBench(int visit)
    {
        AlchemyBenchUI bench = Nearest(FindObjectsByType<AlchemyBenchUI>(FindObjectsSortMode.None), Me.transform.position);
        yield return ReviveMinions();
        yield return CollectLoot(45f);
        yield return WalkTo(() => bench.transform.position, 2.2f, 60f, "to the bench");
        for (int tries = 0; !bench.InUse && tries < 5; tries++) yield return Hold(Key.Z, 0.3f);
        if (!bench.InUse)
        {
            Log($"PLAY FAIL could not use the bench from {Vector3.Distance(Me.transform.position, bench.transform.position):F1} m; ready anyway. In reach: {InReach()}");
            VillageStorms.Instance.ReadyUp();
            yield break;
        }
        goal = "at the bench";
        yield return new WaitForSecondsRealtime(6f); // reading; the PLAY lines show how the rest of the world goes on

        if (Me.Progression.SkillPoints > 0)
        {
            yield return Click("Player");
            yield return Click("+1 Power per second");
            yield return Click("Confirm");
            Log($"PLAY bench: {BenchText()}");
        }
        yield return Click("Minions");
        yield return AlchemyHandler.Instance.HasRoomForMinion ? CraftMinion() : UpgradeMinion();
        yield return Click("Back"); // of the screen
        yield return Click("Back"); // of the minion menu
        yield return Click("Abilities");
        yield return Click("Concoct");
        if (visit == 1) Log($"PLAY bench offers: {string.Join(", ", ButtonTexts().Where(t => GameCatalog.Current.CraftableAbilities().Any(a => a.Name == t)))}");
        while (WantedAbility() is Ability wanted)
        {
            yield return Click(wanted.Name);
            yield return Click("Confirm");
            Log($"PLAY bench: {BenchText()}");
            if (!Me.abilityHandler.Abilities.Contains(wanted)) break;
        }
        SlotWhatIKnow();
        yield return Click("Back");
        yield return Click("Back");
        ScreenShot($"bench{visit}");
        yield return new WaitForSecondsRealtime(0.5f);
        // Everyone's power is spent before the first storm, so its restoring shows.
        if (visit == 1 && NetworkSession.IsAuthority) foreach (LivingBeing defender in Defenders()) defender.SetAttribute(AttributeType.CurrentPower, 5f);
        yield return new WaitForSecondsRealtime(1f);
        Log($"PLAY power before storm {visit}: {PowerOfDefenders()}");
        yield return Click("All ready");
        Log($"PLAY said ready for storm {visit}: atBench={bench.InUse} timeScale={Time.timeScale}");
        for (float wait = 0f; wait < 60f && Me.GetPoolShare(AttributeType.CurrentPower) < 0.95f; wait += Time.unscaledDeltaTime) yield return null;
        yield return new WaitForSecondsRealtime(0.5f);
        ScreenShot($"power{visit}");
        Log($"PLAY power restored for storm {visit}: {PowerOfDefenders()}");
    }

    private static IEnumerable<LivingBeing> Defenders() =>
        FindObjectsByType<LivingBeing>(FindObjectsSortMode.InstanceID).Where(b => !b.Dead && b is (PlayerStats or MinionStats or GuardStats));

    private static string PowerOfDefenders() =>
        string.Join(" ", Defenders().Select(b => $"{b.GetType().Name}={b.GetAttribute(AttributeType.CurrentPower):F0}/{b.GetAttribute(AttributeType.MaxPower):F0}"));

    // A new minion from all the organs and ether, and the least core power, which the abilities need.
    private static IEnumerator CraftMinion()
    {
        yield return Click("Craft");
        yield return AddParts(0.1f);
        yield return Click("Confirm");
        Log($"PLAY bench craft: {BenchText()}");
    }

    // The organs, the ether and half the core power go into the weakest minion.
    private static IEnumerator UpgradeMinion()
    {
        yield return Click("Upgrade");
        MinionStats weakest = AlchemyHandler.Instance.activeMinions.Where(m => m != null && !m.Dead).OrderBy(m => m.MaxHP).FirstOrDefault();
        if (weakest == null) yield break;
        yield return Click($"Upgrade {AlchemyHandler.LabelOf(weakest)}");
        yield return AddParts(0.5f);
        yield return Click("Confirm");
        Log($"PLAY bench upgrade: {BenchText()} ({weakest.Name}: hp={weakest.MaxHP:F0} power={weakest.MaxPower:F0} {playElement}={weakest.GetAffinity(playElement)})");
    }

    private static IEnumerator AddParts(float coreShare)
    {
        foreach (CraftingPotential part in (CraftingPotential[])Enum.GetValues(typeof(CraftingPotential)))
        {
            int have = AlchemyInventory.Local.GetCraftingPotential(part);
            int use = part == CraftingPotential.CorePower ? Mathf.Max(AlchemyHandler.PotentialStep, Mathf.RoundToInt(have * coreShare)) : have;
            for (int added = AlchemyHandler.PotentialStep; added <= use && added <= have; added += AlchemyHandler.PotentialStep) yield return Click(GeneralFunctions.GetCleanEnumString(part), 0.05f);
        }
        Toggle element = UI_DocHandler.Instance.ui.rootVisualElement.Q("CraftingUI").Query<Toggle>().ToList().FirstOrDefault(t => t.text == playElement.ToString());
        if (element == null) Log($"PLAY FAIL the bench offers no {playElement} for the minion");
        else element.value = true;
        yield return new WaitForSecondsRealtime(0.2f);
    }

    // The dearest attack this player can afford, else a heal it doesn't have; null if nothing (or nothing is offered).
    private static Ability WantedAbility()
    {
        HashSet<string> offered = ButtonTexts().ToHashSet();
        int core = AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower);
        return GameCatalog.Current.CraftableAbilities()
            .Where(a => offered.Contains(a.Name) && !Me.abilityHandler.Abilities.Contains(a) && Ability.GetCoreCraftingCost(a) <= core && a is not DashAbility)
            .OrderByDescending(a => a.AbilityTypeTag == AbilityTypeTag.DebuffsTarget).ThenByDescending(Ability.GetCoreCraftingCost)
            .FirstOrDefault(a => a.AbilityTypeTag == AbilityTypeTag.DebuffsTarget || !Me.abilityHandler.Abilities.Any(k => k.Category == a.Category && k.AbilityTypeTag != AbilityTypeTag.DebuffsTarget));
    }

    // First-Aid on F, another support ability on E, attacks on 1 and Q (as the Set Slot screen does it).
    private static void SlotWhatIKnow()
    {
        List<Ability> known = Me.abilityHandler.Abilities;
        Ability[] support = known.Where(a => a.AbilityTypeTag != AbilityTypeTag.DebuffsTarget).ToArray();
        if (support.Length > 0) EventDeclarer.SlotChanged?.Invoke(HealSlot, support[0]);
        if (support.Length > 1) EventDeclarer.SlotChanged?.Invoke(SupportSlot, support[^1]);
        int slot = 2;
        foreach (Ability attack in known.Where(a => a.AbilityTypeTag == AbilityTypeTag.DebuffsTarget).OrderByDescending(Ability.GetCoreCraftingCost))
        {
            if (slot >= SupportSlot) break;
            EventDeclarer.SlotChanged?.Invoke(slot++, attack);
        }
        Log($"PLAY slots: {string.Join(", ", Me.abilityHandler.SlottedAbilities.Where(s => s.ability != null).Select(s => $"{s.slot}={s.ability.Name}"))}");
    }

    private static List<Button> Buttons() => UI_DocHandler.Instance.ui.rootVisualElement.Q("CraftingUI").Query<Button>().ToList();
    private static IEnumerable<string> ButtonTexts() => Buttons().Select(b => b.text);
    private static string BenchText() => UI_DocHandler.Instance.ui.rootVisualElement.Q("CraftingUI").Q<Label>("CraftingResults")?.text.Replace("\n", " | ");

    // Presses a bench button as a controller or the Enter key does.
    private static IEnumerator Click(string text, float wait = 0.4f)
    {
        Button button = Buttons().LastOrDefault(b => b.text == text) ?? Buttons().LastOrDefault(b => b.text.StartsWith(text));
        if (button == null) Log($"PLAY FAIL no button '{text}' among [{string.Join(", ", ButtonTexts())}]");
        else
        {
            using NavigationSubmitEvent submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }
        yield return new WaitForSecondsRealtime(wait);
    }
    #endregion

    #region Fighting
    private IEnumerator FightTheStorm(int storm, float end)
    {
        float start = Time.realtimeSinceStartup;
        bool wasDown = false;
        bool pictured = false;
        Vector3 center = WorldGenerator.Instance.Layout.Villages[0].Center;
        float nextStrafe = 0f;
        Key strafe = Key.None;
        float nextOrder = 0f;
        while (!VillageStorms.Instance.CountingDown && Time.realtimeSinceStartup < end && !partyDown
               && GateDoor(WorldGenerator.Instance, onward: true, arena: false) is DoorHandler gate && gate.Locked)
        {
            yield return null;
            if (Me.Dead)
            {
                if (!wasDown)
                {
                    downs++;
                    Log($"PLAY down after {Time.realtimeSinceStartup - start:F0}s of storm {storm}");
                }
                wasDown = true;
                goal = "down";
                Press();
                continue;
            }
            if (wasDown) Log($"PLAY back up with {Me.GetAttribute(AttributeType.CurrentHitpoints):F0} hp");
            wasDown = false;

            PlayerStats downed = FindObjectsByType<PlayerStats>(FindObjectsSortMode.None).FirstOrDefault(p => p != Me && p.Dead);
            if (downed != null)
            {
                yield return WalkTo(() => downed.transform.position, 1.5f, 15f, "to revive");
                goal = "reviving";
                Press(Key.Z);
                for (float wait = 0f; wait < 7f && downed != null && downed.Dead && !Me.Dead; wait += Time.unscaledDeltaTime) yield return null;
                if (downed != null && !downed.Dead)
                {
                    revives++;
                    Log($"PLAY revived {downed.Name}");
                }
                continue;
            }

            Vector3 here = Me.transform.position;
            EnemyStats enemy = Enemies().OrderBy(e => Vector3.Distance(e.transform.position, here)).FirstOrDefault();
            float distance = enemy != null ? Vector3.Distance(enemy.transform.position, here) : float.MaxValue;
            Ability[] attacks = Enumerable.Range(2, SupportSlot - 2).Select(s => Me.abilityHandler.GetAbilityInSlot(s)).ToArray();
            bool melee = attacks.Any(a => a != null) && attacks.All(a => a == null || a.Category == AbilityCategory.Melee);
            float reach = melee ? 3f : 16f;
            if (enemy == null || distance > 45f)
            {
                // Nothing near: wait where the storm comes to, or go out to what is left once it stays away.
                bool longWait = Time.realtimeSinceStartup - start > 60f;
                Vector3 destination = enemy != null && longWait ? enemy.transform.position : center + Vector3.right * 5f;
                if (Vector3.Distance(Flat(destination), Flat(here)) > 6f) yield return WalkTo(() => destination, 5f, 4f, enemy != null && longWait ? "out to the enemies" : "to the village centre");
                else
                {
                    goal = "waiting for enemies";
                    Press();
                }
                continue;
            }

            goal = $"fighting {enemy.Name} at {distance:F0} m";
            Vector3 aim = enemy.TryGetComponent(out Collider body) ? body.bounds.center : enemy.transform.position + Vector3.up;
            lookAt = aim;
            if (!pictured && distance < 14f)
            {
                pictured = true;
                ScreenShot($"storm{storm}");
            }
            if (Time.time > nextStrafe)
            {
                nextStrafe = Time.time + UnityEngine.Random.Range(1f, 2.5f);
                strafe = new[] { Key.A, Key.D, Key.None }[UnityEngine.Random.Range(0, 3)];
            }
            HashSet<Key> wanted = new();
            bool blocked = distance > 1.5f && Physics.Linecast(Me.abilityHandler.abilitySpawn.transform.position, aim, out RaycastHit wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                           && wall.collider.GetComponentInParent<LivingBeing>() == null;
            if (blocked)
            {
                yield return WalkTo(() => enemy != null ? enemy.transform.position : here, 1f, 1.5f, "round to an enemy");
                continue;
            }
            if (distance > reach) wanted.Add(Key.W);
            else if (!melee && distance < 7f) wanted.Add(Key.S);
            if (strafe != Key.None && !melee) wanted.Add(strafe);

            // One tap at a time, once it faces the enemy.
            bool facing = Vector3.Angle(Flat(Me.transform.forward), Flat(aim - here)) < 6f;
            if (Me.GetPoolShare(AttributeType.CurrentHitpoints) < 0.6f && CanCast(HealSlot)) yield return Tap(HealSlot, wanted);
            else if (HurtAlly(here) is LivingBeing hurt && (CanCast(SupportSlot) || CanCast(HealSlot)))
            {
                // Turn to the ally and support it.
                goal = $"supporting {hurt.Name}";
                Press();
                for (float turning = 0f; turning < 0.6f && hurt != null; turning += Time.deltaTime)
                {
                    lookAt = hurt.transform.position + Vector3.up;
                    if (Vector3.Angle(Flat(Me.transform.forward), Flat(hurt.transform.position - Me.transform.position)) < 6f) break;
                    yield return null;
                }
                float before = hurt != null ? hurt.GetAttribute(AttributeType.CurrentHitpoints) : 0f;
                yield return Tap(CanCast(SupportSlot) ? SupportSlot : HealSlot, wanted);
                supports++;
                yield return new WaitForSeconds(0.5f);
                if (hurt != null && supports <= 12) Log($"PLAY supported {hurt.Name}: hp {before:F0} -> {hurt.GetAttribute(AttributeType.CurrentHitpoints):F0}");
                continue;
            }
            else if (Time.time > nextOrder && distance < 20f && facing && AlchemyHandler.Instance.activeMinions.Count > 0)
            {
                nextOrder = Time.time + 6f;
                wanted.Add(Key.C);
            }
            else if (facing)
                for (int slot = 2; slot < SupportSlot; slot++)
                    if (CanCast(slot) && distance <= Mathf.Max(2.5f, Me.abilityHandler.GetAbilityInSlot(slot).Range))
                    {
                        yield return Tap(slot, wanted);
                        break;
                    }
            Press(wanted.ToArray());
        }
        Press();
        lookAt = null;
        LogDamage(storm, Time.realtimeSinceStartup - start);
        Log($"PLAY storm {storm} over for this player after {Time.realtimeSinceStartup - start:F0}s: hp={Me.GetAttribute(AttributeType.CurrentHitpoints):F0} power={Me.GetAttribute(AttributeType.CurrentPower):F0} casts={casts} level={Me.Progression.CurrentLevel}");
    }

    // The worst hurt minion or player near this one.
    private static LivingBeing HurtAlly(Vector3 here) =>
        FindObjectsByType<LivingBeing>(FindObjectsSortMode.None)
            .Where(b => b != Me && !b.Dead && (b is MinionStats || b is PlayerStats) && b.GetPoolShare(AttributeType.CurrentHitpoints) < 0.7f && Vector3.Distance(b.transform.position, here) < 18f)
            .OrderBy(b => b.GetPoolShare(AttributeType.CurrentHitpoints)).FirstOrDefault();

    private static IEnumerable<EnemyStats> Enemies() => FindObjectsByType<EnemyStats>(FindObjectsSortMode.None).Where(e => e is not BossStats && !e.Dead);

    private static float[] lastTap = new float[SlotKeys.Length];
    private static bool CanCast(int slot)
    {
        Ability ability = Me.abilityHandler.GetAbilityInSlot(slot);
        if (ability == null || Time.time < lastTap[slot] + Mathf.Max(0.8f, ability.Cooldown)) return false;
        if (ability is BeamAbility beam && Me.abilityHandler.ActiveBeams.Contains(beam)) return false;
        return Me.abilityHandler.HasPowerFor(ability);
    }

    private static IEnumerator Tap(int slot, HashSet<Key> also)
    {
        lastTap[slot] = Time.time;
        casts++;
        Press(also.Append(SlotKeys[slot]).ToArray());
        yield return null;
        yield return null;
        Press(also.ToArray());
    }

    private static IEnumerator ReviveMinions()
    {
        foreach (MinionStats minion in AlchemyHandler.Instance.activeMinions.Where(m => m != null && m.Dead).ToArray())
        {
            yield return WalkTo(() => minion != null ? minion.transform.position : Me.transform.position, 1.2f, 25f, "to a fallen minion");
            goal = "reviving a minion";
            Press(Key.Z);
            for (float wait = 0f; wait < 7f && minion != null && minion.Dead && VillageStorms.Instance.CountingDown; wait += Time.unscaledDeltaTime) yield return null;
            Press();
            Log($"PLAY revived minion {(minion != null ? minion.Name : "gone")}: {(minion != null && !minion.Dead ? "yes" : $"NO, in reach: {InReach()}")}");
        }
    }

    private static IEnumerator CollectLoot(float within)
    {
        HashSet<Component> tried = new();
        for (int i = 0; i < 25; i++)
        {
            Component loot = FindObjectsByType<LootableAlchemyMaterial>(FindObjectsSortMode.None).Cast<Component>()
                .Where(l => !tried.Contains(l) && Vector3.Distance(l.transform.position, Me.transform.position) < within)
                .OrderBy(l => Vector3.Distance(l.transform.position, Me.transform.position)).FirstOrDefault();
            if (loot == null || !VillageStorms.Instance.CountingDown) break;
            tried.Add(loot);
            yield return WalkTo(() => loot != null ? loot.transform.position : Me.transform.position, 0.4f, 6f, "to loot");
            if (loot != null)
            {
                yield return new WaitForSecondsRealtime(0.4f); // online the host answers
                if (loot != null) Log($"PLAY FAIL loot {loot.name} not picked up from {Vector3.Distance(loot.transform.position, Me.transform.position):F1} m (height {loot.transform.position.y - Me.transform.position.y:F1})");
            }
        }
        if (tried.Count > 0) Log($"PLAY went for {tried.Count} loot: {Potential()}");
    }
    #endregion

    #region Moving
    // Walks by the NavMesh with W held, looking where it goes, until within reach (or the time is up).
    private static IEnumerator WalkTo(Func<Vector3> destination, float reach, float seconds, string why)
    {
        goal = why;
        NavMeshPath path = new();
        float start = Time.realtimeSinceStartup;
        float replan = 0f;
        Vector3 stuckFrom = Me.transform.position;
        float stuckSince = start;
        Vector3 next = destination();
        while (Time.realtimeSinceStartup - start < seconds && !Me.Dead)
        {
            Vector3 here = Me.transform.position;
            if (Vector3.Distance(Flat(here), Flat(destination())) <= reach) break;
            if (Time.realtimeSinceStartup > replan)
            {
                replan = Time.realtimeSinceStartup + 0.4f;
                next = destination();
                if (NavMesh.SamplePosition(here, out NavMeshHit from, 4f, NavMesh.AllAreas) && NavMesh.SamplePosition(next, out NavMeshHit to, 6f, NavMesh.AllAreas)
                    && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path))
                    foreach (Vector3 corner in path.corners.Skip(1))
                        if (Vector3.Distance(Flat(corner), Flat(here)) > 0.7f)
                        {
                            next = corner;
                            break;
                        }
            }
            lookAt = new Vector3(next.x, here.y + 1f, next.z);
            bool facing = Vector3.Angle(Flat(Me.transform.forward), Flat(next - here)) < 25f;
            if (facing) Press(Key.W);
            else Press();
            if (Vector3.Distance(here, stuckFrom) > 0.5f)
            {
                stuckFrom = here;
                stuckSince = Time.realtimeSinceStartup;
            }
            else if (Time.realtimeSinceStartup - stuckSince > 3f)
            {
                stuckCount++;
                if (stuckCount <= 10) Log($"PLAY stuck at {here:F1} going {why} ({Vector3.Distance(here, destination()):F1} m to go)");
                Press(Key.S, UnityEngine.Random.value < 0.5f ? Key.A : Key.D);
                yield return new WaitForSecondsRealtime(0.6f);
                stuckSince = Time.realtimeSinceStartup;
            }
            yield return null;
        }
        Press();
        lookAt = null;
    }

    private static IEnumerator Hold(Key key, float seconds)
    {
        Press(key);
        yield return new WaitForSecondsRealtime(seconds);
        Press();
        yield return new WaitForSecondsRealtime(0.3f);
    }

    // Holds down exactly these keys.
    private static void Press(params Key[] pressed)
    {
        if (keys == null || held.SetEquals(pressed)) return;
        held.Clear();
        held.UnionWith(pressed);
        InputSystem.QueueStateEvent(keys, new KeyboardState(pressed));
    }

    private IEnumerator CommandMinions()
    {
        Mouse mouse = InputSystem.AddDevice<Mouse>("SmokeMouse");
        for (int order = 1; ; order++)
        {
            yield return new WaitForSecondsRealtime(3f);
            if (Me == null || Me.Dead) continue;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Middle));
            yield return new WaitForSecondsRealtime(0.15f);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            GameObject marker = GameObject.Find("VFX_CommandMarker"); // finds active ones only
            if (order <= 40) ScreenCapture.CaptureScreenshot($"{System.IO.Path.ChangeExtension(logPath, null)}-command{order}.png");
            Vector3 first = marker != null ? marker.transform.position : default;
            LivingBeing marked = marker == null ? null : FindObjectsByType<EnemyStats>(FindObjectsSortMode.None).OrderBy(e => (Flat(e.transform.position - first)).sqrMagnitude).FirstOrDefault();
            bool onEnemy = marked != null && Flat(marked.transform.position - first).magnitude < 0.3f;
            yield return new WaitForSecondsRealtime(0.6f);
            string follows = marker != null && marker.activeInHierarchy && onEnemy && marked != null
                ? $"on {marked.Name}, which moved {Flat(marked.transform.position - first).magnitude:F1} m, rings {Flat(marker.transform.position - marked.transform.position).magnitude:F2} m from it" : onEnemy ? "on an enemy, since gone" : "on a spot";
            Log($"COMMAND {order} minions={AlchemyHandler.Instance.activeMinions.Count(m => m != null && !m.Dead)} " + (marker == null ? "no rings" : $"rings at {first} {follows}"));
        }
    }

    // Turns the camera, as the mouse would, until its middle is on what the player looks at.
    private void LateUpdate()
    {
        if (cameraNoise != null) peakShake = Mathf.Max(peakShake, cameraNoise.AmplitudeGain);
        if (!play || orbit == null || !lookAt.HasValue || Camera.main == null || Me == null || Time.timeScale == 0f) return;
        Transform view = Camera.main.transform;
        Vector3 toTarget = lookAt.Value - view.position;
        // From the player for the turn (the camera is behind it), from the camera for the height.
        float yaw = Mathf.DeltaAngle(view.eulerAngles.y, Quaternion.LookRotation(Flat(lookAt.Value - Me.transform.position) + Vector3.forward * 0.001f).eulerAngles.y);
        float turn = Mathf.Clamp(yaw, -360f * Time.deltaTime, 360f * Time.deltaTime);
        orbit.HorizontalAxis.Value = orbit.HorizontalAxis.ClampValue(orbit.HorizontalAxis.Value + turn);
        float pitch = Mathf.DeltaAngle(view.eulerAngles.x, Quaternion.LookRotation(toTarget).eulerAngles.x);
        orbit.VerticalAxis.Value = orbit.VerticalAxis.ClampValue(orbit.VerticalAxis.Value + Mathf.Clamp(pitch, -40f * Time.deltaTime, 40f * Time.deltaTime));
    }
    #endregion

    #region Damage
    // Host or offline: what each side dealt in hits since the last storm, and what else enemies lost (damage over time, pools).
    private static readonly Dictionary<string, float> dealtBy = new();
    private static readonly Dictionary<string, float> tookBy = new();
    private static readonly Dictionary<string, int> defeatsBy = new();
    private static readonly Dictionary<LivingBeing, string> lastHitBy = new();
    private static readonly Dictionary<EnemyStats, float> enemyHitpoints = new();
    private static float enemyLoss, defeatedHitpoints;

    private static void CountHit(LivingBeing caster, LivingBeing target, float dealt)
    {
        if (target is EnemyStats)
        {
            string side = Side(caster);
            dealtBy[side] = dealtBy.GetValueOrDefault(side) + dealt;
            lastHitBy[target] = side;
        }
        else if (caster is EnemyStats) tookBy[Side(target)] = tookBy.GetValueOrDefault(Side(target)) + dealt;
    }

    private static string Side(LivingBeing being) => being == null ? "nobody" : being is PlayerStats ? $"player:{being.Name}" : being.GetType().Name;

    // A being falls inside its last hit, before that hit is told of, so its defeat is counted a frame later (CountOtherLosses).
    private static readonly List<LivingBeing> fallen = new();
    private static void NoteDefeat(LivingBeing enemy) => fallen.Add(enemy);

    private static void CountDefeat(LivingBeing enemy)
    {
        string side = lastHitBy.GetValueOrDefault(enemy, "no hit");
        defeatsBy[side] = defeatsBy.GetValueOrDefault(side) + 1;
        defeatedHitpoints += enemy.MaxHP;
    }

    private static IEnumerator CountOtherLosses()
    {
        while (true)
        {
            yield return null;
            foreach (LivingBeing enemy in fallen) CountDefeat(enemy);
            fallen.Clear();
            foreach (EnemyStats enemy in FindObjectsByType<EnemyStats>(FindObjectsSortMode.None))
            {
                float now = enemy.GetAttribute(AttributeType.CurrentHitpoints);
                if (enemyHitpoints.TryGetValue(enemy, out float before) && now < before) enemyLoss += before - now;
                enemyHitpoints[enemy] = now;
            }
        }
    }

    private static void LogDamage(int storm, float seconds)
    {
        if (!NetworkSession.IsAuthority) return;
        float hits = dealtBy.Values.Sum();
        string Listed(Dictionary<string, float> amounts) => string.Join(" ", amounts.OrderByDescending(d => d.Value).Select(d => $"{d.Key}={d.Value:F0}"));
        Log($"DAMAGE storm {storm} in {seconds:F0}s: hits [{Listed(dealtBy)}] all enemy losses={enemyLoss:F0} (over time and other={Mathf.Max(0f, enemyLoss - hits):F0}) = {enemyLoss / Mathf.Max(1f, seconds):F1} per second; " +
            $"defeated [{string.Join(" ", defeatsBy.Select(d => $"{d.Key}={d.Value}"))}] with {defeatedHitpoints:F0} hp; enemies dealt [{Listed(tookBy)}]");
        dealtBy.Clear();
        tookBy.Clear();
        defeatsBy.Clear();
        enemyLoss = defeatedHitpoints = 0f;
    }
    #endregion

    #region What the logs tell
    // In real time, so it goes on while the game stands still: how far everything here moved tells whether it does.
    private static IEnumerator PlayStatus()
    {
        Dictionary<LivingBeing, Vector3> before = new();
        while (true)
        {
            before.Clear();
            foreach (LivingBeing being in FindObjectsByType<LivingBeing>(FindObjectsSortMode.None)) before[being] = being.transform.position;
            double serverTime = NetworkSession.IsOnline ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;
            yield return new WaitForSecondsRealtime(2f);
            if (Me == null) continue;
            int moved = before.Count(b => b.Key != null && b.Key is not PlayerStats && Vector3.Distance(b.Key.transform.position, b.Value) > 0.05f);
            double serverNow = NetworkSession.IsOnline ? NetworkManager.Singleton.ServerTime.Time : Time.timeAsDouble;
            EnemyStats[] enemies = Enemies().ToArray();
            float nearest = enemies.Length == 0 ? -1f : enemies.Min(e => Vector3.Distance(e.transform.position, Me.transform.position));
            string others = string.Join(" ", FindObjectsByType<PlayerStats>(FindObjectsSortMode.None).Where(p => p != Me).Select(p => $"other[{p.Name} hp={p.GetAttribute(AttributeType.CurrentHitpoints):F0}/{p.MaxHP:F0} power={p.GetAttribute(AttributeType.CurrentPower):F0} dead={p.Dead}]"));
            Log($"PLAY t={Time.realtimeSinceStartup:F0} '{goal}' hp={Me.GetAttribute(AttributeType.CurrentHitpoints):F0}/{Me.MaxHP:F0} power={Me.GetAttribute(AttributeType.CurrentPower):F0}/{Me.MaxPower:F0} level={Me.Progression.CurrentLevel} xp={Me.Progression.CurrentXP:F0} {Potential()} " +
                $"enemies={enemies.Length} nearest={nearest:F0} creaturesMoved={moved}/{before.Count} timeScale={Time.timeScale} shake={peakShake:F2} serverTime+{serverNow - serverTime:F1} pos={Me.transform.position:F0} casts={casts} minions={AlchemyHandler.Instance.activeMinions.Count(m => m != null && !m.Dead)}/{AlchemyHandler.Instance.activeMinions.Count} [{string.Join(" ", AlchemyHandler.Instance.activeMinions.Where(m => m != null).Select(m => $"{(m.Dead ? "down" : $"hp{m.GetAttribute(AttributeType.CurrentHitpoints):F0}/pw{m.GetAttribute(AttributeType.CurrentPower):F0}")}@{Vector3.Distance(m.transform.position, Me.transform.position):F0}m"))}] huntedBy={enemies.Count(e => e.TryGetComponent(out AIStateHandler hunter) && hunter.target == Me)} countdown='{StormCountdownText()}' {others}");
            peakShake = 0f;
        }
    }

    private static string Potential() =>
        $"organs={AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.OrganMass)} core={AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.CorePower)} ether={AlchemyInventory.Local.GetCraftingPotential(CraftingPotential.EtherDensity)}";

    // What the interact key could act on, the last being the one it does.
    private static string InReach() => string.Join(", ", ((System.Collections.IEnumerable)typeof(InteractHandler)
        .GetField("interactablesInRange", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
        .GetValue(Me.GetComponent<InteractHandler>())).Cast<object>().Select(i => i is Component c && c != null ? $"{c.name} ({i.GetType().Name})" : "gone"));

    private static string Known() => string.Join(",", Me.abilityHandler.Abilities.Select(a => a.Name));

    private static bool KnowsAKind() => ((AbilityCategory[])Enum.GetValues(typeof(AbilityCategory))).Any(PartyLessons.CanCraft);

    private static void CountProblems(string message, string stackTrace, LogType type)
    {
        if (type == LogType.Log) return;
        string line = $"{type}: {message.Split('\n')[0]}";
        bool isNew = !problems.TryGetValue(line, out int count);
        problems[line] = count + 1;
        if (isNew && type != LogType.Warning) Log($"PLAY {line} | {stackTrace.Replace("\n", " < ")}");
    }

    private static void ScreenShot(string name) =>
        ScreenCapture.CaptureScreenshot(Path.ChangeExtension(Path.GetFullPath(logPath), $"{name}-{role}.png"));
    #endregion
}
