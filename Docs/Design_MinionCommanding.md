# Minion Commanding — Architecture Review and Design

Branch: `playful-tiger` (based on `Crew/Multiplayer_Start_Claude_Pro`)

This document maps every script involved in commanding minions, lists the concrete problems in the
current flow, and proposes a smaller, single-owner architecture. It is analysis only: no code is changed
by this document.

## 1. What "commanding a minion" does today

The player presses **CommandMinion**. `PlayerMovement` picks either a hostile in a short line ahead or
whatever the camera ray hits, then:

| Click target | Command | Recipients |
|---|---|---|
| Hostile `LivingBeing` in the line query | `FocusTarget` | all local minions |
| `EnemyStats` under the ray | `FocusTarget` | all local minions |
| `I_Interactable` under the ray | `Interact` | **only the first** local minion |
| Ground / anything else | `GoTo` | all local minions |

Commands run locally offline and on the host. Online clients send the command to the host, which owns
minion AI.

## 2. Current call graph

```
PlayerInputActions.Player.CommandMinion
└─ PlayerMovement.SendMinionCommandContext()                    Player/PlayerMovement.cs:224
   ├─ Targeting.Find(... hostile in a 2 m line ...)
   │  └─ CommandMinion.CommandMinionToAttack(target)             Player/CommandMinion.cs:77
   └─ Physics.Raycast(camera ...)
      └─ CommandMinion.HandleCommand(hit)                       Player/CommandMinion.cs:18
         ├─ EnemyStats      -> CommandMinionToAttack            (all minions)
         ├─ I_Interactable  -> SendMinionToInteract             (first minion only)
         └─ ground          -> CommandMinionToGoToLoc           (all minions)
              └─ IssueCommand(minion, command, loc, target)     Player/CommandMinion.cs:89
                 ├─ online client -> NetworkEnemy.SendCommand   Multiplayer/NetworkEnemy.cs:309
                 │                    └─ CommandServerRpc        NetworkEnemy.cs:318
                 │                       └─ CommandMinion.ApplyCommand
                 └─ host / offline -> CommandMinion.ApplyCommand  CommandMinion.cs:98
                       ├─ AIObedienceState.SetCommandLoc/Target  AI_States/AIObedienceState.cs:80
                       ├─ MinionStats.SetCommand                 StatHandlers/MinionStats.cs:46
                       └─ MinionInteractionHandler.SetCommandToInteract(true)
```

Command state is then read from three places:

```
AIStateHandler.RunStateMachine                                   AI_States/AIStateHandler.cs:186
├─ command None -> currentState
└─ command set  -> AIObedienceState (only if CharacterTag.Minion)

AIObedienceState.ObeyCommand                                     AI_States/AIObedienceState.cs:43
├─ GoTo        -> walk to commandLoc, clear command on arrival
└─ FocusTarget -> set target, walk/chase until target dies

AIChaseState.RunCurrentState                                     AI_States/AIChaseState.cs:35
└─ also reads CurrentCommand + obedienceState.commandTarget

AIPeacefulState.CheckTargetInRange                               AI_States/AIPeacefulState.cs:82
└─ also reads CurrentCommand + obedienceState.commandTarget
```

UI selection is separate and currently unused:

```
PlayerUIHandler.OnMinionSelect -> CommandMinion.AddSelectedMinion   Player/PlayerUIHandler.cs:178
                                -> selectedMinions is never read
```

## 3. Script inventory

