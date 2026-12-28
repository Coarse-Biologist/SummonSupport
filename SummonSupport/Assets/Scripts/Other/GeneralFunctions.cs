using System;
using UnityEngine;


public static class GeneralFunctions
{
    /// <summary>
    /// The turn, in degrees, of item <paramref name="index"/> of <paramref name="count"/> spread evenly around the middle,
    /// <paramref name="spacing"/> degrees apart (e.g. 3 shots 10 degrees apart: -10, 0, 10).
    /// </summary>
    public static float FanAngle(int index, int count, float spacing)
    {
        return spacing * (index - (count - 1) / 2f);
    }


    /// <summary>Rounds up as often as the fraction says (2.3: 3 in 30% of cases, else 2), so many small amounts add up right.</summary>
    public static int RoundByChance(float value)
    {
        // A whole number can be a hair off after multiplying.
        int whole = Mathf.FloorToInt(value + 0.0001f);
        return UnityEngine.Random.value < value - whole ? whole + 1 : whole;
    }

    public static string GetCleanEnumString<Enum>(Enum modEnum)
    {
        return System.Text.RegularExpressions.Regex.Replace(modEnum.ToString(), "(?<!^)([A-Z])", " $1");
    }
    public static Element GetRandomElement()
    {
        return (Element)UnityEngine.Random.Range(1, System.Enum.GetValues(typeof(Element)).Length); // not 0, which is element.None
    }


}
