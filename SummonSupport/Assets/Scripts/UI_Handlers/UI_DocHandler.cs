using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>The level's gameplay UI document (GamePlayUI.uxml), which the HUD, the bench and the pause menu use.</summary>
public class UI_DocHandler : MonoBehaviour
{
    /// <summary>The look of every menu button (CraftingMenu.uss).</summary>
    public const string MenuButtonClass = "menu-button";

    public static UI_DocHandler Instance { private set; get; }
    public UIDocument ui;

    void Awake()
    {
        ui = GetComponent<UIDocument>();
        Instance = this;
    }

    /// <summary>A menu button, for the menus that add their buttons as they are used.</summary>
    public static Button NewButton(string text, Action onClick = null)
    {
        Button button = new(onClick) { text = text };
        button.AddToClassList(MenuButtonClass);
        return button;
    }
}
