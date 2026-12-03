using UnityEditor;
using UnityEngine;

namespace SummonSupport.Sky.Editor
{
    [CustomEditor(typeof(SkyCycleController))]
    public class SkyCycleControllerEditor : UnityEditor.Editor
    {
        static readonly (string label, float hour)[] Presets =
        {
            ("Midnight", 0f), ("Pre-dawn", 5f), ("Sunrise", 6.3f), ("Noon", 12.5f),
            ("Afternoon", 16f), ("Sunset", 18.2f), ("Dusk", 19.4f), ("Nightfall", 20.8f),
        };

        public override void OnInspectorGUI()
        {
            var c = (SkyCycleController)target;

            EditorGUILayout.Space(2);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                int h = Mathf.FloorToInt(c.timeOfDay);
                int m = Mathf.FloorToInt((c.timeOfDay - h) * 60f);
                EditorGUILayout.LabelField($"{h:00}:{m:00}  —  {c.CurrentPhase}  (sun {c.SunElevation:0}°)", EditorStyles.boldLabel);

                EditorGUI.BeginChangeCheck();
                float t = EditorGUILayout.Slider("Scrub time", c.timeOfDay, 0f, 24f);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(c, "Scrub sky time");
                    c.SetTime(t);
                    EditorUtility.SetDirty(c);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int i = 0; i < Presets.Length; i++)
                    {
                        if (i == 4) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
                        if (GUILayout.Button(Presets[i].label, EditorStyles.miniButton))
                        {
                            Undo.RecordObject(c, "Set sky time");
                            c.SetTime(Presets[i].hour);
                            EditorUtility.SetDirty(c);
                        }
                    }
                }

                if (Application.isPlaying && GUILayout.Button("Trigger lightning"))
                    c.TriggerLightning();
            }

            EditorGUILayout.Space(4);
            DrawDefaultInspector();

            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (c.profile != null && GUILayout.Button("Edit Profile"))
                    Selection.activeObject = c.profile;
                if (GUILayout.Button("Rebake Noise"))
                    SkyCycleSetup.RebakeTextures();
            }

            if (!Application.isPlaying) SceneView.RepaintAll();
        }
    }
}
