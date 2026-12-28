using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UIElements;

/// <summary>
/// The names of the game's controls, as PlayerInputActions binds them, for every text that tells the player what to
/// press. Texts name the action in braces ("{Interact}: Open"), never a key; SetPrompt fills in what the action is
/// bound to on the device in use ("Z: Open", or "D-Pad Up: Open") and fills it in again when the device changes.
/// The device in use is the one last played with; a controller counts as in use as soon as it is plugged in.
/// </summary>
public static class InputPrompts
{
    private static readonly Regex ActionToken = new(@"\{(\w+)\}");

    // Only read for its bindings, never enabled. Limited to the controller in use, so its buttons get that controller's names.
    private static PlayerInputActions actions;
    private static Gamepad gamepad; // the controller in use; null while the keyboard and mouse are

    // The texts on screen that name a control: what they were written as, and what they show now.
    private static readonly Dictionary<TextElement, (string written, string shown)> prompts = new();

    /// <summary>Raised when the controls' names changed. Texts set with SetPrompt follow by themselves.</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        prompts.Clear();
        actions = new PlayerInputActions();
        InputSystem.onDeviceChange -= OnDeviceChange;
        InputSystem.onDeviceChange += OnDeviceChange;
        InputSystem.onActionChange -= OnActionChange;
        InputSystem.onActionChange += OnActionChange;
        Use(FirstGamepad());
    }

    #region Texts

    /// <summary>Shows a text on the element with its {Action} names filled in, and keeps them right until the element shows something else.</summary>
    public static void SetPrompt(this TextElement element, string text)
    {
        string shown = Fill(text);
        element.text = shown;
        if (shown == text)
        {
            prompts.Remove(element);
            return;
        }
        prompts[element] = (text, shown);
        element.RegisterCallback<DetachFromPanelEvent>(OnDetached);
    }

    /// <summary>The text with every {Action} replaced by what the action is bound to on the device in use.</summary>
    public static string Fill(string text)
    {
        return string.IsNullOrEmpty(text) ? text : ActionToken.Replace(text, token => NameOf(token.Groups[1].Value) ?? token.Value);
    }

    private static void OnDetached(DetachFromPanelEvent evt) => prompts.Remove((TextElement)evt.target);

    private static void RefreshPrompts()
    {
        foreach (TextElement element in new List<TextElement>(prompts.Keys))
        {
            (string written, string shown) = prompts[element];
            // Something else was written on it since, so it no longer shows the prompt.
            if (element.text != shown) prompts.Remove(element);
            else element.SetPrompt(written);
        }
        Changed?.Invoke();
    }

    #endregion

    #region Bindings

    /// <summary>What an action of PlayerInputActions is bound to on the device in use, e.g. "MMB / C"; null if there is no such action.</summary>
    private static string NameOf(string actionName)
    {
        InputAction action = actions.FindAction(actionName);
        if (action == null)
        {
            Debug.LogWarning($"A text names the control '{actionName}', which is not an action in PlayerInputActions.");
            return null;
        }

        InputControlScheme scheme = gamepad != null ? actions.GamepadScheme : actions.KeyboardMouseScheme;
        InputBinding inScheme = InputBinding.MaskByGroup(scheme.bindingGroup);
        ReadOnlyArray<InputBinding> bindings = action.bindings;
        string name = "";
        for (int i = 0; i < bindings.Count; i++)
        {
            if (bindings[i].isPartOfComposite) continue;
            // A composite (WASD) is in no control scheme itself; its parts are.
            InputBinding schemed = bindings[i].isComposite && i + 1 < bindings.Count ? bindings[i + 1] : bindings[i];
            if (!inScheme.Matches(schemed)) continue;
            string bound = action.GetBindingDisplayString(i);
            if (string.IsNullOrEmpty(bound)) continue;
            name = name == "" ? bound : $"{name} / {bound}";
        }
        return name != "" ? name : "Unbound";
    }

    #endregion

    #region Device in use

    private static Gamepad FirstGamepad() => Gamepad.all.Count > 0 ? Gamepad.all[0] : null;

    private static void Use(Gamepad pad)
    {
        gamepad = pad;
        actions.devices = pad != null ? new ReadOnlyArray<InputDevice>(new InputDevice[] { pad }) : null;
        RefreshPrompts();
    }

    private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (change == InputDeviceChange.Added && device is Gamepad added) Use(added);
        else if (change == InputDeviceChange.Removed && device == gamepad) Use(FirstGamepad());
        // The keyboard layout changed, and with it what the keys are called.
        else if (change == InputDeviceChange.ConfigurationChanged && device is Keyboard && gamepad == null) RefreshPrompts();
    }

    // Any action, in play or in a menu, tells which device is being played with.
    private static void OnActionChange(object changed, InputActionChange change)
    {
        if (change != InputActionChange.ActionPerformed || changed is not InputAction action) return;
        InputControl control = action.activeControl;
        if (control == null) return;

        if (control.device is Gamepad pad)
        {
            if (pad != gamepad) Use(pad);
        }
        // A nudged mouse is not played with; its buttons are.
        else if (gamepad != null && (control.device is Keyboard || (control.device is Mouse && control is ButtonControl))) Use(null);
    }

    #endregion
}
