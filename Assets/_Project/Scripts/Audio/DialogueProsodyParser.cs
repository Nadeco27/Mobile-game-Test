using System;
using System.Collections.Generic;
using System.Text;
using StudioClock.Data;
using UnityEngine;

namespace StudioClock.Audio
{
    /// <summary>One revealed character plus how it should sound when spoken.</summary>
    public readonly struct ProsodyStep
    {
        public ProsodyStep(char character, float delaySeconds, MumbleVowel? vowel, float pitchMultiplier, float volumeMultiplier, string sfxTrigger)
        {
            Character = character;
            DelaySeconds = delaySeconds;
            Vowel = vowel;
            PitchMultiplier = pitchMultiplier;
            VolumeMultiplier = volumeMultiplier;
            SfxTrigger = sfxTrigger;
        }

        public char Character { get; }
        public float DelaySeconds { get; }
        public MumbleVowel? Vowel { get; }
        public float PitchMultiplier { get; }
        public float VolumeMultiplier { get; }
        public string SfxTrigger { get; }
    }

    /// <summary>Parsed line. Display keeps rich-text tags; Cleaned drives timing.</summary>
    public sealed class ParsedDialogue
    {
        public ParsedDialogue(string displayText, string cleanedText, IReadOnlyList<ProsodyStep> steps)
        {
            DisplayText = displayText;
            CleanedText = cleanedText;
            Steps = steps;
        }

        public string DisplayText { get; }
        public string CleanedText { get; }
        public IReadOnlyList<ProsodyStep> Steps { get; }
    }

    /// <summary>
    /// Turns a line into per-character timing and vowel triggers. Fully deterministic:
    /// the same text always produces the same melody, so a character never drifts.
    /// </summary>
    public static class DialogueProsodyParser
    {
        // Fast enough that 0.2 s syllables overlap into continuous mumble instead of stuttering gaps.
        public const float BaseCharacterDelaySeconds = 0.025f;

        private const float CommaDelayScale = 3f;
        private const float TerminalDelayScale = 6f;
        private const float EllipsisDotDelayScale = 2f;
        private const float SpaceDelayScale = 0.7f;
        private const float LineBreakDelayScale = 4f;
        private const float SoftSpeechVolume = 0.55f;
        private const float SoftSpeechSlowdown = 1.35f;
        private const float ShoutPitchBoost = 1.12f;
        private const float ShoutVolumeBoost = 1.3f;
        private const float QuestionLift = 1.25f;
        private const float MinPitch = 0.6f;
        private const float MaxPitch = 1.6f;
        private const float MinVolume = 0.35f;
        private const float MaxVolume = 1.35f;

        public static ParsedDialogue Parse(
            string text,
            float speakingSpeedMultiplier,
            float pitchJitter,
            IReadOnlyList<InlineSfxEntry> inlineSfx)
        {
            text = text ?? string.Empty;

            string displayText = StripMarkup(text, inlineSfx, out string cleanedText, out List<SfxEvent> sfxEvents);
            int length = cleanedText.Length;
            if (length == 0)
            {
                return new ParsedDialogue(displayText, cleanedText, Array.Empty<ProsodyStep>());
            }

            BuildSegmentMaps(
                cleanedText,
                out int[] segmentStarts,
                out int[] segmentEnds,
                out char[] segmentTerminals,
                out bool[] segmentEllipsis,
                out Dictionary<int, int> questionVowelIndex);

            bool[] shoutFlags = BuildShoutFlags(cleanedText);
            bool[] softSpeech = BuildSoftSpeechFlags(segmentStarts, segmentEnds, segmentTerminals, segmentEllipsis, length);

            string[] sfxAt = new string[length];
            foreach (SfxEvent sfxEvent in sfxEvents)
            {
                int index = Mathf.Clamp(sfxEvent.Index, 0, length - 1);
                if (sfxAt[index] == null)
                {
                    sfxAt[index] = sfxEvent.Trigger;
                }
            }

            float baseDelay = BaseCharacterDelaySeconds / Mathf.Max(0.5f, speakingSpeedMultiplier);
            ProsodyStep[] steps = new ProsodyStep[length];

            for (int index = 0; index < length; index++)
            {
                char character = cleanedText[index];
                int start = segmentStarts[index];
                int end = Mathf.Max(start, segmentEnds[index]);
                float progress = end > start ? (index - start) / (float)(end - start) : 0f;

                float pitch = Mathf.Lerp(1.06f, 0.94f, progress);
                float volume = 1f;

                if (segmentTerminals[index] == '!')
                {
                    pitch *= Mathf.Lerp(1.12f, 1f, progress);
                    volume *= Mathf.Lerp(1.2f, 1f, progress);
                }

                if (shoutFlags[index])
                {
                    pitch *= ShoutPitchBoost;
                    volume *= ShoutVolumeBoost;
                }

                if (questionVowelIndex.TryGetValue(start, out int questionIndex) && questionIndex == index)
                {
                    pitch *= QuestionLift;
                }

                if (softSpeech[index])
                {
                    volume *= SoftSpeechVolume;
                }

                pitch *= 1f + (Hash01(cleanedText, index) - 0.5f) * 2f * Mathf.Max(0f, pitchJitter);

                float delay = baseDelay * GetDelayScale(character, segmentEllipsis[index]);
                if (softSpeech[index])
                {
                    delay *= SoftSpeechSlowdown;
                }

                steps[index] = new ProsodyStep(
                    character,
                    delay,
                    DetectVowel(cleanedText, index),
                    Mathf.Clamp(pitch, MinPitch, MaxPitch),
                    Mathf.Clamp(volume, MinVolume, MaxVolume),
                    sfxAt[index]);
            }

            return new ParsedDialogue(displayText, cleanedText, steps);
        }

