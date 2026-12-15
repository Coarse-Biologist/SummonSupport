using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Draws every creature's bars (CreatureHealthBar) in one screen-space layer of the gameplay UI document, the
/// "CreatureBars" element of GamePlayUI.uxml, instead of a world-space canvas per creature. Bars are pooled: a creature
/// takes one while it is enabled and gives it back when disabled. Each frame every bar is moved to the screen position
/// of its creature's head; a bar only moves by its transform, so following its creature costs no layout.
/// Looks: CreatureBars.uss.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class CreatureBarOverlay : MonoBehaviour
{
    private const string LayerName = "CreatureBars";

    // Creatures that want a bar. Static so a creature enabled before the level's UI document exists still gets one.
    private static readonly List<CreatureHealthBar> creatures = new();
    private static CreatureBarOverlay instance;

    private readonly Stack<Bar> pool = new();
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
            bool onScreen = !creature.Hidden && screen.z > 0f && screen.x >= 0f && screen.x <= Screen.width && screen.y >= 0f && screen.y <= Screen.height;
            creature.Bar.SetOnScreen(onScreen);
            if (onScreen) creature.Bar.MoveTo(RuntimePanelUtils.ScreenToPanel(layer.panel, new Vector2(screen.x, Screen.height - screen.y)));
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
    /// One creature's bars: status icons, HP with the overshield over it, and power. Its root is a point at the
    /// creature's head; the bars hang above it (CreatureBars.uss), so moving the root moves them without a layout pass.
    /// </summary>
    public class Bar
    {
        private const string EnemyClass = "creature-bar--enemy";
        private const string HighlightClass = "creature-bar--highlight";
        private const float StatusIconSeconds = 5f;

        public VisualElement Root { get; }
        private readonly VisualElement hpFill;
        private readonly VisualElement overshieldFill;
        private readonly VisualElement powerTrack;
        private readonly VisualElement powerFill;
        private readonly VisualElement statusRow;
        private readonly Dictionary<Sprite, (VisualElement icon, IVisualElementScheduledItem hide)> statusIcons = new();
        private IVisualElementScheduledItem unhighlight;
        private bool onScreen = true;

        public Bar()
        {
            Root = new VisualElement { name = "CreatureBar", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            Root.AddToClassList("creature-bar");

            VisualElement body = AddChild(Root, "creature-bar__body");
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

        /// <summary>Shows the icon for a few seconds; showing it again while it is up restarts its time.</summary>
        public void ShowStatusIcon(Sprite icon)
        {
            long delay = (long)(StatusIconSeconds * 1000f);
            if (statusIcons.TryGetValue(icon, out var shown))
            {
                shown.icon.style.display = DisplayStyle.Flex;
                Restart(shown.hide, delay);
                return;
            }
            VisualElement iconElement = AddChild(statusRow, "creature-bar__status-icon");
            iconElement.style.backgroundImage = new StyleBackground(icon);
            IVisualElementScheduledItem hide = iconElement.schedule.Execute(() => iconElement.style.display = DisplayStyle.None).StartingIn(delay);
            statusIcons.Add(icon, (iconElement, hide));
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
            foreach (var (icon, hide) in statusIcons.Values)
            {
                hide.Pause();
                icon.style.display = DisplayStyle.None;
            }
            SetHitpointsColor(null);
            SetOnScreen(true);
        }
    }
}
