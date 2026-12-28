using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What finishes a tutorial step.</summary>
public enum TutorialGoal
{
    /// <summary>Nothing more than reading its lines: the step ends when the last one is continued.</summary>
    None,
    /// <summary>Walking up to the step's marker (TutorialMarker.Reach).</summary>
    Reach,
    /// <summary>Gathering the remains of the dead creature (TutorialRemains): Interact beside it.</summary>
    GatherRemains,
    /// <summary>Picking up every part the remains left.</summary>
    PickUpParts,
    /// <summary>Opening the alchemy bench.</summary>
    UseBench,
    /// <summary>Crafting a minion at the bench.</summary>
    CraftMinion,
    /// <summary>Leaving the bench.</summary>
    LeaveBench,
    /// <summary>Sending a minion somewhere (CommandMinion).</summary>
    CommandMinion,
    /// <summary>Calling the minions back (MinionFollowPlayer).</summary>
    CallMinion,
    /// <summary>Walking out along the path, to the village (SceneExit).</summary>
    LeaveArea,
    /// <summary>Seeing the step's marker: on screen, near enough and not behind anything (TutorialMarker.SeenWithin).</summary>
    See,
}

/// <summary>
/// The tutorial, step by step: every line the player reads and every hint shown, in one asset to edit
/// (ScriptableObject/Tutorial/Tutorial.asset). TutorialDirector plays it in the tutorial level.
///
/// A step first shows its lines, one at a time in the dark dialogue box, each with Continue; then its hint stays on
/// screen and its marker glows until its goal is done, and the next step starts.
/// </summary>
[CreateAssetMenu(menuName = "Summon Support/Tutorial")]
public class Tutorial_SO : ScriptableObject
{
    [Serializable]
    public class Line
    {
        [Tooltip("On: the player says it (shown with their name). Off: a plain note, with no name.")]
        public bool byPlayer = true;
        [TextArea(1, 4)] public string text = "";

        public Line() { }
        public Line(string text, bool byPlayer = true)
        {
            this.text = text;
            this.byPlayer = byPlayer;
        }
    }

    [Serializable]
    public class Step
    {
        [Tooltip("Only for you, to find the step.")]
        public string name = "";
        [Tooltip("Shown one after another in the dialogue box when the step starts, each with Continue.")]
        public List<Line> lines = new();
        [Tooltip("The short instruction shown on screen until the goal is done. Empty: none. Name controls by their action in braces, e.g. {Interact}: the player reads what it is bound to.")]
        public string hint = "";
        public TutorialGoal goal = TutorialGoal.None;
        [Tooltip("The id of the TutorialMarker that glows while the step is open, and that Reach walks up to. Empty: none.")]
        public string marker = "";

        public Step() { }
        public Step(string name, TutorialGoal goal, string hint, string marker, params Line[] lines)
        {
            this.name = name;
            this.goal = goal;
            this.hint = hint;
            this.marker = marker;
            this.lines = new List<Line>(lines);
        }
    }

    [Tooltip("Seconds after a line is written out before Continue can be pressed, so a held key does not skip it.")]
    [Min(0)] public float continueDelay = 0.35f;
    [Tooltip("Seconds per letter while a line is written out.")]
    [Min(0)] public float letterSeconds = 0.025f;

    public List<Step> steps = new()
    {
        new("Look around", TutorialGoal.See, "Look around   ({Move})", TutorialMarker.Remains),
        new("Go closer", TutorialGoal.Reach, "", TutorialMarker.Remains,
            new Line("What in the devil is that?...")),
        new("Find the creature", TutorialGoal.GatherRemains, "{Interact} to gather its remains", TutorialMarker.Remains,
            new Line("A spider?.. it's the size of a dog!")),
        new("Pick up the parts", TutorialGoal.PickUpParts, "Pick up the parts", TutorialMarker.Remains),
        new("Back to the bench", TutorialGoal.Reach, "Bring them to your workbench", TutorialMarker.Bench),
        new("Use the bench", TutorialGoal.UseBench, "{Interact} to use the bench", TutorialMarker.Bench,
            new Line("Let's take a look at this little wretch...")),
        new("Craft a minion", TutorialGoal.CraftMinion, "", "",
            new Line("The creature has some strange organs I have never seen before... and what is this?... a biological battery?"),
            new Line("I can make something with this... or someone.")),
        new("Leave the bench", TutorialGoal.LeaveBench, "Leave the bench   (Quit)", "",
            new Line("It lives...")),
        new("Command it", TutorialGoal.CommandMinion, "{CommandMinion}   send your minion where you aim", "",
            new Line("Your minion follows you, and fights for you.", byPlayer: false)),
        new("Call it back", TutorialGoal.CallMinion, "{MinionFollowPlayer}   call it back", ""),
        new("Upgrading", TutorialGoal.None, "", "",
            new Line("Better parts make better minions. At the bench: Minions  >  Upgrade.", byPlayer: false)),
        new("To the village", TutorialGoal.LeaveArea, "Follow the path to the village", TutorialMarker.Exit,
            new Line("The village... I should check on them.")),
    };
}
