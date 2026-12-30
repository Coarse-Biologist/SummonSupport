using UnityEngine;

/// <summary>
/// The lab round a village's alchemy bench: long tables on which every tool has its place (AlchemyToolProp). A tool stands
/// there once the party has made it at a bench (PartyLessons.MakeTool), in every village and for everyone.
/// The prefab is made from the Blender lab by SummonSupport > Alchemy > Set Up Lab From Model.
/// </summary>
public class AlchemyLab : MonoBehaviour
{
    private AlchemyToolProp[] tools;

    private void Awake() => tools = GetComponentsInChildren<AlchemyToolProp>(true);

    private void OnEnable()
    {
        PartyLessons.ToolsChanged += ShowTools;
        ShowTools();
    }

    private void OnDisable() => PartyLessons.ToolsChanged -= ShowTools;

    private void ShowTools()
    {
        foreach (AlchemyToolProp prop in tools) prop.gameObject.SetActive(PartyLessons.HasMade(prop.Tool));
    }
}
