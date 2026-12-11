using System;
using System.Collections.Generic;
using StudioClock.Core;
using StudioClock.Dialogue;
using StudioClock.UI;
using StudioClock.Upgrades;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Authors the placeholder dialogue sets and builds the overlay plus director in MainScene.
    /// Existing assets are kept so hand-written lines survive a re-run.
    /// </summary>
    public static class DialogueSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string DialogueFolder = "Assets/_Project/ScriptableObjects/Dialogue";
        private const string FontPath = "Assets/_Project/Font/W95F SDF.asset";

        private const string SpeakerName = "Elias Vane";

        private static readonly Color OverlayColor = new Color32(6, 9, 16, 210);
        private static readonly Color PanelColor = new Color32(18, 23, 34, 255);
        private static readonly Color SpeakerColor = new Color32(255, 200, 92, 255);
        private static readonly Color BodyColor = new Color32(242, 244, 248, 255);
        private static readonly Color HintColor = new Color32(138, 147, 168, 255);

        [MenuItem("StudioClock/Build Dialogue System")]
        public static void SetupFromMenu()
        {
            Execute(false);
        }

        public static void Build()
        {
            Execute(true);
        }

        private static void Execute(bool exitWhenDone)
        {
            int exitCode = 0;

            try
            {
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                if (font == null)
                {
                    font = TMP_Settings.defaultFontAsset;
                }

                List<DialogueSequenceSO> sequences = EnsureSequences();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                // Open the scene before loading the assets: opening a scene can invalidate
                // asset instances loaded earlier in the same batch call.
                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                sequences = LoadSequences();

                DialogueView view = BuildDialogueView(font);
                WireDirector(view, sequences);
                DialogueTextEffectsSetup.ApplyTo(view);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log($"[Dialogue] Dialogue system ready. Sets: {sequences.Count}.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Dialogue] Setup failed: {exception}");
                exitCode = 1;
            }
            finally
            {
                if (exitWhenDone)
                {
                    EditorApplication.Exit(exitCode);
                }
            }
        }

        private static List<DialogueSequenceSO> EnsureSequences()
        {
            if (!AssetDatabase.IsValidFolder(DialogueFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Dialogue");
            }

            return new List<DialogueSequenceSO>
            {
                EnsureSequence(
                    "SO_Dialogue_00_Intro.asset",
                    "intro",
                    0.0,
                    (SpeakerName, "Ah. You found the old workshop."),
                    (SpeakerName, "That clock still keeps time. Every second it ticks, a little of that time turns into coin."),
                    (SpeakerName, "Tap the dial. The gears and the pendulum will do the rest."),
                    (SpeakerName, "Wake me when the money starts moving. I have upgrades to sell.")),
                EnsureSequence(
                    "SO_Dialogue_01_FirstHundred.asset",
                    "cash_100",
                    100.0,
                    (SpeakerName, "A hundred already. Not bad for cold hands."),
                    (SpeakerName, "Open the workshop below. Spend it on power, not dust.")),
                EnsureSequence(
                    "SO_Dialogue_02_FirstThousand.asset",
                    "cash_1k",
                    1000.0,
                    (SpeakerName, "One thousand. The gears are humming now."),
                    (SpeakerName, "Idle time pays while you rest. Buy the pendulum motor and let it run.")),
                EnsureSequence(
                    "SO_Dialogue_03_TenThousand.asset",
                    "cash_10k",
                    10000.0,
                    (SpeakerName, "Ten thousand. You learn faster than my last apprentice."),
                    (SpeakerName, "Keep an eye on the bank. Banked time is patience made useful.")),
                EnsureSequence(
                    "SO_Dialogue_04_HundredThousand.asset",
                    "cash_100k",
                    100000.0,
                    (SpeakerName, "One hundred thousand. The clock remembers you now."),
                    (SpeakerName, "Something older than this shop is waking up. Keep turning the hands."))
            };
        }

        private static List<DialogueSequenceSO> LoadSequences()
        {
            string[] guids = AssetDatabase.FindAssets("t:DialogueSequenceSO", new[] { DialogueFolder });
            List<DialogueSequenceSO> sequences = new List<DialogueSequenceSO>(guids.Length);

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                DialogueSequenceSO sequence = AssetDatabase.LoadAssetAtPath<DialogueSequenceSO>(path);
                if (sequence != null)
                {
                    sequences.Add(sequence);
                }
            }

            sequences.Sort((left, right) => left.TriggerCash.CompareTo(right.TriggerCash));
            return sequences;
        }

        /// <summary>
        /// Rescan after adding or removing a sequence asset; the director list is rebuilt from the folder.
        /// </summary>
        [MenuItem("StudioClock/Rewire Dialogue Sequences")]
        public static void RewireFromMenu()
        {
            try
            {
                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                DialogueView view = UnityEngine.Object.FindFirstObjectByType<DialogueView>(
                    FindObjectsInactive.Include);
                if (view == null)
                {
                    throw new InvalidOperationException("DialogueRoot missing; run Build Dialogue System first.");
                }

                List<DialogueSequenceSO> sequences = LoadSequences();
                WireDirector(view, sequences);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log($"[Dialogue] Rewired {sequences.Count} dialogue sequences.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Dialogue] Rewire failed: {exception}");
            }
        }

        private static DialogueSequenceSO EnsureSequence(
            string fileName,
            string dialogueId,
            double triggerCash,
            params (string Speaker, string Text)[] lines)
        {
            string path = $"{DialogueFolder}/{fileName}";
            DialogueSequenceSO existing = AssetDatabase.LoadAssetAtPath<DialogueSequenceSO>(path);
            if (existing != null)
            {
                return existing;
            }

            DialogueSequenceSO sequence = ScriptableObject.CreateInstance<DialogueSequenceSO>();
            AssetDatabase.CreateAsset(sequence, path);

            SerializedObject serializedSequence = new SerializedObject(sequence);
            serializedSequence.FindProperty("_dialogueId").stringValue = dialogueId;
            serializedSequence.FindProperty("_triggerCash").doubleValue = triggerCash;

            SerializedProperty lineArray = serializedSequence.FindProperty("_lines");
            lineArray.arraySize = lines.Length;
            for (int index = 0; index < lines.Length; index++)
            {
                SerializedProperty line = lineArray.GetArrayElementAtIndex(index);
                line.FindPropertyRelative("_speaker").stringValue = lines[index].Speaker;
                line.FindPropertyRelative("_text").stringValue = lines[index].Text;
            }

            serializedSequence.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(sequence);
            AssetDatabase.SaveAssets();

            return sequence;
        }

        private static DialogueView BuildDialogueView(TMP_FontAsset font)
        {
            GameObject uiRoot = GameObject.Find("UIRoot");
            if (uiRoot == null)
            {
                throw new InvalidOperationException("UIRoot missing from MainScene.");
            }

            Transform existing = uiRoot.transform.Find("DialogueRoot");
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            GameObject rootObject = new GameObject(
                "DialogueRoot",
                typeof(RectTransform),
                typeof(Image),
                typeof(DialogueView));
            rootObject.transform.SetParent(uiRoot.transform, false);
            // Last sibling keeps the overlay above the shop sheet and clock.
            rootObject.transform.SetAsLastSibling();

            RectTransform rootRect = rootObject.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            Image overlay = rootObject.GetComponent<Image>();
            overlay.color = OverlayColor;
            overlay.raycastTarget = true;

            RectTransform panel = CreatePanel(rootObject.transform);
            TMP_Text speakerText = CreateSpeakerText(panel, font);
            TMP_Text bodyText = CreateBodyText(panel, font);
            GameObject continueObject = CreateContinueHint(panel, font);

            DialogueView view = rootObject.GetComponent<DialogueView>();
            SerializedObject serializedView = new SerializedObject(view);
            serializedView.FindProperty("_speakerText").objectReferenceValue = speakerText;
            serializedView.FindProperty("_bodyText").objectReferenceValue = bodyText;
            serializedView.FindProperty("_continueIndicator").objectReferenceValue = continueObject;
            serializedView.ApplyModifiedPropertiesWithoutUndo();

            // The overlay starts hidden; the director owns its lifetime.
            rootObject.SetActive(false);

            return view;
        }

        private static RectTransform CreatePanel(Transform parent)
        {
            GameObject panelObject = new GameObject("DialoguePanel", typeof(RectTransform), typeof(Image));
            panelObject.transform.SetParent(parent, false);

            RectTransform panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0f, 0f);
            panelRect.anchorMax = new Vector2(1f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            panelRect.anchoredPosition = new Vector2(0f, 24f);
            // Negative width keeps a 20 px breathing gap on both sides of the portrait screen.
            panelRect.sizeDelta = new Vector2(-40f, 430f);

            Image panelImage = panelObject.GetComponent<Image>();
            panelImage.color = PanelColor;
            panelImage.raycastTarget = false;

            return panelRect;
        }

        private static TMP_Text CreateSpeakerText(RectTransform panel, TMP_FontAsset font)
        {
            GameObject speakerObject = new GameObject("SpeakerText", typeof(RectTransform), typeof(TextMeshProUGUI));
            speakerObject.transform.SetParent(panel, false);

            RectTransform speakerRect = speakerObject.GetComponent<RectTransform>();
            speakerRect.anchorMin = new Vector2(0f, 1f);
            speakerRect.anchorMax = new Vector2(1f, 1f);
            speakerRect.pivot = new Vector2(0f, 1f);
            speakerRect.offsetMin = new Vector2(28f, -76f);
            speakerRect.offsetMax = new Vector2(-28f, -24f);

            TextMeshProUGUI speakerText = speakerObject.GetComponent<TextMeshProUGUI>();
            speakerText.font = font;
            speakerText.fontSize = 30f;
            speakerText.alignment = TextAlignmentOptions.Left;
            speakerText.textWrappingMode = TextWrappingModes.NoWrap;
            speakerText.color = SpeakerColor;
            speakerText.raycastTarget = false;
            speakerText.text = SpeakerName;

            return speakerText;
        }

        private static TMP_Text CreateBodyText(RectTransform panel, TMP_FontAsset font)
        {
            GameObject bodyObject = new GameObject("BodyText", typeof(RectTransform), typeof(TextMeshProUGUI));
            bodyObject.transform.SetParent(panel, false);

            RectTransform bodyRect = bodyObject.GetComponent<RectTransform>();
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = new Vector2(28f, 86f);
            bodyRect.offsetMax = new Vector2(-28f, -88f);

            TextMeshProUGUI bodyText = bodyObject.GetComponent<TextMeshProUGUI>();
            bodyText.font = font;
            bodyText.fontSize = 30f;
            bodyText.enableAutoSizing = true;
            bodyText.fontSizeMin = 20f;
            bodyText.fontSizeMax = 30f;
            bodyText.alignment = TextAlignmentOptions.TopLeft;
            bodyText.textWrappingMode = TextWrappingModes.Normal;
            bodyText.color = BodyColor;
            bodyText.raycastTarget = false;
            bodyText.text = string.Empty;

            return bodyText;
        }

        private static GameObject CreateContinueHint(RectTransform panel, TMP_FontAsset font)
        {
            GameObject hintObject = new GameObject("ContinueHint", typeof(RectTransform), typeof(TextMeshProUGUI));
            hintObject.transform.SetParent(panel, false);

            RectTransform hintRect = hintObject.GetComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(1f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(1f, 0f);
            hintRect.anchoredPosition = new Vector2(-26f, 20f);
            hintRect.sizeDelta = new Vector2(360f, 36f);

            TextMeshProUGUI hintText = hintObject.GetComponent<TextMeshProUGUI>();
            hintText.font = font;
            hintText.fontSize = 20f;
            hintText.alignment = TextAlignmentOptions.Right;
            hintText.textWrappingMode = TextWrappingModes.NoWrap;
            hintText.color = HintColor;
            hintText.raycastTarget = false;
            hintText.text = "TAP TO CONTINUE";

            return hintObject;
        }

        private static void WireDirector(DialogueView view, List<DialogueSequenceSO> sequences)
        {
            GameObject managers = GameObject.Find("GameManagers");
            if (managers == null)
            {
                throw new InvalidOperationException("GameManagers missing from MainScene.");
            }

            ClockEconomyManager economyManager = UnityEngine.Object.FindFirstObjectByType<ClockEconomyManager>(
                FindObjectsInactive.Include);
            UpgradeManager upgradeManager = UnityEngine.Object.FindFirstObjectByType<UpgradeManager>(
                FindObjectsInactive.Include);
            SaveSystem saveSystem = UnityEngine.Object.FindFirstObjectByType<SaveSystem>(
                FindObjectsInactive.Include);

            if (economyManager == null || upgradeManager == null || saveSystem == null)
            {
                throw new InvalidOperationException("Economy, upgrade or save manager missing from MainScene.");
            }

            DialogueDirector director = managers.GetComponent<DialogueDirector>();
            if (director == null)
            {
                director = managers.AddComponent<DialogueDirector>();
            }

            SerializedObject serializedDirector = new SerializedObject(director);
            serializedDirector.FindProperty("_economyManager").objectReferenceValue = economyManager;
            serializedDirector.FindProperty("_upgradeManager").objectReferenceValue = upgradeManager;
            serializedDirector.FindProperty("_saveSystem").objectReferenceValue = saveSystem;
            serializedDirector.FindProperty("_dialogueView").objectReferenceValue = view;

            SerializedProperty sequenceArray = serializedDirector.FindProperty("_sequences");
            sequenceArray.arraySize = sequences.Count;
            for (int index = 0; index < sequences.Count; index++)
            {
                sequenceArray.GetArrayElementAtIndex(index).objectReferenceValue = sequences[index];
            }

            serializedDirector.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(director);

            SerializedObject check = new SerializedObject(director);
            SerializedProperty checkArray = check.FindProperty("_sequences");
            int missingReferences = 0;
            for (int index = 0; index < checkArray.arraySize; index++)
            {
                if (checkArray.GetArrayElementAtIndex(index).objectReferenceValue == null)
                {
                    missingReferences++;
                }
            }

            if (missingReferences > 0)
            {
                throw new InvalidOperationException($"{missingReferences} dialogue sequence references failed to serialize.");
            }
        }
    }
}
