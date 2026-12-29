/// <summary>Sets the starting alchemic knowledge for the chosen element. Each player has their own alchemy inventory.</summary>
public class StartingKnowledgeStep : ICharacterCreationStep
{
    public void Apply(CharacterCreationContext context)
    {
        if (context.Data.Element == Element.None) return;
        AlchemyInventory alchemy = context.Player.Alchemy;
        // At least the profile's amount, so knowledge raised on the player prefab (for testing) isn't lowered.
        // What the party's notes gave them on joining comes on top.
        int fromNotes = alchemy.KnowledgeFromNotes(context.Data.Element);
        int current = alchemy.GetElementalKnowledge(context.Data.Element) - fromNotes;
        alchemy.SetElementalKnowledge(context.Data.Element, System.Math.Max(current, context.Profile.StartingKnowledge) + fromNotes);
    }
}
