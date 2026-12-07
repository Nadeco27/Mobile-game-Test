using System;
using UnityEngine;

namespace StudioClock.Core
{
    /// <summary>
    /// Serializable upgrade level row used by the save file.
    /// </summary>
    [Serializable]
    public sealed class UpgradeLevelEntry
    {
        public string upgradeId;
        public int level;
    }
}