| Script | Role in commanding | Notes |
|---|---|---|
| `PlayerInput/PlayerInputActions.cs` | Generates the `CommandMinion` action | Generated file, no logic. |
| `Player/PlayerMovement.cs` | Input → target/raycast → command calls | Lines 73/91 bind/unbind; 221–245 build the command. Also does camera-ray targeting. |
| `Player/CommandMinion.cs` | Static facade: selection, grouping, network routing, local apply, debug feedback | 121 lines; touches UI, alchemy, networking, AI and debug. |
| `Player/PlayerUIHandler.cs` | Click a minion health bar → "select" | `OnMinionSelect` only adds to a list nobody reads; glow is toggled separately. |
| `StatHandlers/MinionStats.cs` | Stores `CurrentCommand`; `MinionCommands` enum; minion lifecycle | Command is one field with no destination/target; `SetCommand` is public. |
| `AI_States/AIStateHandler.cs` | Brain loop; chooses peace/chase/obedience | Decides state from `CurrentCommand` and `CharacterTag`; owns most AI tuning fields. |
| `AI_States/AIObedienceState.cs` | Executes `GoTo` / `FocusTarget`; stores `commandLoc` / `commandTarget` | Second copy of command state; only `GoTo` clears itself. |
| `AI_States/AIPeacefulState.cs` | Follow player, pick hostiles, run support loop | Reads command to override target; also writes `stateHandler.target` for support. |
| `AI_States/AIChaseState.cs` | Chase/attack loop | Reads command to override target; shares `SelectedAbilityAttackRange` with support. |
| `AI_States/AIState.cs` | Base class | `RunCurrentState()` returns the next state. |
| `AI_States/TurretAI.cs` | Adjacent autonomous AI | Good reference: authority gate + `TargetQuery`, no command coupling. Not part of minion command. |
| `MinionScripts/MinionInteractionHandler.cs` | Trigger-based "interact while commanded" | One global bool; no target, never cleared, only fires on trigger enter. |
| `Multiplayer/NetworkEnemy.cs` | Ownership, vitals, profile, commands, recycle, resurrect | 350+ lines; command RPC lives here (lines 306–340). |
| `Multiplayer/MinionProfileData.cs` | Replicated minion definition | Deliberately contains no runtime command state. |
| `Alchemy/AlchemyHandler.cs` | Owns `activeMinions` | Public mutable list (line 38), add/remove at 375–391. Used by AI, UI, save, pause. |
| `Other/SaveHandler.cs` | Saves active minions | Line 144. Commands are transient and not saved. |
| `Other/PauseGameHandler.cs` | Minion stats pages | Lines 420–433 index `activeMinions` directly. |
| `Alchemy/AlchemyBenchUI.cs` | Crafting UI, also `I_Interactable` | Reads `activeMinions`; not a command path. |
| `StatHandlers/RelationshipHandler.cs` | Hostility checks | Used by input and AI target selection. |
| `Abilities/Targeting.cs` | `TargetQuery` used by input and turrets | Good shared targeting seam. |
| `Multiplayer/NetworkSession.cs` | `IsOnline` / `IsAuthority` / `IsClientOnly` | Used by `IssueCommand` and AI authority gates. |
| `StatHandlers/EventDeclarer.cs` | Global events | Existing place for command feedback events. |

## 4. Findings

### 4.1 Command state has three owners

A single command is stored in all of these:

- `MinionStats.CurrentCommand` (`MinionStats.cs:12`)
- `AIObedienceState.commandLoc` / `commandTarget` / `currentCommand` (`AIObedienceState.cs:11–13`)
- `MinionInteractionHandler.CommandedToInteract` (`MinionInteractionHandler.cs:5`)

Nothing enforces that they agree. `MinionStats.SetCommand` is public, so any caller can set the enum
without setting the location or target. `AIObedienceState.currentCommand` is a public mutable field that
is assigned from `MinionStats.CurrentCommand` and never read outside that class — a second copy with no
purpose.

### 4.2 Command lifecycle is inconsistent and leaks

| Command | Applied to | Cleared when | Problem |
|---|---|---|---|
| `GoTo` | all minions | arrival (`AIObedienceState.cs:112`) | Fine, but arrival logic lives only here. |
| `FocusTarget` | all minions | target dead/null (`AIObedienceState.cs:51–56`) | No leash, no stop, no way to return to following. |
| `Interact` | first minion only | **never** | `CommandedToInteract` stays `true` forever; the minion interacts with every trigger it later touches. Also it only fires on `OnTriggerEnter`, so it does nothing if the minion is already overlapping the object when commanded. |
| *(none)* | — | — | No `Stop` / `Follow` order, so a commanded minion cannot be called back. |

`SendMinionToInteract` (`CommandMinion.cs:56`) silently picks `minions[0]`, while move and attack use all
minions. The player has no way to know which one will obey.

`ApplyCommand` for `Interact` stores the command as `MinionCommands.GoTo` (`CommandMinion.cs:114`). The
`Interact` enum value exists on the wire but is never the state the AI sees. The interactable itself is
never sent — only its position — so the host cannot validate what is being interacted with.

