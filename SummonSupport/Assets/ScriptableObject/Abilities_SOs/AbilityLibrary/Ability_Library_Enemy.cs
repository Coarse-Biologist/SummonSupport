using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[CreateAssetMenu(fileName = "AbilityLibrary", menuName = "Ability/Enemy Ability Library")]
public class Ability_Library_Enemy : ScriptableObject
{
    [field: SerializeField] public Ability defaultAttack;


    [System.Serializable]
    public struct ElementCategories
    {
        public Element Element;
        public List<Ability> Ability;
    }

    public ElementCategories[] EnemyAbilities;


    public List<Ability> GetAbilityForElementAndLevel(Element element, int level)
    {
        List<Ability> abilities = new();
        foreach (ElementCategories e in EnemyAbilities)
        {
            if (e.Element == element && e.Ability != null)
            {
                for (int i = 0; i == level; i++)

                    if (e.Element == element && e.Ability != null && e.Ability[i] != null)
                    {
                        abilities.Add(e.Ability[i]);
                        Debug.Log($"level: {level} Adding {e.Ability}");
                    }
                break;
            }
        }
        return abilities;
    }

}

