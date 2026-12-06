using System;
using System.Globalization;
using System.IO;
using System.Text;
using StudioClock.Clock;
using StudioClock.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StudioClock.EditorTools
{
    /// <summary>
    /// Headless acceptance check: 60 simulated clicks must yield 60 s, 60 gold and correct hand angles.
    /// Runs in a throwaway additive scene so MainScene is never dirtied.
    /// </summary>
    public static class Stage2Verification
    {
        private const double Tolerance = 0.02;
        private const double TimeTolerance = 0.0000001;

        public static void Run()
        {
            StringBuilder report = new StringBuilder();
            bool passed = true;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            try
            {
                ClockEconomyManager manager = new GameObject("VerifyManager").AddComponent<ClockEconomyManager>();
                manager.SetPassiveProgressionEnabled(false);

                GameObject clockObject = new GameObject("VerifyClock", typeof(RectTransform));
                RectTransform secondHand = CreateHand(clockObject.transform, "SecondHand");
                RectTransform minuteHand = CreateHand(clockObject.transform, "MinuteHand");
                RectTransform hourHand = CreateHand(clockObject.transform, "HourHand");

                WallClockController clock = clockObject.AddComponent<WallClockController>();
                clock.Initialize(manager, secondHand, minuteHand, hourHand);

                manager.RegisterClockClick();
                clock.ApplyTime(manager.TotalSeconds);

                passed &= Check(report, "single click time = 1s", manager.TotalSeconds, 1.0, TimeTolerance);
                passed &= Check(report, "single click gold = 1", manager.CurrentGold, 1.0, TimeTolerance);
                passed &= Check(report, "single click second hand = -6 deg", ReadAngle(secondHand), -6.0, Tolerance);
                passed &= Check(report, "single click minute hand = -0.1 deg", ReadAngle(minuteHand), -0.1, Tolerance);
                passed &= Check(report, "single click hour hand = -0.00833 deg", ReadAngle(hourHand), -0.008333, Tolerance);

                for (int click = 1; click < 60; click++)
                {
                    manager.RegisterClockClick();
                }

                clock.ApplyTime(manager.TotalSeconds);

                passed &= Check(report, "60 clicks time = 60s", manager.TotalSeconds, 60.0, TimeTolerance);
                passed &= Check(report, "60 clicks gold = 60", manager.CurrentGold, 60.0, TimeTolerance);
                passed &= Check(report, "60 clicks second hand = 0 deg (full turn)", ReadAngle(secondHand), 0.0, Tolerance);
                passed &= Check(report, "60 clicks minute hand = -6 deg", ReadAngle(minuteHand), -6.0, Tolerance);
                passed &= Check(report, "60 clicks hour hand = -0.5 deg", ReadAngle(hourHand), -0.5, Tolerance);

                clock.SetSmoothSecondHand(false);
                manager.AdvanceTime(1.5);
                clock.ApplyTime(manager.TotalSeconds);

                passed &= Check(report, "snapped second hand stays = -6 deg at 61.5s", ReadAngle(secondHand), -6.0, Tolerance);
                passed &= Check(report, "snapped minute hand = -6.15 deg at 61.5s", ReadAngle(minuteHand), -6.15, Tolerance);
                passed &= Check(report, "snapped hour hand = -0.5125 deg at 61.5s", ReadAngle(hourHand), -0.5125, Tolerance);
                passed &= Check(report, "61 whole seconds award 61 gold", manager.CurrentGold, 61.0, TimeTolerance);
            }
            catch (Exception exception)
            {
                passed = false;
                report.AppendLine($"FAIL exception: {exception}");
            }

            report.AppendLine(passed ? "RESULT: PASS" : "RESULT: FAIL");
            File.WriteAllText("Logs/stage2_verify.log", report.ToString());
            Debug.Log("[Stage2] Verification " + (passed ? "PASS" : "FAIL"));
            EditorApplication.Exit(passed ? 0 : 1);
        }

        private static RectTransform CreateHand(Transform parent, string name)
        {
            GameObject handObject = new GameObject(name, typeof(RectTransform));
            handObject.transform.SetParent(parent, false);
            return handObject.GetComponent<RectTransform>();
        }

        private static double ReadAngle(RectTransform hand)
        {
            return Mathf.DeltaAngle(0f, hand.localEulerAngles.z);
        }

        private static bool Check(StringBuilder report, string label, double actual, double expected, double tolerance)
        {
            bool isMatch = Math.Abs(actual - expected) <= tolerance;
            string status = isMatch ? "PASS" : "FAIL";
            report.AppendLine(
                $"{status} {label} | actual={actual.ToString("0.#####", CultureInfo.InvariantCulture)} " +
                $"expected={expected.ToString("0.#####", CultureInfo.InvariantCulture)}");
            return isMatch;
        }
    }
}
