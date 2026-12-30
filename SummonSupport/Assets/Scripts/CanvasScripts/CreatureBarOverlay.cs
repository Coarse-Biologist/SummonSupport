using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Draws every creature's bars (CreatureHealthBar) in one screen-space layer of the gameplay UI document, the
/// "CreatureBars" element of GamePlayUI.uxml, instead of a world-space canvas per creature. Bars are pooled: a creature
/// takes one while it is enabled and gives it back when disabled. Each frame every bar is moved to the screen position
/// of its creature's head; a bar only moves by its transform, so following its creature costs no layout. A bar also
/// carries its creature's interaction prompt (e.g. "{Interact}: Talk", see InputPrompts), above the bars. Every interactable shows its prompt here
/// (ShowPrompt): a being with bars over them, anything else (doors, chests, the bench, notes) on a bar of its own that
/// shows only the prompt. Looks: CreatureBars.uss.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class CreatureBarOverlay : MonoBehaviour
{
    private const string LayerName = "CreatureBars";
    /// <summary>How visible the icon of a status effect is that needs more stacks before it does anything.</summary>
    public const float BuildingUpOpacity = 0.4f;

    // Creatures that want a bar. Static so a creature enabled before the level's UI document exists still gets one.
    private static readonly List<CreatureHealthBar> creatures = new();
    private static CreatureBarOverlay instance;
    // Prompts of things without bars, by the transform they hang over: its offset from it and the text.
    private static readonly Dictionary<Transform, (Vector3 offset, string text)> prompts = new();

    private readonly Stack<Bar> pool = new();
    private readonly Dictionary<Transform, Bar> promptBars = new();
    private readonly List<Transform> promptsGone = new();
    private VisualElement layer;

    void Awake() => instance = this;

    void Start()
    {
        layer = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>(LayerName);
        if (layer == null) Debug.LogError($"The gameplay UI has no '{LayerName}' element, so creatures get no bars.");
    }

    void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        // A creature that outlives the level (none do yet) must take a bar from the next level's overlay.
        foreach (CreatureHealthBar creature in creatures) creature.Bar = null;
    }

    public static void Add(CreatureHealthBar creature) => creatures.Add(creature);

    /// <summary>
    /// Shows an interactable's prompt until HidePrompt; showing it again changes its text. Over a being with bars
    /// (CreatureHealthBar) it sits above them; anything else's sits at <paramref name="offset"/> from
    /// <paramref name="anchor"/>. The local player's machine only: the InteractHandler asks for it while in reach.
    /// </summary>
    public static void ShowPrompt(Transform anchor, Vector3 offset, string text)
    {
        if (anchor.TryGetComponent(out CreatureHealthBar creature) && creature.isActiveAndEnabled) creature.ShowPrompt(text);
        else prompts[anchor] = (offset, text);
    }

    /// <summary>Whether any interactable's prompt is up (the tutorial holds its hints meanwhile).</summary>
    public static bool PromptShown
    {
        get
        {
            if (prompts.Count > 0) return true;
            foreach (CreatureHealthBar creature in creatures)
                if (creature.HasPrompt) return true;
            return false;
        }
    }

    public static void HidePrompt(Transform anchor)
    {
        if (anchor.TryGetComponent(out CreatureHealthBar creature)) creature.HidePrompt();
        prompts.Remove(anchor);
    }

    public static void Remove(CreatureHealthBar creature)
    {
        creatures.Remove(creature);
        if (creature.Bar == null) return;
        if (instance != null) instance.Return(creature.Bar);
        creature.Bar = null;
    }

    void LateUpdate()
    {
        Camera camera = Camera.main;
        if (layer == null || layer.panel == null || camera == null) return;

        foreach (CreatureHealthBar creature in creatures)
        {
            if (creature.Bar == null)
            {
                creature.Bar = Rent();
                creature.ShowAll();
            }

            Vector3 screen = camera.WorldToScreenPoint(creature.HeadPosition);
            creature.Bar.ShowBars(creature.BarsShown);
            bool onScreen = !creature.Hidden && screen.z > 0f && screen.x >= 0f && screen.x <= Screen.width && screen.y >= 0f && screen.y <= Screen.height;
            creature.Bar.SetOnScreen(onScreen);
            if (onScreen) creature.Bar.MoveTo(RuntimePanelUtils.ScreenToPanel(layer.panel, new Vector2(screen.x, Screen.height - screen.y)));
        }

        PlacePrompts(camera);
    }

    // The prompts of things without bars: each on a bar of its own showing only the prompt, given back once hidden.
    private void PlacePrompts(Camera camera)
    {
        promptsGone.Clear();
        foreach (KeyValuePair<Transform, Bar> shown in promptBars)
            if (shown.Key == null || !prompts.ContainsKey(shown.Key)) promptsGone.Add(shown.Key);
        foreach (Transform gone in promptsGone)
        {
            Return(promptBars[gone]);
            promptBars.Remove(gone);
            prompts.Remove(gone);
        }

        foreach (KeyValuePair<Transform, (Vector3 offset, string text)> prompt in prompts)
        {
            if (prompt.Key == null) continue;
            if (!promptBars.TryGetValue(prompt.Key, out Bar bar))
            {
                bar = Rent();
                bar.ShowBars(false);
                promptBars.Add(prompt.Key, bar);
            }
            bar.SetPrompt(prompt.Value.text);
            Vector3 screen = camera.WorldToScreenPoint(prompt.Key.position + prompt.Value.offset);
            bool onScreen = screen.z > 0f && screen.x >= 0f && screen.x <= Screen.width && screen.y >= 0f && screen.y <= Screen.height;
            bar.SetOnScreen(onScreen);
            if (onScreen) bar.MoveTo(RuntimePanelUtils.ScreenToPanel(layer.panel, new Vector2(screen.x, Screen.height - screen.y)));
        }
    }

    private Bar Rent()
    {
        Bar bar = pool.Count > 0 ? pool.Pop() : new Bar();
        layer.Add(bar.Root);
        return bar;
    }

    private void Return(Bar bar)
    {
        bar.Reset();
        bar.Root.RemoveFromHierarchy();
        pool.Push(bar);
    }

    /// <summary>
    /// One creature's bars: status icons, HP with the overshield over it, and power, with its interaction prompt over
    /// them. Its root is a point at the creature's head; the bars hang above it (CreatureBars.uss), so moving the root
    /// moves them without a layout pass.
    /// </summary>
    public class Bar
    {
        private const string EnemyClass = "creature-bar--enemy";
        private const string HighlightClass = "creature-bar--highlight";

        public VisualElement Root { get; }
        private readonly VisualElement hpFill;
        private readonly VisualElement overshieldFill;
        private readonly VisualElement powerTrack;
        private readonly VisualElement powerFill;
        private readonly VisualElement statusRow;
        private readonly VisualElement body;
        private readonly Label prompt;
        private readonly Dictionary<Sprite, VisualElement> statusIcons = new();
        private IVisualElementScheduledItem unhighlight;
        private bool onScreen = true;
        private bool barsShown = true;
        private string promptText;

        public Bar()
        {
            Root = new VisualElement { name = "CreatureBar", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            Root.AddToClassList("creature-bar");

            VisualElement stack = AddChild(Root, "creature-bar__stack");
            prompt = new Label { pickingMode = PickingMode.Ignore };
            prompt.AddToClassList("creature-bar__prompt");
            prompt.style.display = DisplayStyle.None;
            stack.Add(prompt);
            body = AddChild(stack, "creature-bar__body");
            statusRow = AddChild(body, "creature-bar__status");
            VisualElement hpTrack = AddChild(body, "creature-bar__track");
            hpFill = AddChild(hpTrack, "creature-bar__fill", "creature-bar__hp-fill");
            overshieldFill = AddChild(hpTrack, "creature-bar__fill", "creature-bar__overshield-fill");
            powerTrack = AddChild(body, "creature-bar__track", "creature-bar__power");
            powerFill = AddChild(powerTrack, "creature-bar__fill", "creature-bar__power-fill");
        }

        private static VisualElement AddChild(VisualElement parent, params string[] classes)
        {
            VisualElement child = new() { pickingMode = PickingMode.Ignore };
            foreach (string ussClass in classes) child.AddToClassList(ussClass);
            parent.Add(child);
            return child;
        }

        public void MoveTo(Vector2 panelPosition) => Root.style.translate = new Translate(panelPosition.x, panelPosition.y);

        public void SetOnScreen(bool show)
        {
            if (onScreen == show) return;
            onScreen = show;
            Root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Shows or hides the bars themselves (not the prompt over them).</summary>
        public void ShowBars(bool show)
        {
            if (barsShown == show) return;
            barsShown = show;
            body.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>The bars' size, as a share of their usual size (CreatureBars.uss); the prompt keeps its own.</summary>
        public void SetSize(float scale) => body.style.scale = new Scale(new Vector2(scale, scale));

        /// <summary>The creature's interaction prompt over its bars; null or empty hides it.</summary>
        public void SetPrompt(string text)
        {
            if (string.IsNullOrEmpty(text)) text = null;
            if (text == promptText) return;
            promptText = text;
            if (text != null) prompt.SetPrompt(text);
            prompt.style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetEnemy(bool enemy) => Root.EnableInClassList(EnemyClass, enemy);

        public void SetHitpoints(float current, float max) => SetFill(hpFill, current, max);

        /// <summary>The overshield as a share of the maximum hitpoints, over the HP from the left.</summary>
        public void SetOvershield(float overshield, float maxHitpoints) => SetFill(overshieldFill, overshield, maxHitpoints);

        public void SetPower(float current, float max) => SetFill(powerFill, current, max);

        public void ShowPower(bool show) => powerTrack.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>The HP fill's colour; null for the colour CreatureBars.uss gives it.</summary>
        public void SetHitpointsColor(Color? color) => hpFill.style.backgroundColor = color.HasValue ? color.Value : new StyleColor(StyleKeyword.Null);

        // Scaling the fill from its left edge changes its transform only, not the layout.
        private static void SetFill(VisualElement fill, float current, float max)
        {
            float share = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            fill.style.scale = new Scale(new Vector2(share, 1f));
        }

        public void Highlight(float seconds)
        {
            Root.AddToClassList(HighlightClass);
            long delay = (long)(seconds * 1000f);
            if (unhighlight == null) unhighlight = Root.schedule.Execute(() => Root.RemoveFromClassList(HighlightClass)).StartingIn(delay);
            else Restart(unhighlight, delay);
        }

        /// <summary>Shows or hides a status effect's icon next to the bars.</summary>
        public void SetStatusIcon(Sprite icon, bool shown, bool inEffect)
        {
            if (!statusIcons.TryGetValue(icon, out VisualElement iconElement))
            {
                if (!shown) return;
                iconElement = AddChild(statusRow, "creature-bar__status-icon");
                iconElement.style.backgroundImage = new StyleBackground(icon);
                statusIcons.Add(icon, iconElement);
            }
            iconElement.style.opacity = inEffect ? 1f : BuildingUpOpacity;
            iconElement.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // A one-off item stops once it has run, and Reset pauses them, so it is resumed before it is put off again.
        private static void Restart(IVisualElementScheduledItem item, long delayMs)
        {
            item.Resume();
            item.ExecuteLater(delayMs);
        }

        /// <summary>Back to how a new bar looks, for the next creature that takes it from the pool.</summary>
        public void Reset()
        {
            Root.RemoveFromClassList(HighlightClass);
            unhighlight?.Pause();
            foreach (VisualElement icon in statusIcons.Values) icon.style.display = DisplayStyle.None;
            SetHitpointsColor(null);
            SetPrompt(null);
            SetSize(1f);
            ShowBars(true);
            SetOnScreen(true);
        }
    }
}
