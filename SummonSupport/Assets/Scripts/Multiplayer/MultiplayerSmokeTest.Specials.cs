using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// -mpSpecials (with a generated world): the offline player or the client learns every special ability from its Formula, then
/// uses each on three enemies that stand still and a minion, and is struck at by an enemy, whose wind-up it sits out, dodges
/// and parries. EFFECT lines say PASS or FAIL as this machine sees it. The host sets the scene and does what only it can (the
/// caster asks it through a file next to its log, so both need -mpLog in the same folder), checks what only it knows, and
/// stops when the client has left. The last line of each counts the failures.
/// -mpPart 1 to 9 does a part of it, so that runs side by side (each pair with its own -mpPort) take a fraction of the time. Parts
/// 4 and 5 are the upgrades (MultiplayerSmokeTest.SpecialUpgrades), 6 and 7 what is thrown and flies (MultiplayerSmokeTest.ThrownSpecials), 8 how auras fit who wears them,
/// 9 how players come by special abilities, and the Formulas for crafting with one ingredient.
/// -mpCreature gives (part of) the name of the enemy to use, if that prefab is loaded; wide ones crowd each other.
/// -mpPhotos (offline) takes the houses away and the pictures from a raised camera beside the scene.
/// </summary>
public partial class MultiplayerSmokeTest
{
    private const float DummyHealth = 90000f;
    private static bool checkSpecials;
    private static string specialsPart, dummyName;
    private static bool takePhotos;
    private static int requestsServed;

