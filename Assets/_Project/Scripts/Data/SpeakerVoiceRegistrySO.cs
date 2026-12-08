using System;
using System.Collections.Generic;
using UnityEngine;

namespace StudioClock.Data
{
    /// <summary>
    /// Resolves a speaker name to one voice. Keeping this central means a character sounds
    /// identical in every dialogue set instead of per-line authoring drift.
    /// </summary>
    [CreateAssetMenu(fileName = "SpeakerVoiceRegistry", menuName = "StudioClock/Speaker Voice Registry")]
    public sealed class SpeakerVoiceRegistrySO : ScriptableObject
    {
        [SerializeField] private List<CharacterVoiceProfileSO> _profiles = new List<CharacterVoiceProfileSO>();
        [SerializeField] private int _defaultIndex;

        public IReadOnlyList<CharacterVoiceProfileSO> Profiles => _profiles;

        public CharacterVoiceProfileSO Default
        {
            get
            {
                if (_profiles.Count == 0)
                {
                    return null;
                }

                int index = Mathf.Clamp(_defaultIndex, 0, _profiles.Count - 1);
                return _profiles[index] != null ? _profiles[index] : _profiles[0];
            }
        }

        public CharacterVoiceProfileSO Resolve(string speakerName)
        {
            if (!string.IsNullOrWhiteSpace(speakerName))
            {
                string trimmed = speakerName.Trim();

                foreach (CharacterVoiceProfileSO profile in _profiles)
                {
                    if (profile != null && string.Equals(profile.CharacterName.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        return profile;
                    }
                }
            }

            return Default;
        }
    }
}