### 4.3 The state machine bypasses the state it returns

`AIStateHandler.RunStateMachine` (`AIStateHandler.cs:186–202`):

```csharp
if (minionStats == null || minionStats.CurrentCommand == MinionCommands.None) stateToRun = currentState;
else stateToRun = charType == CharacterTag.Minion ? obedienceState : peaceState;
RunState(stateToRun);
```

While a command is active, the loop **always** runs `obedienceState`, ignoring `currentState`.
`AIObedienceState.FocusTarget` returns `States.Chase` (`AIObedienceState.cs:70`), but the next tick
overwrites that choice and runs `obedienceState` again. As a result `AIChaseState.RunCurrentState` never
runs while a target is commanded; combat only happens through the attack coroutine that
`ChaseVisibleTarget` starts. Target validation and lost-target handling in `AIChaseState` are bypassed.

This also means a state that returns `chaseState` cannot actually transition into it while a command is
active — the state machine has two competing sources of truth for "what runs next".

### 4.4 Input, grouping and selection are split or dead

- `CommandMinion.selectedMinions` is written by the UI (`PlayerUIHandler.cs:183`) and never read.
  `AddSelectedMinion` only adds; clicking a bar again toggles the glow but leaves the minion selected.
  Destroyed minions are never removed, so the list accumulates stale references.
- The ray path attacks only `EnemyStats` (`CommandMinion.cs:23`), while the line path attacks any
  `LivingBeing` (`PlayerMovement.cs:235`). The same key therefore has different target rules depending on
  what the ray hits.
- `HandleCommand` checks `activeMinions != null` (`CommandMinion.cs:21`) instead of `Count > 0`; the list is
  initialized and never null, so the check is meaningless.
- `LiveMinions` (`CommandMinion.cs:49`) removes null entries by mutating the shared
  `AlchemyHandler.activeMinions` list. A helper named "live minions" should not edit global state.
- There is no formation, no group/selection targeting, and no command feedback beyond debug lines.

### 4.5 Presentation is embedded in command logic

`CommandMinion` directly calls `SetupManager.Instance.DebugLocation` (`CommandMinion.cs:25/32/39`) and
`enemy.resourceBarInterface?.HighlightHealthbar` (`CommandMinion.cs:80`). The command router therefore
knows about debug gizmos and UI. This makes it hard to test and impossible to reuse without the UI scene.

### 4.6 Networking is mixed into a god class and has a silent fallback

`NetworkEnemy` handles vitals, affinity, loot, minion ownership, profiles, commands, recycling and
resurrection. Command transport is only ~20 lines inside it (`NetworkEnemy.cs:306–327`), but it shares the
class with unrelated concerns.

`CommandMinion.IssueCommand` (`CommandMinion.cs:89`):

```csharp
if (NetworkSession.IsOnline && !NetworkSession.IsAuthority
    && minion.TryGetComponent(out NetworkEnemy networkEnemy) && networkEnemy.IsSpawned)
    networkEnemy.SendCommand(command, loc, target);
else
    ApplyCommand(minion, command, loc, target);
```

On an online client with a minion that has no spawned `NetworkEnemy`, the `else` runs and applies the
command locally — where AI is disabled. The command is silently dropped. The condition should be "online
client → always route to host; if that is impossible, log an error", not "try the network, otherwise
pretend it worked".

The server RPC does validate `SenderClientId == CrafterClientId` (`NetworkEnemy.cs:320`), which is good.
It does not carry any interactable identity for `Interact`, and it resolves targets with
`targetReference.TryGet` without checking that the target is still alive or hostile.

### 4.7 AI coupling and duplicated target logic

- `AIPeacefulState.CheckTargetInRange` (`AIPeacefulState.cs:85–94`) and
  `AIChaseState.RunCurrentState` (`AIChaseState.cs:38–40`) both contain the same "if commanded to focus,
  use the commanded target" branch. `AIObedienceState` contains it a third time.
