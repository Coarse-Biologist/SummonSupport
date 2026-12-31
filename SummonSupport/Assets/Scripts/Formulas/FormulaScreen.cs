using SummonSupportEvents;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The local player's offers of Formulas on screen (GamePlayUI.uxml). A line on the HUD says that offers wait, so nothing
/// opens in the middle of a fight; the Formulas key opens the oldest one. The player takes one of its cards, declines it
/// for core power, or leaves it for later. As at a bench, the game stands still offline and goes on online.
/// </summary>
[RequireComponent(typeof(FormulaOffers))]
public class FormulaScreen : MonoBehaviour
{
    /// <summary>The input action that opens the screen, as texts name it (see InputPrompts).</summary>
    public const string OpenPrompt = "{" + nameof(PlayerInputActions.PlayerActions.Formulas) + "}";

    // The looks (CraftingMenu.uss).
    private const string CardClass = "formula-card";
    private const string TitleClass = "formula-card__title";
    private const string TextClass = "formula-card__text";
    private const string NoteClass = "formula-card__note";

    private FormulaOffers offers;
    private PlayerStats player;
    private PlayerInputActions inputActions;
    private VisualElement overlay;
    private VisualElement cards;
    private Label heading;
    private Label prompt;
    private Button declineButton;
    private bool open;

    private void Awake()
    {
        offers = GetComponent<FormulaOffers>();
        player = GetComponent<PlayerStats>();
    }

    private void OnEnable()
    {
        inputActions ??= new PlayerInputActions();
        inputActions.Player.Formulas.Enable();
        offers.Changed += Refresh;
        PlayerFormulas.Changed += Refresh;
    }

    private void OnDisable()
    {
        inputActions.Player.Formulas.Disable();
        offers.Changed -= Refresh;
        PlayerFormulas.Changed -= Refresh;
    }

    private void OnDestroy() => inputActions?.Dispose();

    private void Start()
    {
        VisualElement root = UI_DocHandler.Instance.ui.rootVisualElement;
        prompt = root.Q<Label>("FormulaPrompt");
        overlay = root.Q<VisualElement>("FormulaOverlay");
        heading = overlay.Q<Label>("FormulaHeading");
        cards = overlay.Q<VisualElement>("FormulaCards");
        declineButton = overlay.Q<Button>("FormulaDecline");
        declineButton.clicked += Decline;
        overlay.Q<Button>("FormulaLater").clicked += Close;
        Refresh();
    }

    private void Update()
    {
        if (open)
        {
            // Online the game goes on around the screen, so the player can fall in it.
            if (player.Dead || MenuNavigation.CancelPressedThisFrame()) Close();
        }
        else if (!PauseGameHandler.paused && !player.Dead && offers.Waiting.Count > 0 && inputActions.Player.Formulas.WasPressedThisFrame()) Open();
    }

    #region Opening and closing
    private void Open()
    {
        open = true;
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;
        EventDeclarer.UsingUI?.Invoke(true);
        EventDeclarer.PauseGame?.Invoke();
        UI_DocHandler.Instance.SetMenuOpen(this, true);
        overlay.style.display = DisplayStyle.Flex;
        Refresh();
    }

    private void Close()
    {
        open = false;
        overlay.style.display = DisplayStyle.None;
        UI_DocHandler.Instance.SetMenuOpen(this, false);
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        UnityEngine.Cursor.visible = false;
        EventDeclarer.UsingUI?.Invoke(false);
        EventDeclarer.UnpauseGame?.Invoke();
        PauseGameHandler.ShowSharedPause();
    }
    #endregion

    #region Contents
    private void Refresh()
    {
        if (overlay == null) return; // before Start
        int waiting = offers.Waiting.Count;
        prompt.style.display = waiting > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        prompt.SetPrompt($"{OpenPrompt}: {(waiting == 1 ? "Formula" : $"{waiting} Formulas")} ready");
        if (!open) return;
        if (waiting == 0)
        {
            Close();
            return;
        }

        FormulaOffer offer = offers.Waiting[0];
        heading.text = waiting == 1 ? "Choose a Formula" : $"Choose a Formula ({waiting} offers waiting)";
        cards.Clear();
        foreach (FormulaRecord card in offer.cards) cards.Add(NewCard(offer, card));
        declineButton.text = $"Decline for {FormulaOffers.DeclineReward(offer)} core power";
        MenuNavigation.FocusFirst(cards);
    }

    private Button NewCard(FormulaOffer offer, FormulaRecord card)
    {
        Formula_SO formula = GameCatalog.FormulaById(card.id);
        Button button = new(() => offers.Take(offer, card));
        button.AddToClassList(CardClass);
        button.AddToClassList($"{CardClass}--{card.rarity.ToString().ToLowerInvariant()}");
        AddLine(formula.Title, TitleClass);
        AddLine(formula.Elements.Count > 0 ? $"{card.rarity}, {string.Join(" and ", formula.Elements)}" : card.rarity.ToString(), NoteClass);
        AddLine(formula.DescriptionAt(card.rarity), TextClass);
        if (formula.CardNote(player, card.rarity) is string note) AddLine(note, TextClass);
        AddLine(formula.Scope switch
        {
            FormulaScope.Party => "Affects the whole party",
            FormulaScope.Village => "Affects the village",
            _ => "Affects you and your minions",
        }, NoteClass);

        bool canTake = offers.CanTake(card);
        button.SetEnabled(canTake);
        if (!canTake) AddLine(player.Formulas.Has(formula) ? "The party has it already" : "Excluded by a Formula you have", NoteClass);
        else if (PartnerOf(formula) is Formula_SO partner) AddLine($"Goes with {partner.Title}", NoteClass);
        return button;

        void AddLine(string text, string lookClass)
        {
            Label line = new(text) { pickingMode = PickingMode.Ignore };
            line.AddToClassList(lookClass);
            button.Add(line);
        }
    }

    // A Formula the player has that this one works well with; null if there is none.
    private Formula_SO PartnerOf(Formula_SO formula)
    {
        foreach (Formula_SO partner in formula.GoesWith)
            if (player.Formulas.Has(partner)) return partner;
        return null;
    }

    private void Decline() => offers.Decline(offers.Waiting[0]);
    #endregion
}
