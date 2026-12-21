using System;
using UnityEngine;

namespace Kinan.SoundSmith
{
    /// <summary>Transport-independent event. Use a unique nonzero event ID per session.</summary>
    [Serializable]
    public struct SoundEvent
    {
        public int soundId;
        public long eventId;
        public uint seed;
        public Vector3 position;
        public bool spatial;
        public double startTime;
    }

    /// <summary>Share the same explicit IDs across clients. Reordering entries preserves IDs.</summary>
    [CreateAssetMenu(menuName="SoundSmith/Sound Catalog")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kinan.AudioKit", "Kinan.AudioKit", "SoundCatalog")]
    public sealed class SoundCatalog : ScriptableObject
    {
        [Serializable] public struct Entry { public int id; [UnityEngine.Serialization.FormerlySerializedAs("cue")] public Sound sound; }
        public Entry[] entries = Array.Empty<Entry>();
        public Sound Find(int id)
        {
            if (id <= 0) return null;
            Sound match = null;
            foreach (var e in entries)
            {
                if (e.id != id) continue;
                if (match || !e.sound) return null;
                match = e.sound;
            }
            return match;
        }
    }
}
