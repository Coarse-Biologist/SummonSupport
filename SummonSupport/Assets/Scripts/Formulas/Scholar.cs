using UnityEngine;

/// <summary>Decides what the player's elements are about. A player can have only one.</summary>
public abstract class Scholar : Formula_SO
{
    protected override bool Excludes(Formula_SO other) => other is Scholar || base.Excludes(other);
}
