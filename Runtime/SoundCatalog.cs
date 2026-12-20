using System;
using UnityEngine;

namespace Kinan.AudioKit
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
    [CreateAssetMenu(menuName="Kinan AudioKit/Sound Catalog")]
    public sealed class SoundCatalog : ScriptableObject
    {
        [Serializable] public struct Entry { public int id; public AudioCue cue; }
        public Entry[] entries = Array.Empty<Entry>();
        public AudioCue Find(int id)
        {
            if (id <= 0) return null;
            AudioCue match = null;
            foreach (var e in entries)
            {
                if (e.id != id) continue;
                if (match || !e.cue) return null;
                match = e.cue;
            }
            return match;
        }
    }
}
