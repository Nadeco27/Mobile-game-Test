using StudioClock.Data;
using UnityEditor;
using UnityEngine;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Adds a one-click audition button plus a short acoustic summary to the voice assets.
    /// </summary>
    [CustomEditor(typeof(CharacterVoiceProfileSO))]
    public sealed class CharacterVoiceProfileEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            CharacterVoiceProfileSO profile = (CharacterVoiceProfileSO)target;

            GUILayout.Space(10f);
            if (GUILayout.Button("Test Voice Sample", GUILayout.Height(32f)))
            {
                profile.TestVoiceSample();
            }

            EditorGUILayout.HelpBox(
                $"Pitch {profile.BasePitchHz:0} Hz   Formant x{profile.FormantScale:0.00}   " +
                $"Speed x{profile.SpeakingSpeedMultiplier:0.00}   " +
                $"Wobble {profile.WobbleRateHz:0.0} Hz x{profile.WobbleDepth:0.000}",
                MessageType.None);
        }
    }
}