        private static float GetDelayScale(char character, bool ellipsis)
        {
            return character switch
            {
                ',' or ';' or ':' => CommaDelayScale,
                '.' when ellipsis => EllipsisDotDelayScale,
                '.' or '!' or '?' => TerminalDelayScale,
                ' ' => SpaceDelayScale,
                '\n' => LineBreakDelayScale,
                _ => 1f
            };
        }

        private static void BuildSegmentMaps(
            string text,
            out int[] starts,
            out int[] ends,
            out char[] terminals,
            out bool[] ellipsis,
            out Dictionary<int, int> questionVowel)
        {
            int length = text.Length;
            starts = new int[length];
            ends = new int[length];
            terminals = new char[length];
            ellipsis = new bool[length];
            questionVowel = new Dictionary<int, int>();

            int segmentStart = 0;
            for (int i = 0; i < length; i++)
            {
                if (!IsTerminal(text[i]))
                {
                    continue;
                }

                bool isEllipsis = text[i] == '.'
                    && ((i > 0 && text[i - 1] == '.') || (i + 1 < length && text[i + 1] == '.'));
                AssignSegment(starts, ends, terminals, ellipsis, questionVowel, text, segmentStart, i, text[i], isEllipsis);
                segmentStart = i + 1;
            }

            if (segmentStart < length)
            {
                AssignSegment(starts, ends, terminals, ellipsis, questionVowel, text, segmentStart, length - 1, '\0', false);
            }
        }

        private static void AssignSegment(
            int[] starts,
            int[] ends,
            char[] terminals,
            bool[] ellipsis,
            Dictionary<int, int> questionVowel,
            string text,
            int start,
            int end,
            char terminal,
            bool isEllipsis)
        {
            for (int i = start; i <= end && i < text.Length; i++)
            {
                starts[i] = start;
                ends[i] = end;
                terminals[i] = terminal;
                ellipsis[i] = isEllipsis;
            }

            if (terminal != '?')
            {
                return;
            }

            // Only the final vowel of the question inflects upward.
            for (int i = end; i >= start; i--)
            {
                if (IsVowelChar(text[i]))
                {
                    questionVowel[start] = i;
                    break;
                }
            }
        }

        private static bool[] BuildSoftSpeechFlags(int[] starts, int[] ends, char[] terminals, bool[] ellipsis, int length)
        {
            bool[] flags = new bool[length];
            bool soft = false;
            int index = 0;

            while (index < length)
            {
                int start = starts[index];
                int end = ends[index];

                for (int i = start; i <= end && i < length; i++)
                {
                    flags[i] = soft;
                }

                if (ellipsis[end])
                {
                    soft = true;
                }
                else if (terminals[end] is '.' or '!' or '?')
                {
                    soft = false;
                }

                index = end + 1;
            }

            return flags;
        }

