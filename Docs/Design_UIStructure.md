# UI structure: survey, best practice and plan

Unity 6000.2.1, URP, Input System 1.14, NGO 2.14, uGUI 2.0.

## 1. How the UI is built today

### One UI Toolkit document for HUD and menus
- **Asset and holder.** `GamePlayUI.uxml` is the single screen-space `UIDocument`, held by `UI_DocHandler`.
- **Contents.** It holds the HUD (`MainUI`: ability slots, resource bars, minion bars), the bench (`CraftingUI`: four panels) and the pause menu (`PauseMenu`). Everything said, and quest news, is in one dialogue box on the right (`DialogueOverlay`, `DialogueBox.cs`): it goes by itself after a moment, and the pause menu lists the active quests.
- **Styling.** Almost every element is styled inline in the UXML (`style="…"`).
- **Style sheets.** There are two:
  - `CraftingMenu.uss`: `.button`, `.buttonPrefab`, `.toggle`, `.ElementToggle`, controller focus.
  - `ResourceBarStyle.uss`: the bars.
- **Duplicated and dead styles.**
  - `PrefabButtonPseudoClass.uss` repeats rules from `CraftingMenu.uss` with other values.
  - `testdeletejodi.uss` is empty.
- **Template misuse.** `ButtonPrefab.uxml` holds a hidden container with a Toggle, a Button, a ProgressBar and a ScrollView.
  - `UI_DocHandler.UIPrefabAssets` points at it.
  - Every button, toggle or minion bar anywhere in the game is made by `UIPrefabAssets.Instantiate().Q<…>(name)`. That instantiates the whole template (about 10 elements, inline styles parsed again) to keep one element.
  - The template's Toggle is `focusable="false"`, so the bench turns focus back on by hand for controllers.
  - The template is used by `AlchemyBenchUI`, `PauseMenuPanel`, `PlayerUIHandler` (minion bars) and `NPC_UI_Handler`.

### Alchemy bench (`AlchemyBenchUI`, 1,350 lines)
- **Screens are methods.** About 15 `Show…` methods each:
  1. call `ClearAllPanels`, which destroys every element in the four panels;
  2. call `ResetVars`;
  3. rebuild all buttons;
  4. wire lambdas.

  Clicking a choice often re-runs the whole screen (`RefreshCombineScreen`, `SlotLivingBeingAbilities`, `HandleUpgradeDisplay`).
- **Selection state.** All selection state for every screen is held in one class, in about 20 fields. `ResetVars` has to know about all of them.
- **Static upgrade state.** `selectedPlayerUpgrades` is a `public static` dictionary, so it outlives the bench and is shared by every bench.
- **Styling in code.**
  - `CreateButton` sets 18 inline style properties on every button.
  - `CreateButtonRow` and `SetButtonHighlighted` style inline too.
  - Each button registers a `GeometryChangedEvent` that resizes its font from its panel's width. This duplicates what `PanelSettings` (Scale With Screen Size, 1200×800) already does, and adds a style change, a re-layout and an extra event per button.
- **Back navigation.** Back is two flags (`inUse`, `onDefaultScreen`). B / Circle always returns to the main screen, never to the parent screen.
- **Shared plumbing.** Open and close (cursor, pause, `UsingUI`, animation) are repeated here and in `PauseGameHandler`.

- **Pausing.** Offline the bench stops the game. Online it holds only its user: the game goes on around them, and only the shared pause menu stops it, for everyone.
- **Same names.** Minions that share a name are numbered wherever the player picks one (`AlchemyHandler.LabelOf`).

### Pause menu (`PauseGameHandler`, `PauseMenuPanel`, `*View`)
- **Already the better pattern.** One panel object, plus one small class per screen (`QuestsView`, `StatsView`, `InventoryView`, `SettingsView`, `HostOptionsView`).
- **Static state.** `PauseGameHandler` keeps every element in static fields.
- **Showing and hiding.** Done with inline `display`/`opacity`, plus experimental animations.

