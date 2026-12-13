using UnityEngine;

public interface I_ResourceBar
{
    public void AddStatusEffectSymbol(StatusEffects status, int stacks);

    public void HighlightHealthbar(float duration);
    public void AlterHPBarColorForPlayer(Color color);
}