        private static bool[] BuildShoutFlags(string text)
        {
            bool[] flags = new bool[text.Length];
            int index = 0;

            while (index < text.Length)
            {
                if (!char.IsLetter(text[index]))
                {
                    index++;
                    continue;
                }

                int start = index;
                int letters = 0;
                bool allUpper = true;

                while (index < text.Length && (char.IsLetter(text[index]) || text[index] == '\''))
                {
                    if (char.IsLetter(text[index]))
                    {
                        letters++;
                        allUpper &= char.IsUpper(text[index]);
                    }

                    index++;
                }

                if (letters >= 2 && allUpper)
                {
                    for (int i = start; i < index; i++)
                    {
                        flags[i] = true;
                    }
                }
            }

            return flags;
        }

        private static MumbleVowel? DetectVowel(string text, int index)
        {
            char character = char.ToLowerInvariant(text[index]);
            if (character is not ('a' or 'e' or 'i' or 'o' or 'u'))
            {
                return null;
            }

            // Only the first letter of a cluster speaks; "clock" must not double-fire.
            if (index > 0 && IsVowelChar(text[index - 1]))
            {
                return null;
            }

            char next = index + 1 < text.Length ? char.ToLowerInvariant(text[index + 1]) : '\0';

            return character switch
            {
                'a' => MumbleVowel.A,
                'e' => MumbleVowel.E,
                'i' => MumbleVowel.EE,
                'o' => next is 'o' or 'u' ? MumbleVowel.OO : MumbleVowel.O,
                _ => MumbleVowel.U
            };
        }

        private static bool IsVowelChar(char character)
        {
            return character is 'a' or 'e' or 'i' or 'o' or 'u'
                or 'A' or 'E' or 'I' or 'O' or 'U';
        }

        private static bool IsTerminal(char character)
        {
            return character is '.' or '!' or '?' or ',' or ';' or ':';
        }

        private static float Hash01(string text, int index)
        {
            unchecked
            {
                uint hash = 2166136261u;

                for (int i = 0; i < text.Length; i++)
                {
                    hash ^= text[i];
                    hash *= 16777619u;
                }

                hash ^= (uint)index + 0x9E3779B9u;
                hash ^= hash >> 15;
                hash *= 2246822519u;
                hash ^= hash >> 13;
                hash *= 3266489917u;
                hash ^= hash >> 16;
                return (hash & 0xFFFFFF) / 16777216f;
            }
        }

        private static string StripMarkup(
            string text,
            IReadOnlyList<InlineSfxEntry> inlineSfx,
            out string cleanedText,
            out List<SfxEvent> sfxEvents)
        {
            StringBuilder display = new StringBuilder(text.Length);
            StringBuilder cleaned = new StringBuilder(text.Length);
            sfxEvents = new List<SfxEvent>();

            int index = 0;
            while (index < text.Length)
            {
                if (TryMatchSfx(text, index, inlineSfx, out string trigger, out int tokenLength))
                {
                    sfxEvents.Add(new SfxEvent(cleaned.Length, trigger));
                    index += tokenLength;
                    continue;
                }

                char character = text[index];
                if (character == '<')
                {
                    int close = text.IndexOf('>', index + 1);
                    if (close > index)
                    {
                        display.Append(text, index, close - index + 1);
                        index = close + 1;
                        continue;
                    }
                }

                display.Append(character);
                cleaned.Append(character);
                index++;
            }

            cleanedText = cleaned.ToString();
            return display.ToString();
        }

        private static bool TryMatchSfx(
            string text,
            int index,
            IReadOnlyList<InlineSfxEntry> inlineSfx,
            out string trigger,
            out int length)
        {
            trigger = null;
            length = 0;

            if (inlineSfx == null)
            {
                return false;
            }

            foreach (InlineSfxEntry entry in inlineSfx)
            {
                string token = entry != null ? entry.Trigger : null;
                if (string.IsNullOrEmpty(token) || index + token.Length > text.Length)
                {
                    continue;
                }

                if (string.Compare(text, index, token, 0, token.Length, StringComparison.OrdinalIgnoreCase) != 0)
                {
                    continue;
                }

                if (token.Length <= length)
                {
                    continue;
                }

                trigger = token;
                length = token.Length;
            }

            return length > 0;
        }

        private readonly struct SfxEvent
        {
            public SfxEvent(int index, string trigger)
            {
                Index = index;
                Trigger = trigger;
            }

            public int Index { get; }
            public string Trigger { get; }
        }
    }
}
