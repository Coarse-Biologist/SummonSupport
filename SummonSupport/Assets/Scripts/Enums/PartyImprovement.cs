/// <summary>
/// What a note can improve for the whole party, instead of teaching a kind of ability. Each adds up every time it is
/// taught. How much one gives and how likely it is are in the balance settings; what it changes asks
/// PartyLessons.Multiplier. To add one: a value here, its default amount and weight in BalanceSettings_SO, its words in
/// NoteLesson.Describe, and the multiplier where it counts.
/// Saves store the numbers, so they never change; new ones go last.
/// </summary>
public enum PartyImprovement
{
    None = 0,
    /// <summary>More affinity from the ether put into a minion.</summary>
    EtherEfficiency = 1,
    /// <summary>More elemental knowledge, wherever it comes from.</summary>
    KnowledgeGain = 2,
    /// <summary>More health from the organs put into a minion.</summary>
    OrganEfficiency = 3,
    /// <summary>More power from the cores put into a minion.</summary>
    CoreEfficiency = 4,
    /// <summary>More damage by the players' side.</summary>
    Damage = 5,
    /// <summary>More healing by the players' side.</summary>
    Healing = 6,
    /// <summary>Skill points for each player, once (PlayerProgression.ReceiveSkillPointLessons).</summary>
    SkillPoints = 7,
}