- `AIPeacefulState` does three jobs: perception/target selection, following the leader, and a support
  ability loop. The support loop (`AIPeacefulState.cs:198–218`) is a coroutine that writes
  `stateHandler.target` (a friendly!) and `chaseState.SelectedAbilityAttackRange` (combat state). It is
  stopped only when `canSeeTarget` becomes true (`AIPeacefulState.cs:180`), so while a command is active —
  when `RunCurrentState` is not called — it can keep running during commanded combat.
- `SelectFriendlyTarget` (`AIPeacefulState.cs:219`) allocates a new `List` every 5 seconds per minion and
  can add a null leader.
- `AIStateHandler.Awake` gets the peace state with `GetComponentInChildren` (`AIStateHandler.cs:63`) but
  the other states with `GetComponent` (65–66). It works only if all states are on the same object.
- `AIPeacefulState.CheckVisionBlocked` accepts `angleOffset` and ignores it (`AIPeacefulState.cs:168`);
  `AngleOfSight` is never used, so "line of sight" is only a NavMesh raycast, not a cone.

### 4.8 Dead configuration and naming

- `AIStateHandler.FollowRadius`, `AngleOfSight` and `Cowardice` (`AIStateHandler.cs:8–12`) are never read.
  `FollowRadius` is superseded by `AIPeacefulState.playerFollowRadius`; `Cowardice` is unimplemented.
- `CommandMinion` is named like a verb but is a static service; `selectedMinions` is lower-camel public
  state; `MinionCommands.Interact` is not an AI state.
- `MinionStats.CurrentCommand` is `[SerializeField]` on a property. Unity does not serialize properties,
  so it is runtime-only — replacing it will not break serialized data, but the attribute is misleading.

## 5. Target architecture

### 5.1 Principles

1. **One command value per minion.** A command is a small immutable struct, not an enum plus three fields
   on three components.
2. **One lifecycle owner.** The minion brain decides when an order is active and when it is done.
3. **Input decides intent; the brain decides behavior.** Input should not choose AI states or know about
   `AIObedienceState`.
4. **Presentation observes.** Markers, health-bar highlights and sounds subscribe to a command event; the
   command router does not draw or highlight.
5. **Authority is explicit.** Offline/host applies locally; online client always routes to the host and
   fails loudly if it cannot.
6. **No dead state.** Selection is either implemented or removed.

### 5.2 Layers

```
Input / UI
  PlayerMovement, PlayerUIHandler
        │  intent only (point, target, interactable)
        ▼
MinionCommander  (dispatch + recipient choice)
        │  MinionOrder
        ├─ offline / host ──────────────┐
        └─ online client -> NetworkEnemy│
                           (host) ──────┤
                                        ▼
                              AIStateHandler  (brain: owns Order)
                                        │
                    ┌───────────────────┼────────────────────┐
                    ▼                   ▼                    ▼
              AIOrderState        AIChaseState         AIPeacefulState
              (MoveTo/Interact)   (combat)             (follow + autonomous)
                                        │
                                        ▼
                              MinionInteractionHandler
                              (executes one interactable)
```

`MinionCommandFeedback` subscribes to `EventDeclarer.minionOrderIssued` and owns markers/highlights.

### 5.3 Core types

```csharp
public enum MinionOrderKind { Follow, MoveTo, Attack, Interact }

/// <summary>What one minion has been told to do. Replaced as a whole; never partially updated.</summary>
public readonly struct MinionOrder
{
    public readonly MinionOrderKind Kind;
    public readonly Vector3 Destination;
    public readonly LivingBeing Target;
    public readonly GameObject Interactable; // optional: a specific object under the cursor

    private MinionOrder(MinionOrderKind kind, Vector3 destination, LivingBeing target, GameObject interactable)
    {
        Kind = kind;
        Destination = destination;
        Target = target;
        Interactable = interactable;
    }

    public static MinionOrder Follow => new(MinionOrderKind.Follow, default, null, null);
    public static MinionOrder MoveTo(Vector3 point) => new(MinionOrderKind.MoveTo, point, null, null);
    public static MinionOrder Attack(LivingBeing target) =>
        new(MinionOrderKind.Attack, target != null ? target.transform.position : default, target, null);
    public static MinionOrder Interact(Vector3 point, GameObject interactable = null) =>
        new(MinionOrderKind.Interact, point, null, interactable);
}
```

The brain owns the order:

