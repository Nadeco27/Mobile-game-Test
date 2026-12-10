using System;
using System.IO;
using StudioClock.Dialogue;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Builds the opening signature beat: full-screen dialogue-coloured backdrop, the paper sprite
    /// and the tappable sign box. Re-running replaces only the generated root and re-wires the router.
    /// </summary>
    public static class SignatureIntroSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/MainScene.unity";
        private const string PaperSpritePath = "Assets/_Project/Art/Sprites/Paper File.png";
        private const string SignatureSpritePath = "Assets/_Project/Art/Sprites/Sign.png";
        private const string RootName = "SignatureIntroRoot";
        private const string SequenceId = "intro";

        // Keep in sync with DialogueSetup.OverlayColor so the overlay swap is invisible.
        private static readonly Color OverlayColor = new Color32(6, 9, 16, 210);
        private static readonly Color GoldColor = new Color32(255, 200, 92, 255);
        private static readonly Vector2 PaperSize = new Vector2(760f, 1000f);
        private static readonly Vector2 RestPosition = new Vector2(0f, -20f);

        // The sign box inside Paper File.png (490 x 645), measured from its bottom-left corner.
        private static readonly Vector2 SignBoxMin = new Vector2(113f / 490f, 38f / 645f);
        private static readonly Vector2 SignBoxMax = new Vector2(368f / 490f, 134f / 645f);

        [MenuItem("StudioClock/Build Signature Intro")]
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
                Sprite paperSprite = LoadSprite(PaperSpritePath);
                Sprite signatureSprite = LoadSprite(SignatureSpritePath);

                Scene scene = EditorSceneManager.GetActiveScene();
                if (scene.path != ScenePath)
                {
                    scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }

                GameObject uiRootObject = GameObject.Find("UIRoot");
                if (uiRootObject == null)
                {
                    throw new IOException("UIRoot missing - run the stage 3 builder first.");
                }

                RectTransform uiRoot = (RectTransform)uiRootObject.transform;
                Transform existing = uiRoot.Find(RootName);
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }

                SignatureIntroSequence intro = BuildIntroRoot(uiRoot, paperSprite, signatureSprite);
                PreDialogueSequenceDirector director = WireDirector(intro);
                WireDialogueDirector(director);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();

                Debug.Log("[SignatureIntro] Intro built and routed to the 'intro' dialogue.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[SignatureIntro] Setup failed: {exception}");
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

        private static SignatureIntroSequence BuildIntroRoot(
            RectTransform uiRoot,
            Sprite paperSprite,
            Sprite signatureSprite)
        {
            GameObject rootObject = new GameObject(
                RootName,
                typeof(RectTransform),
                typeof(Image),
                typeof(CanvasGroup),
                typeof(SignatureIntroSequence));
            rootObject.transform.SetParent(uiRoot, false);
            // Above the dialogue, below the idle reward panel so an offline reward stays readable.
            rootObject.transform.SetAsLastSibling();
            Transform idleOverlay = uiRoot.Find("IdleRewardOverlay");
            if (idleOverlay != null)
            {
                rootObject.transform.SetSiblingIndex(idleOverlay.GetSiblingIndex());
            }

            RectTransform rootRect = rootObject.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            Image overlayImage = rootObject.GetComponent<Image>();
            overlayImage.color = OverlayColor;
            overlayImage.raycastTarget = true;

            CanvasGroup overlayGroup = rootObject.GetComponent<CanvasGroup>();
            overlayGroup.alpha = 0f;
            overlayGroup.interactable = false;
            overlayGroup.blocksRaycasts = false;

            GameObject paperObject = new GameObject(
                "Paper",
                typeof(RectTransform),
                typeof(Image),
                typeof(Shadow));
            paperObject.transform.SetParent(rootObject.transform, false);
            RectTransform paperRect = paperObject.GetComponent<RectTransform>();
            paperRect.anchorMin = new Vector2(0.5f, 0.5f);
            paperRect.anchorMax = new Vector2(0.5f, 0.5f);
            paperRect.pivot = new Vector2(0.5f, 0.5f);
            paperRect.anchoredPosition = RestPosition;
            paperRect.sizeDelta = PaperSize;

            Image paperImage = paperObject.GetComponent<Image>();
            paperImage.sprite = paperSprite;
            paperImage.preserveAspect = true;
            paperImage.raycastTarget = false;

            Shadow paperShadow = paperObject.GetComponent<Shadow>();
            paperShadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
            paperShadow.effectDistance = new Vector2(10f, -14f);
            paperShadow.useGraphicAlpha = true;

            Button signButton = BuildSignArea(paperRect);
            Image signatureImage = BuildSignature(paperRect, paperSprite, signatureSprite);

            SignatureIntroSequence intro = rootObject.GetComponent<SignatureIntroSequence>();
            SerializedObject serializedIntro = new SerializedObject(intro);
            serializedIntro.FindProperty("_sequenceId").stringValue = SequenceId;
            serializedIntro.FindProperty("_overlayGroup").objectReferenceValue = overlayGroup;
            serializedIntro.FindProperty("_paperRect").objectReferenceValue = paperRect;
            serializedIntro.FindProperty("_signatureImage").objectReferenceValue = signatureImage;
            serializedIntro.FindProperty("_signButton").objectReferenceValue = signButton;
            serializedIntro.FindProperty("_signHintGroup").objectReferenceValue =
                paperRect.Find("SignArea/SignHint")?.GetComponent<CanvasGroup>();
            serializedIntro.FindProperty("_restPosition").vector2Value = RestPosition;
            serializedIntro.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(intro);

            return intro;
        }

        private static Button BuildSignArea(RectTransform paperRect)
        {
            GameObject areaObject = new GameObject(
                "SignArea",
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            areaObject.transform.SetParent(paperRect, false);

            RectTransform areaRect = areaObject.GetComponent<RectTransform>();
            areaRect.anchorMin = SignBoxMin;
            areaRect.anchorMax = SignBoxMax;
            areaRect.offsetMin = Vector2.zero;
            areaRect.offsetMax = Vector2.zero;

            Image areaImage = areaObject.GetComponent<Image>();
            // Alpha zero keeps the box invisible while the graphic still receives taps.
            areaImage.color = new Color(1f, 1f, 1f, 0f);
            areaImage.raycastTarget = true;

            Button button = areaObject.GetComponent<Button>();
            button.targetGraphic = areaImage;
            button.transition = Selectable.Transition.None;
            button.interactable = false;

            GameObject hintObject = new GameObject(
                "SignHint",
                typeof(RectTransform),
                typeof(Image),
                typeof(Outline),
                typeof(CanvasGroup));
            hintObject.transform.SetParent(areaObject.transform, false);

            RectTransform hintRect = hintObject.GetComponent<RectTransform>();
            hintRect.anchorMin = Vector2.zero;
            hintRect.anchorMax = Vector2.one;
            hintRect.offsetMin = new Vector2(2f, 2f);
            hintRect.offsetMax = new Vector2(-2f, -2f);

            Image hintImage = hintObject.GetComponent<Image>();
            hintImage.color = new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0.12f);
            hintImage.raycastTarget = false;

            Outline hintOutline = hintObject.GetComponent<Outline>();
            hintOutline.effectColor = new Color(GoldColor.r, GoldColor.g, GoldColor.b, 0.75f);
            hintOutline.effectDistance = new Vector2(3f, -3f);

            CanvasGroup hintGroup = hintObject.GetComponent<CanvasGroup>();
            hintGroup.alpha = 0f;
            hintGroup.interactable = false;
            hintGroup.blocksRaycasts = false;

            return button;
        }

        private static Image BuildSignature(
            RectTransform paperRect,
            Sprite paperSprite,
            Sprite signatureSprite)
        {
            GameObject signatureObject = new GameObject(
                "Signature",
                typeof(RectTransform),
                typeof(Image));
            signatureObject.transform.SetParent(paperRect, false);

            // Sign.png is an ink sub-rect of the same 490 x 645 canvas. Its texture rect maps the
            // signature onto the printed box regardless of the paper's on-screen size.
            Rect paperPixels = paperSprite.textureRect;
            Rect signaturePixels = signatureSprite.textureRect;

            RectTransform signatureRect = signatureObject.GetComponent<RectTransform>();
            signatureRect.anchorMin = new Vector2(
                signaturePixels.xMin / paperPixels.width,
                signaturePixels.yMin / paperPixels.height);
            signatureRect.anchorMax = new Vector2(
                signaturePixels.xMax / paperPixels.width,
                signaturePixels.yMax / paperPixels.height);
            signatureRect.offsetMin = Vector2.zero;
            signatureRect.offsetMax = Vector2.zero;

            Image signatureImage = signatureObject.GetComponent<Image>();
            signatureImage.sprite = signatureSprite;
            signatureImage.preserveAspect = true;
            signatureImage.raycastTarget = false;
            signatureImage.type = Image.Type.Filled;
            signatureImage.fillMethod = Image.FillMethod.Horizontal;
            signatureImage.fillOrigin = 0;
            signatureImage.fillClockwise = false;
            signatureImage.fillAmount = 0f;

            return signatureImage;
        }

        private static PreDialogueSequenceDirector WireDirector(SignatureIntroSequence intro)
        {
            GameObject managers = GameObject.Find("GameManagers");
            if (managers == null)
            {
                throw new IOException("GameManagers missing from MainScene.");
            }

            PreDialogueSequenceDirector director =
                managers.GetComponent<PreDialogueSequenceDirector>();
            if (director == null)
            {
                director = managers.AddComponent<PreDialogueSequenceDirector>();
            }

            SerializedObject serializedDirector = new SerializedObject(director);
            SerializedProperty sequenceArray = serializedDirector.FindProperty("_sequences");
            sequenceArray.arraySize = 1;
            sequenceArray.GetArrayElementAtIndex(0).objectReferenceValue = intro;
            serializedDirector.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(director);

            return director;
        }

        private static void WireDialogueDirector(PreDialogueSequenceDirector director)
        {
            DialogueDirector dialogueDirector =
                UnityEngine.Object.FindFirstObjectByType<DialogueDirector>(FindObjectsInactive.Include);
            if (dialogueDirector == null)
            {
                throw new IOException("DialogueDirector missing - run Build Dialogue System first.");
            }

            SerializedObject serializedDialogueDirector = new SerializedObject(dialogueDirector);
            serializedDialogueDirector.FindProperty("_preDialogueDirector").objectReferenceValue = director;
            serializedDialogueDirector.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dialogueDirector);
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new IOException($"Sprite missing at {path}.");
            }

            return sprite;
        }
    }
}