    private static string RequestFile => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(logPath)), "specials-requests.txt");

    // Whose abilities are tested: offline the player, else the client.
    private static PlayerStats Caster => role == "offline" ? Me : FindObjectsByType<PlayerStats>(FindObjectsSortMode.None).FirstOrDefault(player => role == "client" ? player == Me : player != Me);

    // In the order they were placed: the middle one first. (Offline they have no network ids, and instance ids count down.)
    private static List<EnemyStats> Dummies => FindObjectsByType<EnemyStats>(FindObjectsSortMode.None)
        .Where(enemy => !enemy.Dead && enemy.GetAttribute(AttributeType.MaxHitpoints) >= DummyHealth - 1f)
        .OrderBy(enemy => enemy.GetComponent<NetworkObject>().NetworkObjectId).ThenByDescending(enemy => enemy.GetInstanceID()).ToList();

    private static MinionStats CastersMinion
    {
        get
        {
            List<MinionStats> minions = new();
            NetworkCreature.CollectMinionsOf(Caster, minions);
            return minions.FirstOrDefault(minion => minion != null && !minion.Dead);
        }
    }

    private static float Health(LivingBeing being) => being.GetAttribute(AttributeType.CurrentHitpoints);
    private static T Special<T>(Element element) where T : Ability => (T)GameCatalog.Current.SpecialEntries.First(entry => entry.Element == element).Ability;

    private IEnumerator CheckSpecials(NetworkManager nm)
    {
        Application.logMessageReceived += (text, trace, type) =>
        {
            if (type == LogType.Exception || (text.StartsWith("Rejected ") && specialsPart != "10")) Check("no errors", false, $"{text} {trace}");
        };
        if (role == "offline") SceneManager.LoadScene(scene);
        else if (role == "host")
        {
            File.Delete(RequestFile);
            nm.StartHost();
            yield return new WaitForSecondsRealtime(3f);
            nm.SceneManager.LoadScene(scene, LoadSceneMode.Single);
        }
        else
        {
            yield return new WaitForSecondsRealtime(clientDelay);
            nm.StartClient();
        }
        while (Caster == null || WorldGenerator.Instance == null || WorldGenerator.Instance.Layout == null || AlchemyHandler.Instance == null) yield return null;
        yield return new WaitForSecondsRealtime(6f);

        if (role == "host") yield return ServeRequests(nm);
        else yield return UseEverySpecial();
        Log($"SPECIALS done, {effectFailures} failures");
        Application.Quit(effectFailures);
    }

    #region What the host does for the caster
    private static void Ask(string request)
    {
        if (role == "offline") Serve(request);
        else
        {
            using FileStream stream = new(RequestFile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            using StreamWriter writer = new(stream);
            writer.Write(request + "\n");
        }
    }

    private static IEnumerator ServeRequests(NetworkManager nm)
    {
        while (nm.ConnectedClientsIds.Count > 1)
        {
            if (File.Exists(RequestFile))
            {
                using FileStream stream = new(RequestFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using StreamReader reader = new(stream);
                string[] requests = reader.ReadToEnd().Split('\n');
                // What follows the last line break is not a whole request yet.
                while (requestsServed < requests.Length - 1) Serve(requests[requestsServed++]);
            }
            if (Caster != null) Caster.SetAttribute(AttributeType.CurrentPower, Caster.GetAttribute(AttributeType.MaxPower));
            yield return null;
        }
    }

    private static void Serve(string request)
    {
        PlayerStats caster = Caster;
        List<EnemyStats> dummies = Dummies;
        if (ServeThrown(request, caster, dummies) || ServeBeams(request, caster))
        {
            Log($"SPECIALS served {request}");
            return;
        }
        switch (request)
        {
            case "dummies": PlaceDummies(caster); break;
            case "heal":
                foreach (LivingBeing being in dummies.Cast<LivingBeing>().Append(caster).Append(CastersMinion))
                    if (being != null) being.SetAttribute(AttributeType.CurrentHitpoints, being.GetAttribute(AttributeType.MaxHitpoints));
                break;
            case "wound":
                foreach (LivingBeing being in dummies.Cast<LivingBeing>().Append(caster).Append(CastersMinion))
                    if (being != null) being.SetAttribute(AttributeType.CurrentHitpoints, being.GetAttribute(AttributeType.MaxHitpoints) / 2f);
                break;
            case "walk": // away from the caster
                NavMeshAgent agent = dummies[0].GetComponent<NavMeshAgent>();
                agent.speed = 6f;
                agent.SetDestination(dummies[0].transform.position + Flat(dummies[0].transform.position - caster.transform.position).normalized * 12f);
                break;
            case "back":
                dummies[0].GetComponent<NavMeshAgent>().ResetPath();
                dummies[0].GetComponent<AIStateHandler>().Teleport(dummyPlace);
                break;
            case "check pollution":
                string[] wearers = FindObjectsByType<Aura>(FindObjectsSortMode.None).Select(aura => aura.GetComponentInParent<LivingBeing>()).Where(being => being != null).Select(being => being.name + being.GetInstanceID()).ToArray();
                Check("one aura for each ally", wearers.Length > 0 && wearers.Distinct().Count() == wearers.Length, string.Join(", ", wearers));
                break;
            case "poison 100": caster.SetAffinity(Element.Poison, 100); break;
            case "poison 200": caster.SetAffinity(Element.Poison, 200); break;
            case "minion among the dummies":
                CastersMinion.SetAffinity(Element.Poison, 0);
                CastersMinion.GetComponent<AIStateHandler>().Teleport(dummyPlace + Flat(caster.transform.position - dummyPlace).normalized * 2f);
                break;
            case "minion by the dummies":
                CastersMinion.GetComponent<AIStateHandler>().Teleport(dummyPlace + Flat(caster.transform.position - dummyPlace).normalized * 4f);
                break;
            case "minion beside the aim": // nearer to the line of the aim than the second enemy
                Vector3 towards = Flat(caster.transform.position - dummyPlace).normalized;
                CastersMinion.GetComponent<AIStateHandler>().Teleport(dummyPlace + towards * 1.5f + Vector3.Cross(Vector3.up, towards) * 0.8f);
                break;
            case "check tethers":
                int tethers = FindObjectsByType<Tether>(FindObjectsSortMode.None).Length;
                Check("as many tethers here too", tethers == 2 && Tether.SharerOf(CastersMinion, out _) == null, $"{tethers} tethers");
                break;
            case "check still parrying": Check("a longer parry", caster.Modifiers.Sum(StatKey.Combat(CombatStat.DamageReflected)) > 0f, ""); break;
            case "hurt minion":
                MinionStats hurt = CastersMinion;
                foreach (LivingBeing being in new LivingBeing[] { hurt, caster }) being.SetAttribute(AttributeType.Overshield, 0f);
                Ability hit = SlashOf(dummies[0]);
                float minionBefore = Health(hurt), casterBefore = Health(caster);
                CombatStatHandler.HandleEffectPackage(hit, dummies[0], hurt, hit.TargetEffects);
                float minionTook = minionBefore - Health(hurt), casterTook = casterBefore - Health(caster);
                Check("tether shares an ally's hit", minionTook > 0 && casterTook > 0, $"minion took {minionTook:0.#}, caster {casterTook:0.#}");
                break;
            case "strike":
                dummies[0].SetAttribute(AttributeType.CurrentPower, dummies[0].GetAttribute(AttributeType.MaxPower)); // however often it is asked to
                dummies[0].GetComponent<CreatureAbilityHandler>().UseAbility(caster, SlashOf(dummies[0]));
                break;
            case "check overcharge":
                MinionStats charged = CastersMinion;
                Ability slash = GameCatalog.Current.defaultAttack;
                float changed = charged.abilityHandler.GetCooldownDuration(slash);
                CheckNear("overcharged cooldown", charged.Modifiers.Apply(StatKey.Combat(CombatStat.AbilityCooldown), 1f), 0.6f);
                CheckNear("overcharged ability's cooldown", changed, slash.Cooldown * 0.6f);
                CheckNear("overcharged pauses", charged.Modifiers.Percent(StatKey.Movement(MovementAttributes.AttackSpeed)), 1f / 0.6f - 1f);
                break;
            case "fell minion": CombatStatHandler.TakeEnvironmentalDamage(CastersMinion, Element.None, 1000000f); break;
            case "check no phoenix boost": CheckNear("no phoenix boost", CastersMinion.Modifiers.Percent(StatKey.Movement(MovementAttributes.MovementSpeed)), 0f); break;
            case "check phoenix boost":
                MinionStats boosted = CastersMinion;
                CheckNear("phoenix speed", boosted.Modifiers.Percent(StatKey.Movement(MovementAttributes.MovementSpeed)), 0.4f);
                float with = Effect(SlashOf(dummies[0]), boosted, dummies[0]);
                boosted.Modifiers.RemoveSource(Special<PhoenixAbility>(Element.Heat));
                CheckNear("phoenix damage", with, Effect(SlashOf(dummies[0]), boosted, dummies[0]) * 1.3f);
                break;
            case "check chain off": Check("chain lightning is off here too", FindFirstObjectByType<ChainLightning>() == null, ""); break;
            case "check swap":
                Check("the caster stays where it swapped to, here too", Vector3.Distance(caster.transform.position, swapSpot) < 2.5f, $"{Vector3.Distance(caster.transform.position, swapSpot):0.0} m from it");
                break;
            case "swap spot enemy": swapSpot = dummies[0].transform.position; break;
            case "swap spot minion": swapSpot = CastersMinion.transform.position; break;
            case "check link": Check("linked here too", caster.abilityHandler.Link == CastersMinion, $"{caster.abilityHandler.Link}"); break;
            case "check no link": Check("link is over here too", caster.abilityHandler.Link == null, $"{caster.abilityHandler.Link}"); break;
        }
        Log($"SPECIALS served {request}");
    }

    // An attack that hurts and that is an enemy's: its melee.
    private static Ability SlashOf(EnemyStats enemy) => GameCatalog.Current.Abilities.First(ability => ability.name == "Slash_Enemy");

    // Three in a row, 7 m from the caster, where it can see them and walk to them.
    private static void PlaceDummies(PlayerStats caster)
    {
        GameObject prefab = FindObjectsByType<SpawnLocationInfo>(FindObjectsSortMode.None).SelectMany(point => point.Creatures).First(creature => creature != null);
        if (!string.IsNullOrEmpty(dummyName))
        {
            EnemyStats wanted = Resources.FindObjectsOfTypeAll<EnemyStats>().FirstOrDefault(enemy => !enemy.gameObject.scene.IsValid() && enemy.name.Contains(dummyName));
            if (wanted != null) prefab = wanted.gameObject;
        }
        Vector3 at = caster.transform.position, direction = caster.transform.forward;
        for (int i = 0; i < 24; i++)
        {
            Vector3 way = Quaternion.Euler(0f, i * 15f, 0f) * caster.transform.forward;
            if (Physics.SphereCast(at + Vector3.up, 0.5f, way, out _, 19f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (NavMesh.SamplePosition(at, out NavMeshHit start, 2f, NavMesh.AllAreas) && NavMesh.Raycast(start.position, at + way * 19f, out _, NavMesh.AllAreas)) continue;
            direction = way;
            break;
        }
        Vector3 side = Vector3.Cross(Vector3.up, direction);
        foreach (float beside in new[] { 0f, 3f, -3f })
        {
            Vector3 place = NavMesh.SamplePosition(at + direction * 7f + side * beside, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : at + direction * 7f;
            EnemyStats made = Instantiate(prefab, place, Quaternion.LookRotation(-direction)).GetComponent<EnemyStats>();
            made.SetAttribute(AttributeType.MaxHitpoints, DummyHealth);
            made.SetAttribute(AttributeType.CurrentHitpoints, DummyHealth);
            foreach (Element element in Enum.GetValues(typeof(Element))) if (element != Element.None) made.SetAffinity(element, 0);
            if (NetworkSession.IsOnline) made.GetComponent<NetworkObject>().Spawn(true);
        }
        dummyPlace = Dummies[0].transform.position;
        if (caster != Me) // the host's own player and minions, who would be in the way
        {
            Vector3 aside = NavMesh.SamplePosition(at - direction * 30f, out NavMeshHit far, 15f, NavMesh.AllAreas) ? far.position : at - direction * 30f;
            Me.GetComponent<PlayerMovement>().Teleport(aside, Me.transform.rotation);
            foreach (LivingBeing own in AlchemyHandler.Instance.activeMinions) if (own != null) own.GetComponent<AIStateHandler>().Teleport(aside);
            Log($"SPECIALS stepped aside to {aside:0.0}");
        }
        MinionStats minion = CastersMinion;
        foreach (AIStateHandler any in FindObjectsByType<AIStateHandler>(FindObjectsSortMode.None)) StopThinking(any.GetComponent<LivingBeing>()); // else they join in
        minion.GetComponent<AIStateHandler>().Teleport(AlchemyHandler.SpotBeside(caster.transform, 5f, 4)); // behind the caster
        Log($"SPECIALS placed {string.Join(", ", Dummies.Select(dummy => $"{dummy.name} {dummy.transform.position:0.0}"))}, minion {minion.transform.position:0.0}, caster {at:0.0}");
    }
    private static Vector3 dummyPlace, swapSpot;

    private static void StopThinking(LivingBeing creature)
    {
        AIStateHandler brain = creature.GetComponent<AIStateHandler>();
        brain.enabled = false;
        if (brain.navAgent.isOnNavMesh) brain.navAgent.ResetPath();
        foreach (AIState state in creature.GetComponents<AIState>())
        {
            if (state is AIChaseState chase) chase.EndAttackRoutine();
            state.enabled = false;
        }
    }
    #endregion

    #region The caster
    private static IEnumerator Seconds(float seconds) { yield return new WaitForSeconds(seconds); }

    // Open ground on the map with nobody near, so that every ability can only find those it is meant for.
    private static IEnumerator GoSomewhereQuiet()
    {
        LivingBeing[] others = FindObjectsByType<LivingBeing>(FindObjectsSortMode.None).Where(being => being != Me && being != CastersMinion).ToArray();
        Vector3 start = Me.transform.position;
        foreach (float gap in new[] { 25f, 15f }) // crowded worlds have less room
        for (float away = 15f; away <= 110f; away += 5f)
            for (int angle = 0; angle < 360; angle += 15)
            {
                Vector3 place = start + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * away;
                if (!NavMesh.SamplePosition(place, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                if (!GroundUnder(hit.position).EndsWith(" ground")) continue; // outside the walls
                if (others.Any(being => being != null && Flat(being.transform.position - hit.position).magnitude < gap)) continue;
                if (Physics.CheckSphere(hit.position + Vector3.up * 9f, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas);
                if (edge.distance < 9f) continue;
                Me.GetComponent<PlayerMovement>().Teleport(hit.position, Me.transform.rotation);
                Log($"SPECIALS went {away} m to {hit.position:0.0}, {GroundUnder(hit.position)}");
                yield return Seconds(1f);
                yield break;
            }
        Log("SPECIALS found no quiet place");
    }

    // From the side of the line between the player and someone, a little above and behind the player.
    private static IEnumerator Photo(string name, LivingBeing subject)
    {
        if (!takePhotos)
        {
            ScreenShot(name);
            yield break;
        }
        Unity.Cinemachine.CinemachineBrain brain = Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>();
        brain.enabled = false;
        Vector3 between = Flat(subject.transform.position - Me.transform.position);
        Vector3 middle = (subject.transform.position + Me.transform.position) / 2f + Vector3.up;
        Vector3 along = between.normalized;
        float distance = 5f + between.magnitude * 0.6f;
        Camera.main.transform.position = middle + (Vector3.Cross(Vector3.up, along) * 0.8f - along * 0.6f + Vector3.up * 0.6f).normalized * distance;
        Camera.main.transform.LookAt(middle);
        ScreenShot(name);
        yield return new WaitForEndOfFrame();
        yield return null;
        brain.enabled = true;
    }

    private static bool CastAt(Ability ability, Vector3 point)
    {
        Me.SetAttribute(AttributeType.CurrentPower, Me.GetAttribute(AttributeType.MaxPower));
        Quaternion rotation = Quaternion.LookRotation(Flat(point - Me.transform.position));
        LookAlong(rotation * Vector3.forward);
        Me.transform.rotation = rotation;
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        return (bool)typeof(AbilityHandler).GetMethod("CastAbility", hidden).Invoke(Me.abilityHandler, new object[] { ability, point, rotation });
    }

    // Puts the player this far from someone, on the side it is on now.
    private static IEnumerator StandFrom(LivingBeing being, float distance)
    {
        Vector3 away = Flat(Me.transform.position - being.transform.position);
        Vector3 place = being.transform.position + (away.sqrMagnitude > 0.1f ? away.normalized : -being.transform.forward) * distance;
        Me.GetComponent<PlayerMovement>().Teleport(NavMesh.SamplePosition(place, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : place, Me.transform.rotation);
        yield return Seconds(0.6f);
    }

    // The dummies' losses over some seconds.
    private static IEnumerator Losses(List<EnemyStats> dummies, float seconds, float[] losses)
    {
        float[] before = dummies.Select(Health).ToArray();
        yield return Seconds(seconds);
        for (int i = 0; i < dummies.Count; i++) losses[i] = before[i] - Health(dummies[i]);
    }

    private static string Listed(IEnumerable<float> values) => string.Join(", ", values.Select(value => value.ToString("0.#")));

    // Each element's card, which comes only to those with all the affinity there is, and only as long as they don't know its ability.
    private static void LearnThem()
    {
        GameCatalog catalog = GameCatalog.Current;
        CreatureAbilityHandler minion = CastersMinion.GetComponent<CreatureAbilityHandler>();
        int early = 0, offered = 0, benched = 0, learned = 0, again = 0, slotted = 0, combined = 0;
        foreach (SecretOfElement card in catalog.Formulas.OfType<SecretOfElement>())
        {
            Element element = card.Elements[0];
            Ability special = catalog.SpecialOf(element);
            int affinity = Me.GetBaseAffinity(element);
            Me.SetAffinity(element, LivingBeing.MaxAffinity - 1);
            if (card.CanOffer(Me)) early++;
            Me.SetAffinity(element, LivingBeing.MaxAffinity);
            if (card.CanOffer(Me))
            {
                offered++;
                AlchemyInventory.Local.SetCraftingPotential(CraftingPotential.CorePower, 1000);
                AlchemyInventory.Local.SetElementalKnowledge(element, 100);
                if (AlchemyHandler.ConcoctAbility(special, out _)) benched++;
                PlayerFormulas.Local.Add(card, FormulaRarity.Epic);
                if (Me.abilityHandler.Abilities.Contains(special)) learned++;
                if (card.CanOffer(Me)) again++;
                if (minion.CanSlot(special, out _)) slotted++;
                if (CombinedAbility.IsCombinable(special, out _)) combined++;
                Log($"SPECIALS {card.Title}: {card.DescriptionAt(FormulaRarity.Epic)} {card.CardNote(Me, FormulaRarity.Epic)}");
            }
            else Log($"SPECIALS {card.Title} is not offered: its special is {special}");
            Me.SetAffinity(element, affinity);
        }
        Check("cards teach them at full affinity", offered == 14 && learned == offered && early == 0 && again == 0, $"{learned} of {offered}, {early} already at 199, {again} offered again");
        Check("the bench does not", benched == 0, $"{benched} learned there");
        Check("only players use them", slotted == 0 && combined == 0, $"minion could slot {slotted}, {combined} combinable");
        Check("none in the random tables", !catalog.CraftableAbilities().Any(catalog.IsSpecial), "");
    }

    private static string KnownSpecials => string.Join(", ", Me.abilityHandler.Abilities.Where(GameCatalog.Current.IsSpecial).Select(ability => ability.Name));

    // The first level up teaches the own element's special ability, once, and the save keeps whose it is.
    private static IEnumerator FirstLevelUp()
    {
        string phoenix = GameCatalog.Current.SpecialOf(Element.Heat).Name, bulwark = GameCatalog.Current.SpecialOf(Element.Cold).Name;
        Me.Progression.SetOwnElement(Element.Heat);
        Check("nothing special at level 1", Me.Progression.CurrentLevel == 1 && KnownSpecials == "", $"level {Me.Progression.CurrentLevel}: {KnownSpecials}");
        Me.Progression.GainXP((int)Me.Progression.MaxXP);
        Check("level 2 teaches the own special", Me.Progression.CurrentLevel == 2 && KnownSpecials == phoenix, KnownSpecials);
        yield return new WaitForSecondsRealtime(1f);
        PauseGameHandler.RequestPauseMenu(false);
        yield return Told(Element.Heat, "level-up");
        Me.Progression.GainXP((int)Me.Progression.MaxXP);
        Check("level 3 teaches none", Me.Progression.CurrentLevel == 3 && KnownSpecials == phoenix, KnownSpecials);
        yield return new WaitForSecondsRealtime(1f);
        PauseGameHandler.RequestPauseMenu(false);

        // A save, then one from before the element was kept, of someone best with Cold who never had a special.
        int cold = Me.GetBaseAffinity(Element.Cold);
        Me.SetAffinity(Element.Cold, 150);
        string json = JsonUtility.ToJson(SaveHandler.BuildCharacter());
        SaveData saved = JsonUtility.FromJson<SaveData>(json);
        saved.minions.Clear();
        Me.Progression.SetOwnElement(Element.None);
        SaveHandler.ApplyCharacter(saved);
        Check("a loaded character", Me.Progression.OwnElement == Element.Heat && KnownSpecials == phoenix, $"{Me.Progression.OwnElement}: {KnownSpecials}");
        Me.abilityHandler.Abilities.RemoveAll(GameCatalog.Current.IsSpecial);
        saved = JsonUtility.FromJson<SaveData>(json.Replace($"\"ownElement\":{(int)Element.Heat}", "\"unknown\":0"));
        saved.minions.Clear();
        saved.player.abilityData.knownAbilities.RemoveAll(id => GameCatalog.Current.IsSpecial(GameCatalog.AbilityById(id)));
        SaveHandler.ApplyCharacter(saved);
        Check("an older character", Me.Progression.OwnElement == Element.Cold && KnownSpecials == bulwark, $"{Me.Progression.OwnElement}: {KnownSpecials}");
        yield return Told(Element.Cold, "older-character");
        Me.abilityHandler.Abilities.RemoveAll(GameCatalog.Current.IsSpecial); // for the cards to teach
        Me.SetAffinity(Element.Cold, cold);
    }

    // The dialogue box says what the player learned, once it is free.
    private static IEnumerator Told(Element element, string photo)
    {
        Ability special = GameCatalog.Current.SpecialOf(element);
        float until = Time.realtimeSinceStartup + 30f;
        while (UI_DocHandler.Instance.Dialogue.Speaker as Ability != special && Time.realtimeSinceStartup < until) yield return null;
        Check($"told of {special.Name}", UI_DocHandler.Instance.Dialogue.Speaker as Ability == special, $"{UI_DocHandler.Instance.Dialogue.Speaker}");
        yield return new WaitForSecondsRealtime(4f);
        ScreenShot(photo);
        yield return null;
    }

    // What the same ingredients do for a minion with each card that favours one of them.
    private static IEnumerator CraftFocuses(MinionStats minion)
    {
        float[] plain = new float[3], gain = new float[3];
        yield return Only();
        Upgrade(plain);
        Check("a plain upgrade", plain.All(value => value > 1f), Listed(plain));
        CraftFocus[] cards = GameCatalog.Current.Formulas.OfType<CraftFocus>().OrderBy(card => card.Id).ToArray();
        Check("craft cards", cards.Length == 3, $"{cards.Length}");
        string[] favour = { "Organ Grafting", "Core Fusion", "Ether Distillation" };
        for (int i = 0; i < 3; i++)
        {
            yield return Only(Named(favour[i]));
            Upgrade(gain);
            bool right = true;
            for (int part = 0; part < 3; part++) right &= Mathf.Abs(gain[part] - plain[part] * (part == i ? 3f : 0.5f)) <= 1.5f; // each is rounded, and ether adds 1
            Check(favour[i], right && !cards.Any(PlayerFormulas.Local.Accepts), $"health, power, affinity {Listed(gain)} instead of {Listed(plain)}");
            Log($"SPECIALS {favour[i]}: {Named(favour[i]).DescriptionAt(Tested)}");
        }
        yield return Only();

        void Upgrade(float[] gained)
        {
            foreach (CraftingPotential potential in Enum.GetValues(typeof(CraftingPotential))) AlchemyInventory.Local.SetCraftingPotential(potential, 1000);
            AlchemyInventory.Local.SetElementalKnowledge(Element.Cold, 100);
            minion.SetAffinity(Element.Cold, 0);
            float health = minion.GetBaseAttribute(AttributeType.MaxHitpoints), power = minion.GetBaseAttribute(AttributeType.MaxPower);
            Dictionary<CraftingPotential, int> used = new() { { CraftingPotential.OrganMass, 10 }, { CraftingPotential.CorePower, 40 }, { CraftingPotential.EtherDensity, 40 } };
            AlchemyHandler.Instance.HandleUpgradeResults(minion, used, Element.Cold, out _);
            gained[0] = minion.GetBaseAttribute(AttributeType.MaxHitpoints) - health;
            gained[1] = minion.GetBaseAttribute(AttributeType.MaxPower) - power;
            gained[2] = minion.GetBaseAffinity(Element.Cold);
        }
    }

    private static IEnumerator UseEverySpecial()
    {
        Me.SetAttribute(AttributeType.MaxPower, 1000f);
        Me.SetAttribute(AttributeType.MaxHitpoints, 1000f);
        if (takePhotos)
            foreach (HouseStats house in HouseStats.All.ToArray()) house.gameObject.SetActive(false);
        yield return GoSomewhereQuiet();
        Me.SetControllableMinions(6);
        if (CastersMinion == null)
        {
            MinionProfileData profile = new() { maxHitpoints = 50, maxPower = 100, bodyScale = 1, name = "SmokeMinion" };
            AlchemyHandler.Instance.RestoreSavedMinion(new MinionData { profile = profile, location = AlchemyHandler.SpotBeside(Me.transform, 2f, 0), rotation = Quaternion.identity });
        }
        yield return Seconds(2f);
        if (Tests(9))
        {
            yield return FirstLevelUp();
            yield return CraftFocuses(CastersMinion);
        }
        LearnThem();
        yield return Seconds(1.5f); // the host has to know of it
        Ask("dummies");
        yield return Seconds(2f);
        List<EnemyStats> dummies = Dummies;
        MinionStats minion = CastersMinion;
        Check("the scene", dummies.Count == 3 && minion != null, $"{dummies.Count} dummies, minion {minion}");
        if (dummies.Count < 3 || minion == null) yield break;
        EnemyStats first = dummies[0];
        minion.SetAttribute(AttributeType.MaxHitpoints, 5000f); // whoever made a minion decides it, and tells the host
        yield return Seconds(1f);
        Ask("heal");
        yield return Seconds(0.5f);

        if (Tests(1))
        {
            yield return Melee(first);
            yield return ChainLightningAndSwap(first, dummies);
        }
        if (Tests(2)) yield return TetherPlagueAndMinions(first, dummies, minion);
        if (Tests(3)) yield return WallLinkAndMushrooms(first, dummies, minion);
        if (Tests(4)) yield return UpgradeTheAimed(first, dummies, minion);
        if (Tests(5)) yield return UpgradeTheRest(first, dummies, minion);
        if (Tests(6))
        {
            yield return FlyingDash(first);
            yield return Dissolve(first, dummies);
        }
        if (Tests(7)) yield return Bacterium(first, dummies);
        if (Tests(8)) yield return WornAuras(first, minion);
        if (Tests(10)) yield return SwitchBeams();
    }

    private static bool Tests(int part) => string.IsNullOrEmpty(specialsPart) || specialsPart == part.ToString();

    private static IEnumerator ChainLightningAndSwap(EnemyStats first, List<EnemyStats> dummies)
    {
        float[] losses = new float[3];
        ChainBeamAbility chain = Special<ChainBeamAbility>(Element.Electricity);
        yield return StandFrom(first, 7f);
        bool cast = CastAt(chain, first.transform.position);
        yield return Seconds(0.3f);
        yield return Photo("chain", first);
        yield return Losses(dummies, 2f, losses);
        Check("chain lightning", cast && losses.All(loss => loss > 1f), $"cast={cast}, losses {Listed(losses)}, arcs {FindObjectsByType<VfxLine>(FindObjectsSortMode.None).Length}");
        CastAt(chain, first.transform.position); // off
        yield return Seconds(0.7f);
        Ask("check chain off");
        yield return Losses(dummies, 1.5f, losses);
        Check("chain lightning is off", FindFirstObjectByType<ChainLightning>() == null && losses.All(loss => loss <= 0.5f), $"losses {Listed(losses)}");
        yield return Swap(first);
    }

    private static IEnumerator TetherPlagueAndMinions(EnemyStats first, List<EnemyStats> dummies, MinionStats minion)
    {
        float[] losses = new float[3];
        yield return StandFrom(first, 7f);
        TetherAbility tether = Special<TetherAbility>(Element.Earth);
        Vector3 eyes = Me.abilityHandler.SpawnPoint.position;
        Log($"SPECIALS sight of {first.name}: past others {Targeting.HasLineOfSight(eyes, first, Me, pastBeings: true)}, with others in the way {Targeting.HasLineOfSight(eyes, first, Me)}");
        bool cast = CastAt(tether, first.transform.position);
        yield return Seconds(0.3f);
        Vector3 caught = first.transform.position;
        Ask("walk");
        float farthest = 0f;
        for (float until = Time.realtimeSinceStartup + 3f; Time.realtimeSinceStartup < until;)
        {
            farthest = Mathf.Max(farthest, Flat(first.transform.position - caught).magnitude);
            yield return null;
        }
        yield return Photo("tether", first);
        Check("tethered enemy is held", cast && farthest > tether.LeashLength - 1f && farthest < tether.LeashLength + 0.8f, $"cast={cast}, got {farthest:0.0} m away");
        yield return Seconds(tether.Duration - 3f);
        Ask("walk");
        yield return Seconds(2.5f);
        Check("and free again after it", Flat(first.transform.position - caught).magnitude > tether.LeashLength + 0.8f, $"{Flat(first.transform.position - caught).magnitude:0.0} m away");
        Ask("back");
        yield return Seconds(1f);
        CastAt(tether, minion.transform.position);
        yield return Seconds(0.4f);
        Ask("hurt minion");
        yield return Seconds(0.5f);

        ChasingAuraAbility plague = Special<ChasingAuraAbility>(Element.Virus);
        yield return StandFrom(dummies[1], 9f);
        cast = CastAt(plague, dummies[1].transform.position);
        yield return Seconds(1f);
        yield return Photo("plague", dummies[1]);
        yield return Losses(dummies, 5f, losses);
        Check("plague", cast && losses.All(loss => loss > 1f), $"cast={cast}, losses {Listed(losses)}");
        yield return Seconds(4.5f);

        EmpowerMinionsAbility overcharge = Special<EmpowerMinionsAbility>(Element.Radiation);
        cast = CastAt(overcharge, first.transform.position);
        yield return Seconds(0.6f);
        yield return Photo("overcharge", minion);
        yield return Seconds(0.4f);
        yield return Photo("overcharge-later", minion);
        Check("overcharge", cast, $"cast={cast}");
        Ask("check overcharge");
        yield return Seconds(1f);
        if (takePhotos) yield return Seconds(overcharge.Duration); // each on its own
        yield return PhoenixFalls(dummies, minion);

        // The minion knows nothing of Poison, so only the caster's affinity can make a difference.
        AllyAurasAbility pollution = Special<AllyAurasAbility>(Element.Poison);
        Ask("minion among the dummies");
        float[] dealt = new float[2];
        for (int i = 0; i < 2; i++)
        {
            int affinity = i == 0 ? 100 : 200;
            Me.SetAffinity(Element.Poison, affinity);
            Ask($"poison {affinity}");
            yield return Seconds(1f);
            cast = CastAt(pollution, minion.transform.position);
            yield return Seconds(0.5f);
            yield return Photo($"pollution{affinity}", minion);
            Ask("check pollution");
            Aura worn = minion.GetComponentInChildren<Aura>();
            Check("ally aura", cast && worn != null && worn.name.StartsWith(pollution.AllyAura.AuraObject.name), $"cast={cast}, minion wears {(worn == null ? "none" : worn.name)}");
            yield return Losses(dummies, 4f, losses);
            dealt[i] = losses[0];
            if (i == 0) yield return Seconds(pollution.Cooldown - 4f);
        }
        Check("the caster's affinity makes it stronger", dealt[0] > 1f && dealt[1] > dealt[0] * 1.4f, // twice as strong, but 4 s hold 3 or 4 ticks
             $"{dealt[0]:0.#} at 100, {dealt[1]:0.#} at 200");
        yield return PhoenixSurvives(first, minion);
    }

    // The minion falls while it burns: it hurts the enemies around it and gets up with half its health, once.
    private static IEnumerator PhoenixFalls(List<EnemyStats> dummies, MinionStats minion)
    {
        PhoenixAbility phoenix = Special<PhoenixAbility>(Element.Heat);
        float[] losses = new float[3];
        Ask("minion among the dummies");
        yield return Seconds(1f);
        bool cast = CastAt(phoenix, minion.transform.position);
        yield return Seconds(0.8f);
        yield return Photo("phoenix-burning", minion);
        float[] before = dummies.Select(Health).ToArray();
        Ask("fell minion");
        for (float until = Time.realtimeSinceStartup + 2f; !minion.Dead && Time.realtimeSinceStartup < until;) yield return null;
        float fellAt = Time.realtimeSinceStartup;
        Check("phoenix: the minion falls", cast && minion.Dead, $"cast={cast}");
        yield return Seconds(0.1f);
        yield return Photo("phoenix-burst", minion);
        for (float until = fellAt + 3f; minion.Dead && Time.realtimeSinceStartup < until;) yield return null;
        float after = Time.realtimeSinceStartup - fellAt;
        yield return Seconds(0.1f);
        yield return Photo("phoenix-rising", minion);
        yield return Seconds(0.3f);
        for (int i = 0; i < 3; i++) losses[i] = before[i] - Health(dummies[i]);
        Check("phoenix: it bursts", losses.All(loss => loss > 1f), $"losses {Listed(losses)}");
        float share = Health(minion) / minion.GetAttribute(AttributeType.MaxHitpoints);
        Check("phoenix: it rises again", !minion.Dead && after > phoenix.RiseDelay - 0.3f && share > 0.45f && share < 0.6f, $"after {after:0.00} s with {share:P0} health");
        yield return Seconds(phoenix.Duration);
        Ask("check no phoenix boost"); // that is for one that didn't fall
        Check("phoenix: the flame is spent", minion.GetComponent<PhoenixFlame>() == null, "");
        yield return Seconds(1f);
    }

    private static IEnumerator PhoenixSurvives(EnemyStats first, MinionStats minion)
    {
        PhoenixAbility phoenix = Special<PhoenixAbility>(Element.Heat);
        for (float until = Time.realtimeSinceStartup + phoenix.Cooldown; Me.abilityHandler.abilitiesOnCooldown.TryGetValue(phoenix, out bool cooling) && cooling && Time.realtimeSinceStartup < until;) yield return null;
        bool cast = CastAt(phoenix, first.transform.position);
        yield return Seconds(phoenix.Duration - 1f);
        Ask("check no phoenix boost"); // not yet
        yield return Seconds(2f);
        yield return Photo("phoenix-boost", minion);
        Check("phoenix: cast again", cast, $"cast={cast}");
        Ask("check phoenix boost");
        yield return Seconds(1f);
    }

    private static IEnumerator WallLinkAndMushrooms(EnemyStats first, List<EnemyStats> dummies, MinionStats minion)
    {
        float[] losses = new float[3];
        yield return StandFrom(first, 5f);
        bool cast = CastAt(Special<ConjureAbility>(Element.Cold), first.transform.position);
        yield return Seconds(1f);
        yield return Photo("bulwark", first);
        int auras = FindObjectsByType<Aura>(FindObjectsSortMode.None).Count(aura => aura.transform.parent != null && aura.transform.parent.name.StartsWith("Frozen Bulwark"));
        Check("bulwark", cast && auras == 2 && first.SE_Handler.HasStatusEffect(StatusEffectType.Chilled), $"cast={cast}, wall and aura: {auras}, chilled={first.SE_Handler.HasStatusEffect(StatusEffectType.Chilled)}");

        yield return Swap(minion);
        yield return Link(dummies, minion);

        MeleeTurretAbility ring = Special<MeleeTurretAbility>(Element.Fungi);
        yield return StandFrom(first, 5f);
        cast = CastAt(ring, first.transform.position);
        yield return Seconds(1f);
        int turrets = FindObjectsByType<TurretStats>(FindObjectsSortMode.None).Length;
        yield return Losses(dummies, 3f, losses);
        yield return Photo("mushrooms", first);
        Check("mushroom ring", cast && turrets == ring.Count && losses[0] > 1f, $"cast={cast}, {turrets} turrets, losses {Listed(losses)}");
        yield return Seconds(ring.TurretDuration - 3f);
        Check("mushrooms wither", FindObjectsByType<TurretStats>(FindObjectsSortMode.None).Length == 0, "");
    }

    private static IEnumerator Swap(LivingBeing other)
    {
        SwapAbility swap = Special<SwapAbility>(Element.Light);
        yield return StandFrom(other, 6f);
        Ask("wound");
        Ask($"swap spot {(other is EnemyStats ? "enemy" : "minion")}");
        yield return Seconds(0.6f);
        Vector3 mine = Me.transform.position, theirs = other.transform.position;
        float myHealth = Health(Me), theirHealth = Health(other);
        string which = other is EnemyStats ? "enemy" : "minion";
        yield return Photo($"swap-{which}-before", other);
        bool cast = CastAt(swap, theirs);
        yield return Seconds(0.15f);
        yield return Photo($"swap-{which}-after", other);
        yield return Seconds(0.7f);
        Ask("check swap");
        
        float iMissed = Flat(Me.transform.position - theirs).magnitude, theyMissed = Flat(other.transform.position - mine).magnitude;
        Check($"swap with {other.name}", cast && iMissed < 2.5f && theyMissed < 2.5f, $"cast={cast}, I am {iMissed:0.0} m from its place, it {theyMissed:0.0} m from mine");
        Check("swap heals and shields both", Health(Me) > myHealth && Health(other) > theirHealth && Me.GetAttribute(AttributeType.Overshield) > 0 && other.GetAttribute(AttributeType.Overshield) > 0,
            $"me +{Health(Me) - myHealth:0} shield {Me.GetAttribute(AttributeType.Overshield):0}, it +{Health(other) - theirHealth:0} shield {other.GetAttribute(AttributeType.Overshield):0}");
    }

    private static IEnumerator Link(List<EnemyStats> dummies, MinionStats minion)
    {
        MindLinkAbility link = Special<MindLinkAbility>(Element.Psychic);
        // The minion stands by the dummies; the player goes away and looks the other way.
        foreach (Ability slotted in new Ability[] { GameCatalog.Current.Abilities.First(ability => ability.name == "Beam_Heat"), Shot() })
            SummonSupportEvents.EventDeclarer.PlayerLearnedAbility?.Invoke(slotted);
        CommandMinion.ToggleSelectedMinion(minion);
        Ask("minion by the dummies");
        yield return Seconds(1f);
        yield return StandFrom(minion, 6f);
        Vector3 away = Me.transform.position + Flat(Me.transform.position - dummies[0].transform.position).normalized * 10f;
        bool cast = CastAt(link, away);
        yield return Seconds(0.5f);
        Check("mind link", cast && Me.abilityHandler.Link == minion, $"cast={cast}, linked to {Me.abilityHandler.Link}");
        Ask("check link");
        Ask("heal");
        yield return Seconds(0.5f);
        float[] losses = new float[3];
        bool shot = CastAt(Shot(), away);
        yield return Seconds(0.1f);
        yield return Photo("link", minion);
        yield return Losses(dummies, 2f, losses);
        Check("a linked shot finds its target", shot && losses.Any(loss => loss > 1f), $"cast={shot}, losses {Listed(losses)}");
        bool beam = CastAt(GameCatalog.Current.Abilities.First(ability => ability.name == "Beam_Heat"), away);
        yield return Seconds(1f);
        yield return Photo("link-beam", minion);
        yield return Losses(dummies, 2f, losses);
        Check("a linked beam finds its target", beam && FindFirstObjectByType<BeamAim>() != null && losses.Any(loss => loss > 1f), $"cast={beam}, losses {Listed(losses)}");
        yield return Seconds(link.Duration - 5f);
        Check("the link ends, and its beam", Me.abilityHandler.Link == null && FindFirstObjectByType<BeamAim>() == null, $"{Me.abilityHandler.Link}");
        Ask("check no link");
        CommandMinion.ToggleSelectedMinion(minion);
        yield return Seconds(0.5f);
    }

    private static Ability Shot() => GameCatalog.Current.Abilities.First(ability => ability is ProjectileAbility and not TurretAbility
        && ability.AbilityTypeTag == AbilityTypeTag.DebuffsTarget && ability.TargetEffects.Damage.Value > 0 && ability.ElementTypes.Contains(Element.Heat));

    private static IEnumerator ParryPhotos(string name, LivingBeing subject)
    {
        foreach (string moment in new[] { "", "-thrust", "-sinking" })
        {
            yield return Seconds(0.1f);
            yield return Photo($"{name}{moment}", subject);
        }
    }

    private static IEnumerator Melee(EnemyStats enemy)
    {
        ParryAbility parry = Special<ParryAbility>(Element.Plant);
        PlayerMovement movement = Me.GetComponent<PlayerMovement>();
        Queue<string> rounds = new(new[] { "standing in it", "parrying too early", "dodging", "parrying" });
        int repeats = 0;
        float parryReady = 0f;
        while (rounds.TryDequeue(out string how))
        {
            while (how.StartsWith("parrying") && Time.realtimeSinceStartup < parryReady) yield return null;
            yield return StandFrom(enemy, Mathf.Max(1.5f, enemy.GetComponent<Collider>().bounds.extents.z + 0.4f)); // beside it, not in it
            Ask("heal");
            yield return Seconds(0.8f);
            float health = Health(Me), enemyHealth = Health(enemy);
            Vector3 place = Me.transform.position;
            Ask("strike");
            float seen = 0f, hurtAfter = -1f, shownAt = -1f;
            bool answered = false, froze = false;
            for (float until = Time.realtimeSinceStartup + 1.6f; Time.realtimeSinceStartup < until;)
            {
                froze |= Time.unscaledDeltaTime > 0.15f;
                foreach (TelegraphIndicator warning in TelegraphIndicator.Active)
                    if (warning.Caster == enemy)
                    {
                        if (shownAt < 0f) shownAt = Time.realtimeSinceStartup;
                        seen = Time.realtimeSinceStartup - shownAt;
                    }
                // A parry only counts while it lasts, so it has to come late in the wind-up.
                if (shownAt >= 0f && !answered && (how != "parrying" || Time.realtimeSinceStartup - shownAt > 0.3f))
                {
                    answered = true;
                    if (how == "standing in it") yield return Photo("windup", enemy);
                    if (how == "dodging") movement.Teleport(place + Flat(place - enemy.transform.position).normalized * 4f, Me.transform.rotation);
                    if (how.StartsWith("parrying"))
                    {
                        CastAt(parry, enemy.transform.position);
                        parryReady = Time.realtimeSinceStartup + parry.Cooldown;
                    }
                    if (how == "parrying") Me.StartCoroutine(ParryPhotos("parry", enemy)); // beside the loop, which goes on timing the warning
                }
                if (hurtAfter < 0f && Health(Me) < health - 1f) hurtAfter = Time.realtimeSinceStartup - shownAt;
                yield return null;
            }
            if (froze && repeats++ < 6) // the picture stood still: that times nothing, so once more
            {
                Log($"SPECIALS froze while {how}: again");
                rounds.Enqueue(how);
                continue;
            }
            float took = health - Health(Me), dealt = enemyHealth - Health(enemy);
            string detail = $"warned for {seen:0.00} s, took {took:0.#}{(hurtAfter >= 0f ? $" after {hurtAfter:0.00} s" : "")}, enemy took {dealt:0.#}";
            bool warned = Mathf.Abs(seen - BalanceSettings_SO.Current.EnemyMeleeWindUp) < 0.15f;
            Check($"enemy melee, {how}", warned && (how is "standing in it" or "parrying too early" ? took > 1f && hurtAfter > 0.3f : took < 1f) && (how != "parrying" || dealt > 1f), detail);
        }
        if (!takePhotos) yield break;
        yield return StandFrom(enemy, 7f);
        yield return Seconds(3f);
        CastAt(parry, enemy.transform.position);
        yield return ParryPhotos("parry-alone", Me);
    }
    #endregion
}