```csharp
// AIStateHandler
public MinionOrder Order { get; private set; } = MinionOrder.Follow;

public void SetOrder(MinionOrder order)
{
    Order = order;
    switch (order.Kind)
    {
        case MinionOrderKind.Follow:
            SetTarget(null);
            currentState = peaceState;
            break;

        case MinionOrderKind.Attack:
            SetTarget(order.Target);
            currentState = chaseState;
            break;

        default: // MoveTo, Interact
            currentState = orderState;
            break;
    }
}

public void ClearOrder() => SetOrder(MinionOrder.Follow);
```

`MinionStats.CurrentCommand` and `MinionCommands` are removed. `AIObedienceState` becomes
`AIOrderState` and reads `stateHandler.Order`; it no longer stores a command, location or target of its
own.

### 5.4 Order lifecycle

| Order | Executed by | Completes when |
|---|---|---|
| `Follow` | `AIPeacefulState` | never (default) |
| `MoveTo` | `AIOrderState` | within `ArrivalDistance` of `Destination` |
| `Interact` | `AIOrderState` | one successful interaction, or the object is gone |
| `Attack` | `AIChaseState` | target null/dead (optionally beyond a leash radius) |

The brain checks validity once per tick before running a state:

```csharp
private void TickOrder()
{
    if (Order.Kind == MinionOrderKind.Attack && (Order.Target == null || Order.Target.Dead))
        ClearOrder();
}
```

`RunStateMachine` then always runs `currentState`:

```csharp
while (true)
{
    if (Dead) { yield return stateMachineDead; continue; }
    yield return currentMachineSpeed;
    TickOrder();
    RunState(currentState);
}
```

This removes the `CurrentCommand != None -> obedienceState` bypass and makes the returned state from
`RunCurrentState` authoritative.

`AIChaseState` loses its command branch and simply uses `stateHandler.target`.
`AIPeacefulState.CheckTargetInRange` keeps **one** command-aware rule at the top:

```csharp
// A commanded target outranks the autonomous weighted pick.
if (stateHandler.Order.Kind == MinionOrderKind.Attack && IsAlive(stateHandler.Order.Target))
{
    stateHandler.SetTarget(stateHandler.Order.Target);
    return stateHandler.Order.Target;
}
```

That is the only place a command influences target selection.

### 5.5 Dispatch and selection

```csharp
public static class MinionCommander
{
    public static void OrderMove(Vector3 point) => Issue(MinionOrder.MoveTo(point));
    public static void OrderAttack(LivingBeing target) => Issue(MinionOrder.Attack(target));
    public static void OrderInteract(Vector3 point, GameObject interactable = null) =>
        Issue(MinionOrder.Interact(point, interactable));
    public static void OrderFollow() => Issue(MinionOrder.Follow);

    private static void Issue(MinionOrder order)
    {
        foreach (MinionStats minion in Recipients())
            Send(minion, order);
        EventDeclarer.minionOrderIssued?.Invoke(order, ...); // feedback
    }

    private static void Send(MinionStats minion, MinionOrder order)
    {
        if (NetworkSession.IsClientOnly)
        {
            if (minion.TryGetComponent(out NetworkEnemy networkEnemy) && networkEnemy.IsSpawned)
                networkEnemy.SendOrder(order);
            else
                Logging.Error($"Cannot command {minion.Name}: no spawned NetworkEnemy on this client.");
            return;
        }
        minion.GetComponent<AIStateHandler>().SetOrder(order);
    }
}
```

Recipient rules:

- If the player has a non-empty selection, command the selected minions.
- Otherwise command all local minions.
- `Interact` commands the nearest selected/all minion to the point, not `minions[0]`, so the choice is
  predictable.
- Selection lives in `MinionSelection` (or on `PlayerUIHandler`) and is cleared on death/despawn. If group
  selection is out of scope, delete `selectedMinions` and the glow toggle instead of leaving dead state.

### 5.6 Networking

Short term, keep command transport in `NetworkEnemy` but move it to a partial file
`NetworkEnemy.Minions.cs` (`NetworkEnemy` is already a `MonoBehaviour`, so `partial` works and Unity is
fine with it). That splits ownership/profile/commands from vitals/combat without changing prefabs.