### HUD (`PlayerUIHandler`, `AbilityUI_Handler`)
- **Updates are event-driven, not polled.** Good: no per-frame work.
- **Minion bars** are instantiated from the template. The selection glow sets four border colours inline, although a `.healthbar.glow` USS rule already exists.
- **`AbilityUI_Handler`** keeps three parallel dictionaries and six named fields for six bars. Its `Instance` is never set (`if (Instance != null) Instance = this`).

### World-space bars (`CreatureHPCanvasHandler`, `HP_Canvas.prefab`, `Minion_HP_Canvas.prefab`)
- **Too many canvases.** Every enemy, minion, turret and player has its own world-space uGUI Canvas. The minion prefab has two: `HP_Bar` and `Mana_Bar` are each a Canvas.
- **Wasted components.**
  - Each Canvas carries a `CanvasScaler` and a `GraphicRaycaster`, although nothing on them is clickable.
  - Each Slider keeps a hidden `Handle` and is interactable.
- **Overshield.** `CreatureHPCanvasHandler` clones the whole HP Slider at runtime and disables everything but the fill.
- **Cost at 100 creatures.**
  - 100–200 canvases, each its own batch and draw call.
  - 100–200 raycasters for the EventSystem to raycast against on every pointer event.
  - A canvas rebuild for every HP change.
- **Rotation bug.** The canvases are children of the creature root with identity rotation. `CreatureAbilityHandler.UseAbility` turns the root to face its target, so the bars turn with the creature and can be seen edge-on.
- **Status icons.** `AddStatusEffectSymbol` creates a new GameObject and Image on every status, and destroys it after 5 s.

### Start screen (uGUI)
- `StartMenuController`, `GameSetupMenu`, `CharacterCreationMenu` and `MultiplayerMenuController` use uGUI with TMP.
- `MenuNavigation` handles the controller for both systems. It infers "a menu is open" from the cursor lock, and refocuses every frame because menus are rebuilt.

## 2. Unity 6 best practice (what applies here)

### UI Toolkit or uGUI
- **Menus and HUD.** Unity recommends UI Toolkit for screen-space runtime UI. The game already uses it, so keep it.
- **World-space bars: a single screen-space overlay is the standard pattern.** One panel of pooled bars, each moved to its creature's projected screen position every frame.
  - It costs one panel and a few batches for any number of creatures.
  - Bars keep a constant size and always face the camera.
- **World-space UI Toolkit (new in 6.2) is not the tool for this.** Each object needs its own `UIDocument` (plus a collider for input), and Unity gives no guidance for many instances; forum reports show glitches with overlapping world-space documents in 6.2. It is aimed at diegetic panels: screens, signs, VR.
- **If bars stay uGUI world-space**, then (uGUI optimisation guide):
  - give them no `GraphicRaycaster` on non-interactive canvases;
  - turn off Raycast Target;
  - drop the `CanvasScaler`;
  - use one canvas per bar, not one per sub-bar.

