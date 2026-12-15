using System;
using UnityEngine;

/// <summary>Labels the entries of an array indexed by an enum (such as LivingBeing's affinities) with the enum's names in the inspector.</summary>
public class NamedByEnumAttribute : PropertyAttribute
{
    public readonly string[] Names;

    public NamedByEnumAttribute(Type enumType) => Names = Enum.GetNames(enumType);
}