Medium term, if `NetworkEnemy` keeps growing, introduce a sibling `NetworkMinion : NetworkBehaviour` that
owns crafter id, profile, orders, recycle and resurrect; `NetworkEnemy` keeps vitals/combat. That is a
larger change because `CrafterClientId` is used by many call sites.

Order wire format:

```csharp
public struct MinionOrderWire : INetworkSerializable
{
    public MinionOrderKind kind;
    public Vector3 destination;
    public NetworkObjectReference target;      // Attack
    public NetworkObjectReference interactable; // optional, only if it is a NetworkObject

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter { ... }
}
```

Rules:

- `SendOrder` only from the crafter; the server RPC already checks `SenderClientId == CrafterClientId`.
- Resolve the target and reject a dead or non-hostile target.
- For `Interact`, **do not require a networked interactable**. Doors and benches are scene objects, not
  `NetworkObject`s (`DoorHandler.cs:10`). Send the click point and let the host find the nearest
  `I_Interactable` there. The optional `NetworkObjectReference` is an optimisation when one exists.
- Do not fall back to local application on an online client. Log and drop.

### 5.7 Interaction

`MinionInteractionHandler` becomes an executor, not a mode:

```csharp
public class MinionInteractionHandler : MonoBehaviour
{
    [SerializeField] private float interactRange = 2f;

    /// <summary>Interacts with the specific object, or the nearest I_Interactable at the point.</summary>
    public bool TryInteract(Vector3 point, GameObject interactable)
    {
        I_Interactable target = interactable != null
            ? interactable.GetComponentInParent<I_Interactable>()
            : FindNearest(point);
        if (target == null || DistanceTo(target) > interactRange) return false;
        target.Interact(gameObject);
        return true;
    }
}
```

This fixes the "already overlapping" case, clears the order after one interaction, and removes the
permanent `CommandedToInteract` flag. It also gives the host one place to validate range.

Important contract issue: `I_Interactable.Interact(GameObject)` currently assumes a player. `DoorHandler`
falls back to `ApplyOpen` locally when the interactor is not a `NetworkPlayer` (`DoorHandler.cs:95–100`),
so a minion opening a door online changes only the host's copy. `AlchemyBenchUI` ignores the parameter and
opens the local player's UI; `NPC_UI_Handler` opens dialogue. Before shipping minion interaction, either:

- add `bool CanInteract(LivingBeing interactor)` and per-type minion behavior to `I_Interactable`, or
- whitelist the interactables minions may use (doors, levers) and route their state changes through the
  same network path players use.

Do not let minions call player-UI interactables. The current `MinionInteractionHandler` already skips
`AlchemyHandler` (`MinionInteractionHandler.cs:19`), which is a symptom of this missing contract.

### 5.8 Support behavior

Move the support loop out of `AIPeacefulState` into either a small `AISupportState` or a dedicated
`MinionSupport` component. It should:

- keep its own `supportTarget`, not write `stateHandler.target` (which is the combat target);
- compute the ability range locally instead of changing `chaseState.SelectedAbilityAttackRange`;
- run only while the current state is peaceful, so commanded combat stops it explicitly;
- reuse one candidate list to avoid a `List` allocation every 5 seconds per minion.

### 5.9 Roster

`AlchemyHandler.activeMinions` currently serves crafting, AI, UI, save and pause. Keep it for now, but
narrow its surface:

```csharp
[SerializeField] private List<MinionStats> activeMinions = new();
public IReadOnlyList<MinionStats> ActiveMinions => activeMinions;
public event Action<MinionStats> MinionAdded;
public event Action<MinionStats> MinionRemoved;
```

- Remove the public mutable list.
- Have `MinionCommander` read `ActiveMinions` and never mutate it.
- Prune on `RemoveActiveMinion` / `OnDestroy`, not inside `LiveMinions`.

Long term, a `PlayerMinionRoster` component (owned by the player) is the natural home for "my minions",
with `AlchemyHandler` reading from it for crafting. That is a separate refactor; it is not required for
clean commanding.

## 6. Migration plan

Each phase is independently shippable and keeps the game playable.

