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


    public static string GetCleanEnumString<Enum>(Enum modEnum)
    {
        return System.Text.RegularExpressions.Regex.Replace(modEnum.ToString(), "(?<!^)([A-Z])", " $1");
    }
    public static Element GetRandomElement()
    {
        return (Element)UnityEngine.Random.Range(1, System.Enum.GetValues(typeof(Element)).Length); // not 0, which is element.None
    }


}
