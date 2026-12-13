using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(NamedByEnumAttribute))]
public class NamedByEnumDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        // An array entry's path ends in "Array.data[index]".
        string path = property.propertyPath;
        int open = path.LastIndexOf('[');
        string[] names = ((NamedByEnumAttribute)attribute).Names;
        if (open >= 0 && int.TryParse(path.Substring(open + 1, path.Length - open - 2), out int index) && index < names.Length)
            label.text = names[index];
        EditorGUI.PropertyField(position, property, label);
    }
}