| Phase | Change | Files |
|---|---|---|
| **0. Correctness fixes** | Clear interaction after arrival/completion; toggle selection properly or remove it; stop mutating `activeMinions` in `LiveMinions`; null-check `ApplyCommand` components; route online clients only through the host and log failures; use `GetComponentInParent` for ray hits. | `CommandMinion.cs`, `MinionInteractionHandler.cs`, `PlayerUIHandler.cs`, `AIObedienceState.cs` |
| **1. One order value** | Add `MinionOrder` + `MinionOrderKind`; move ownership to `AIStateHandler`; make `AIOrderState` read it; delete `MinionStats.CurrentCommand` and `AIObedienceState.currentCommand`; make `RunStateMachine` always run `currentState`. | `AIStateHandler.cs`, `AIObedienceState.cs`, `MinionStats.cs`, `CommandMinion.cs` |
| **2. Single target rule** | Remove command branches from `AIChaseState`; keep one Attack-order rule in `AIPeacefulState.CheckTargetInRange`; add `TickOrder`. | `AIChaseState.cs`, `AIPeacefulState.cs`, `AIStateHandler.cs` |
| **3. Dispatch + feedback** | Split `CommandMinion` into `MinionCommander` (orders/recipients/routing) and `MinionCommandFeedback` (marker, health-bar highlight, sound) via an event. Implement or delete selection. | `CommandMinion.cs` → `MinionCommander.cs`, `PlayerMovement.cs`, `PlayerUIHandler.cs`, `EventDeclarer.cs` |
| **4. Transport** | Move command RPC to `NetworkEnemy.Minions.cs`; send `MinionOrderWire`; validate target hostility/alive; add `Follow`/`Stop`; host-side interactable lookup. | `NetworkEnemy.cs`, `NetworkEnemy.Minions.cs` (new), `MinionInteractionHandler.cs` |
| **5. Cleanup** | Extract support loop; remove unused `FollowRadius`/`AngleOfSight`/`Cowardice`; narrow `activeMinions`; add an `I_Interactable` minion contract. | `AIPeacefulState.cs`, `AIStateHandler.cs`, `AlchemyHandler.cs`, `I_Interactable.cs`, interactables |

### Quick wins (can ship before any refactor)

1. Clear `CommandedToInteract` when the `GoTo` order completes or the interaction succeeds.
2. Make `OnMinionSelect` toggle membership, or delete `selectedMinions` and the glow toggle.
3. Change `IssueCommand` so an online client never applies a command locally.
4. Replace `LiveMinions`' `RemoveAll` side effect with a read-only filter.
5. Remove `FollowRadius`, `AngleOfSight`, `Cowardice` or wire them.
6. Add null checks in `ApplyCommand` and use `GetComponentInParent` for ray hits.

## 7. Alternatives considered

- **A full behaviour-tree rewrite.** Rejected. The existing three-state AI works and is understood;
  the problem is ownership of command data, not the state pattern. A rewrite would be a large regression
  risk for no gameplay gain.
- **A command queue per minion.** Deferred. Most RTS-style games benefit from it, but the current game
  issues one order at a time and a queue adds UI, cancellation and network ordering complexity. The
  `MinionOrder` struct leaves room to add a queue later.
- **Client-side prediction of minion movement.** Rejected. Minions are host-authoritative and commands are
  infrequent; prediction would add reconciliation for no visible benefit.
- **A separate `MinionCommander` MonoBehaviour on the player prefab.** Cleaner for testing, but requires
  prefab wiring and a scene change. The static service matches the existing `AlchemyHandler` /
  `PlayerStats` style; the important split is removing presentation, not changing static to instance.

## 8. Open questions

1. Should a selected-minion group be a real feature, or should selection be deleted?
2. Should `Attack` have a leash radius (return to the player when the target runs too far), and should a
   `Stop`/`Follow` input exist? (`MinionFightDistance` keeps a minion without an order fighting near its player; it is 0, off, in the
   balance settings: with 25-35 m, guards did most of the storm damage. An attack order has no limit.)
3. Which interactables may minions use? Doors and levers need a network path that does not assume a
   `NetworkPlayer`; benches and NPCs should stay player-only.
4. Should a commanded minion ignore its support loop entirely, or support between attacks?
5. Is `FocusTarget` meant to be per-minion or group-wide? The current code says group-wide for attack and
   first-minion for interact; the design should pick one rule.
