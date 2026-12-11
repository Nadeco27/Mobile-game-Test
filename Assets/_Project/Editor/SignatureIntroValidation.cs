using System;
using System.IO;
using System.Text;
using StudioClock.Dialogue;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless acceptance check for the opening signature beat: scene hierarchy, sprite wiring,
    /// tappable sign box coverage, reusable router registration and DialogueDirector hookup.
    /// </summary>
    public static class SignatureIntroValidation
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string PaperSpritePath = "Assets/_Project/Art/Sprites/Paper File.png";
        private const string SignatureSpritePath = "Assets/_Project/Art/Sprites/Sign.png";
        private const string RootName = "SignatureIntroRoot";
        private const float FloatTolerance = 0.002f;

        public static void Run()
        {
            StringBuilder report = new StringBuilder();
            bool passed = true;

            try
            {
                passed &= ValidateScene(report);
            }
            catch (Exception exception)
            {
                passed = false;
                report.AppendLine($"FAIL exception: {exception}");
            }

            report.AppendLine(passed ? "RESULT: PASS" : "RESULT: FAIL");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/signature_intro_verify.log", report.ToString());
            Debug.Log("[SignatureIntro] Validation " + (passed ? "PASS" : "FAIL"));
            EditorApplication.Exit(passed ? 0 : 1);
        }

        private static bool ValidateScene(StringBuilder report)
        {
            bool passed = true;
            Scene scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject uiRootObject = GameObject.Find("UIRoot");
            passed &= Check(report, "UIRoot exists", uiRootObject != null);
            if (uiRootObject == null)
            {
                return false;
            }

            Transform uiRoot = uiRootObject.transform;
            Transform root = uiRoot.Find(RootName);
            passed &= Check(report, "signature intro root exists", root != null);
            if (root == null)
            {
                return false;
            }

            Transform dialogueRoot = uiRoot.Find("DialogueRoot");
            passed &= Check(report, "intro renders above dialogue", dialogueRoot != null &&
                root.GetSiblingIndex() > dialogueRoot.GetSiblingIndex());

            Transform idleOverlay = uiRoot.Find("IdleRewardOverlay");
            passed &= Check(report, "intro renders below idle reward", idleOverlay == null ||
                root.GetSiblingIndex() < idleOverlay.GetSiblingIndex());

            CanvasGroup overlayGroup = root.GetComponent<CanvasGroup>();
            passed &= Check(report, "overlay canvas group exists", overlayGroup != null);
            if (overlayGroup != null)
            {
                passed &= Check(report, "overlay starts hidden", overlayGroup.alpha <= 0.001f);
                passed &= Check(report, "overlay skips input", !overlayGroup.interactable);
                passed &= Check(report, "overlay skips rays", !overlayGroup.blocksRaycasts);
            }

            Image overlayImage = root.GetComponent<Image>();
            passed &= Check(report, "overlay backdrop exists", overlayImage != null);
            passed &= Check(report, "overlay uses dialogue colour",
                overlayImage != null && Matches(overlayImage.color, new Color32(6, 9, 16, 210)));
            passed &= Check(report, "overlay blocks taps while visible",
                overlayImage != null && overlayImage.raycastTarget);

            SignatureIntroSequence intro = root.GetComponent<SignatureIntroSequence>();
            passed &= Check(report, "signature sequence component exists", intro != null);
            if (intro == null)
            {
                return false;
            }

            SerializedObject serializedIntro = new SerializedObject(intro);
            passed &= Check(report, "sequence id is intro",
                serializedIntro.FindProperty("_sequenceId").stringValue == "intro");
            passed &= Check(report, "overlay group wired",
                serializedIntro.FindProperty("_overlayGroup").objectReferenceValue == overlayGroup);

            Transform paper = root.Find("Paper");
            passed &= Check(report, "paper exists", paper != null);
            if (paper == null)
            {
                return false;
            }

            RectTransform paperRect = paper.GetComponent<RectTransform>();
            Image paperImage = paper.GetComponent<Image>();
            Sprite paperSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PaperSpritePath);
            passed &= Check(report, "paper sprite loads", paperSprite != null);
            passed &= Check(report, "paper uses Paper File.png",
                paperImage != null && paperImage.sprite == paperSprite);
            passed &= Check(report, "paper keeps aspect",
                paperImage != null && paperImage.preserveAspect);
            passed &= Check(report, "paper does not eat taps",
                paperImage != null && !paperImage.raycastTarget);
            passed &= Check(report, "paper has a drop shadow", paper.GetComponent<Shadow>() != null);
            passed &= Check(report, "paper rect wired",
                serializedIntro.FindProperty("_paperRect").objectReferenceValue == paperRect);

            Transform area = paper.Find("SignArea");
            passed &= Check(report, "sign area exists", area != null);
            Button signButton = area != null ? area.GetComponent<Button>() : null;
            Image areaImage = area != null ? area.GetComponent<Image>() : null;
            passed &= Check(report, "sign area button exists", signButton != null);
            passed &= Check(report, "sign area is tappable",
                areaImage != null && areaImage.raycastTarget);
            passed &= Check(report, "sign area is invisible",
                areaImage != null && areaImage.color.a <= 0.001f);
            passed &= Check(report, "sign area starts locked",
                signButton != null && !signButton.interactable);
            passed &= Check(report, "sign button wired",
                serializedIntro.FindProperty("_signButton").objectReferenceValue == signButton);

            passed &= Check(report, "sign box covers the printed box",
                area != null && CoversPrintedBox(signButton));

            CanvasGroup hintGroup = area != null
                ? area.Find("SignHint")?.GetComponent<CanvasGroup>()
                : null;
            passed &= Check(report, "sign hint exists", hintGroup != null);
            passed &= Check(report, "sign hint starts hidden",
                hintGroup != null && hintGroup.alpha <= 0.001f);
            passed &= Check(report, "sign hint wired",
                serializedIntro.FindProperty("_signHintGroup").objectReferenceValue == hintGroup);

            Transform signature = paper.Find("Signature");
            Image signatureImage = signature != null ? signature.GetComponent<Image>() : null;
            Sprite signatureSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SignatureSpritePath);
            passed &= Check(report, "signature sprite loads", signatureSprite != null);
            passed &= Check(report, "signature uses Sign.png",
                signatureImage != null && signatureImage.sprite == signatureSprite);
            passed &= Check(report, "signature writes left to right",
                signatureImage != null &&
                signatureImage.type == Image.Type.Filled &&
                signatureImage.fillMethod == Image.FillMethod.Horizontal &&
                signatureImage.fillOrigin == 0);
            passed &= Check(report, "signature starts empty",
                signatureImage != null && signatureImage.fillAmount <= 0.001f);
            passed &= Check(report, "signature keeps aspect",
                signatureImage != null && signatureImage.preserveAspect);
            passed &= Check(report, "signature does not eat taps",
                signatureImage != null && !signatureImage.raycastTarget);
            passed &= Check(report, "signature drawn above hint",
                signature != null && area != null &&
                signature.GetSiblingIndex() > area.GetSiblingIndex());
            passed &= Check(report, "signature image wired",
                serializedIntro.FindProperty("_signatureImage").objectReferenceValue ==
                signatureImage);
            passed &= Check(report, "signature covers the ink area",
                signatureImage != null && CoversSignatureInk(signatureImage));

            passed &= Check(report, "sequence is registered with the router", RouteCount(intro) == 1);
            passed &= Check(report, "dialogue director uses the router", DialogueUsesRouter());

            DialogueSequenceSO opening = AssetDatabase.LoadAssetAtPath<DialogueSequenceSO>(
                "Assets/_Project/ScriptableObjects/Dialogue/SO_Dialogue_00_Intro.asset");
            passed &= Check(report, "opening dialogue id matches intro",
                opening != null && opening.DialogueId == "intro");

            return passed;
        }

        private static bool CoversPrintedBox(Button signButton)
        {
            RectTransform areaRect = signButton != null
                ? signButton.transform as RectTransform
                : null;
            if (areaRect == null)
            {
                return false;
            }

            // Printed box in Paper File.png (490 x 645), measured from the bottom-left corner.
            const float BoxMinX = 113f / 490f;
            const float BoxMaxX = 368f / 490f;
            const float BoxMinY = 38f / 645f;
            const float BoxMaxY = 134f / 645f;

            return areaRect.anchorMin.x <= BoxMinX + FloatTolerance &&
                   areaRect.anchorMax.x >= BoxMaxX - FloatTolerance &&
                   areaRect.anchorMin.y <= BoxMinY + FloatTolerance &&
                   areaRect.anchorMax.y >= BoxMaxY - FloatTolerance;
        }

        private static bool CoversSignatureInk(Image signatureImage)
        {
            RectTransform signatureRect = signatureImage.transform as RectTransform;
            if (signatureRect == null)
            {
                return false;
            }

            // Sign.png ink inside its 490 x 645 canvas, measured from the bottom-left corner.
            const float InkMinX = 129f / 490f;
            const float InkMaxX = 345f / 490f;
            const float InkMinY = 48f / 645f;
            const float InkMaxY = 115f / 645f;

            return signatureRect.anchorMin.x <= InkMinX + FloatTolerance &&
                   signatureRect.anchorMax.x >= InkMaxX - FloatTolerance &&
                   signatureRect.anchorMin.y <= InkMinY + FloatTolerance &&
                   signatureRect.anchorMax.y >= InkMaxY - FloatTolerance;
        }

        private static int RouteCount(SignatureIntroSequence intro)
        {
            PreDialogueSequenceDirector director = FindDirector();
            if (director == null)
            {
                return 0;
            }

            SerializedObject serialized = new SerializedObject(director);
            SerializedProperty sequences = serialized.FindProperty("_sequences");
            int matches = 0;
            for (int index = 0; index < sequences.arraySize; index++)
            {
                if (sequences.GetArrayElementAtIndex(index).objectReferenceValue == intro)
                {
                    matches++;
                }
            }

            return matches;
        }

        private static bool DialogueUsesRouter()
        {
            PreDialogueSequenceDirector director = FindDirector();
            DialogueDirector dialogueDirector =
                UnityEngine.Object.FindFirstObjectByType<DialogueDirector>(FindObjectsInactive.Include);
            if (director == null || dialogueDirector == null)
            {
                return false;
            }

            SerializedObject serialized = new SerializedObject(dialogueDirector);
            return serialized.FindProperty("_preDialogueDirector").objectReferenceValue == director;
        }

        private static PreDialogueSequenceDirector FindDirector()
        {
            GameObject managers = GameObject.Find("GameManagers");
            return managers != null ? managers.GetComponent<PreDialogueSequenceDirector>() : null;
        }

        private static bool Matches(Color actual, Color32 expected)
        {
            return Mathf.Abs(actual.r - expected.r / 255f) <= FloatTolerance &&
                   Mathf.Abs(actual.g - expected.g / 255f) <= FloatTolerance &&
                   Mathf.Abs(actual.b - expected.b / 255f) <= FloatTolerance &&
                   Mathf.Abs(actual.a - expected.a / 255f) <= FloatTolerance;
        }

        private static bool Check(StringBuilder report, string label, bool actual)
        {
            report.AppendLine($"{(actual ? "PASS" : "FAIL")} {label}");
            return actual;
        }
    }
}
