using System;
using UnityEngine;

namespace CargoClash
{
    /// <summary>One slot in the level list. A level with no scene yet shows as a locked card.</summary>
    [Serializable]
    public sealed class LevelInfo
    {
        public string title;
        [Tooltip("The scene to load, which must be in Build Settings. Leave it empty and the card stays locked.")]
        public string scene;
        public Sprite picture;
        [Tooltip("How long a half lasts unless the host picks otherwise, in minutes (the level select's half-length row).")]
        [Range(1, 5)] public int defaultMinutes = 1;

        public bool IsReady => !string.IsNullOrEmpty(scene);
    }
}
