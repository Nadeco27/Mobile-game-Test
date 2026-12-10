using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace StudioClock.UI
{
    /// <summary>
    /// Shared "+cash" popup so the clock tap and the chrono bank claim animate identically.
    /// Callers own the colour and scale so critical hits can stand out.
    /// </summary>
    public static class FloatingCashPopup
    {
        // Index 0 of the TMP sprite asset assigned on GoldText and FloatingFeedback.
        // White wrapper stops the gold text color from tinting the cash sprite.
        public const string CurrencyIconTag = "<color=#FFFFFF><sprite=0></color>";
        public const string CashTextColorHex = "#FFC85C";

        public static readonly Color CashTextColor = new Color32(255, 200, 92, 255);

        public static void Spawn(
            TMP_Text prefab,
            RectTransform anchor,
            double cash,
            Color amountColor,
            float scale,
            float horizontalJitter,
            float riseDistance,
            float duration,
            Action onReleased)
        {
            if (prefab == null || anchor == null)
            {
                return;
            }

            TMP_Text instance = UnityEngine.Object.Instantiate(prefab, anchor);
            RectTransform instanceRect = (RectTransform)instance.transform;
            instance.text =
                $"<color=#{ColorUtility.ToHtmlStringRGB(amountColor)}>" +
                $"+{NumberFormatter.FormatDecimal(cash)}</color> {CurrencyIconTag}";
            instanceRect.anchoredPosition = new Vector2(
                UnityEngine.Random.Range(-horizontalJitter, horizontalJitter),
                0f);
            instanceRect.localScale = Vector3.one * scale;
            instance.alpha = 1f;

            CanvasGroup canvasGroup = instance.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.DOFade(0f, duration).SetEase(Ease.InQuad);
            }

            instanceRect
                .DOAnchorPosY(instanceRect.anchoredPosition.y + riseDistance, duration)
                .SetEase(Ease.OutCubic)
                .OnComplete(() =>
                {
                    onReleased?.Invoke();
                    if (instance != null)
                    {
                        UnityEngine.Object.Destroy(instance.gameObject);
                    }
                });
        }
    }
}