### UXML and USS rather than code
- **Structure in UXML, look in USS classes.**
  - Inline styles (UXML `style=""` or `element.style.x`) are kept per element.
  - Classes are shared and resolved once per style-sheet change, and they can be themed and edited in UI Builder.
  - Code should only toggle classes (`EnableInClassList`) and set data-driven values (text, a bar's width).
- **Make simple controls directly**: `new Button { text }` plus `AddToClassList`. Use `VisualTreeAsset.Instantiate` only for real composite templates (one template per thing).
- **Don't fit fonts with `GeometryChangedEvent`.** `PanelSettings` scaling already scales text with the screen.

### Screens and state
- **Rebuild less.** Creating and destroying elements costs layout, style resolution and garbage.
  - Hide what is shown again (`display: none`).
  - Remove only what is really gone.
  - Use `ListView` (virtualised) for long scrolling lists.
- **One controller per screen group.** A small controller owns the open/close plumbing: cursor, pause, input map, focus, back.
  - Each screen is a view class that owns its own selection state and builds into a shared panel. The pause menu already does this with `PauseMenuPanel` and its views.
  - Back pops to the parent screen.
- **Presenter split.** Game logic stays in the game classes (`AlchemyHandler`, `PlayerProgression`, `AbilityModHandler`). Views only gather choices and show results; the bench already mostly does this.

### Data binding (Unity 6 runtime binding)
- **What it is.** `dataSource` plus `DataBinding` on controls, with `[CreateProperty]` properties and `INotifyBindablePropertyChanged` for change-driven updates. Without change notification it polls every frame.
- **Fit for this project.** Stats here are read through `GetAttribute(AttributeType)` and pushed by `ResourceChanged` events, which is already change-driven.
- **Recommendation: don't adopt binding now.** It would need adapter objects with no gain. Reconsider for a data-heavy screen such as a future inventory or stats grid.

### Many world-space bars: pooling, batching, canvases
- **Pool the bars.** Take a bar when a creature spawns and return it on despawn, death or recycle. No GameObjects are made in combat.
- **Move bars cheaply.** Move them with `style.translate` (a transform: no layout pass) and mark them `UsageHints.DynamicTransform`. Hide off-screen bars with `display: none`.
- **Keep batches whole.** Solid-colour bars need no textures. Avoid rounded-corner masks (stencil) on the moving bars.

### Input System and gamepad navigation
- **The input module drives both systems.** `InputSystemUIInputModule` drives uGUI and UI Toolkit navigation (move, submit, cancel). Elements only need to be focusable and visible.
- **Fewer rebuilds help focus.** With fewer rebuilds, focus survives and `MenuNavigation` stops having to re-find it every frame.

### Multiplayer
- **Local only.** Screen UI belongs to the local player only: `PlayerUIHandler.SetLocal`, `AlchemyInventory.Local`, `PlayerStats.Instance`.
- **Bars are local presentation.** World bars are drawn on each machine from the networked attributes. The overlay keeps that: every client draws every creature's bar from its `ResourceChanged`.

## 3. Recommended structure

```
UI_DocHandler            the one UIDocument (unchanged role)
UI styles (USS)          GameUI.uss: buttons, toggles, rows, selection, bars; no inline styles in code
CreatureBarOverlay       one screen-space layer + pool of bars; replaces the per-creature canvases
CreatureHPCanvasHandler  → per-creature component that takes a bar from the overlay and feeds it values
AlchemyBenchUI           controller: open/close, back stack, shared panel helpers
  Bench*View             one class per bench screen, owning its own selection state
PauseGameHandler + Views unchanged pattern, made from the same USS button
```

## 4. Migration order (most value first)

1. **Creature bars → one overlay.**
   - Removes 100–200 canvases and raycasters, the runtime slider clone, and the bars turning with their creature.
   - Deletes `HP_Canvas.prefab` and `Minion_HP_Canvas.prefab`, and their nested instances in `Enemy`, `Minion3D` and `Turret`.
2. **Buttons and toggles from USS, not the template.**
   - `new Button` with classes.
   - One clean style sheet replacing `PrefabButtonPseudoClass.uss` and `testdeletejodi.uss`.
   - Deletes the per-button inline styles and font-fit callback.
   - Deletes `ButtonPrefab.uxml` and `UIPrefabAssets` once no caller is left.
3. **Bench split into views with a back stack.**
   - State is owned per screen; B goes back one screen.
   - Removes `ResetVars`, the static upgrade dictionary and most of the 1,350 lines from one file.
4. **Later, optional.**
   - Move the remaining inline UXML styles into USS (best done in UI Builder by the owner).
   - Use a `ListView` for long bench lists.
   - Tidy `AbilityUI_Handler` (one array of bars).
