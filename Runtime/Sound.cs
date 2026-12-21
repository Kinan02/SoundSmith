using System;
using UnityEngine;

namespace Kinan.SoundSmith
{
    /// <summary>Sound definition. Assign at least one clip. Variations are picked on each trigger.</summary>
    [CreateAssetMenu(menuName="SoundSmith/Sound",fileName="New Sound")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kinan.AudioKit", "Kinan.AudioKit", "AudioCue")]
    public sealed class Sound : ScriptableObject
    {
        public AudioClip[] clips = Array.Empty<AudioClip>();
        public AudioBus bus = AudioBus.Gameplay;
        [Range(0,1)] public float volume = 0.8f;
        [Range(0.1f,3)] public float pitch = 1;
        [Range(-1,1)] public float pan;
        [Range(0,1)] public float volumeVariation, pitchVariation, panVariation;
        public bool loop;
        /// <summary>Source seconds skipped on the first pass. Subsequent loops play the full clip.</summary>
        [Min(0)] public float startSeconds;
        internal double StartOffset(double length, double elapsed, float speed)
        {
            if(!double.IsFinite(length) || length<=0 || !float.IsFinite(startSeconds) ||
                startSeconds<0 || startSeconds>=length) return -1;
            double offset=startSeconds+Math.Max(0,elapsed)*speed;
            if(offset<length) return offset;
            return loop ? offset%length : -1;
        }
        [Min(0)] public float fadeIn;
        [Range(0,256)] public int priority = 128;
        [Range(1,64)] public int maxInstances = 8;
        [Min(0)] public float cooldown;
        [Range(0,1)] public float spatialBlend = 1;
        [Min(0.01f)] public float nearDistance = 1;
        [Min(0.1f)] public float farDistance = 35;
        [Range(0,360)] public float spread;
        [Range(0,5)] public float doppler;
        public AudioRolloffMode rolloff = AudioRolloffMode.Linear;
        public Processing processing;
        public Tone tone = Tone.Default;
        [HideInInspector] public AudioClip[] baked = Array.Empty<AudioClip>();
        [HideInInspector] public string bakeVersion;

        internal AudioClip Clip(int index)
        {
            if (processing == Processing.Baked && baked != null && index < baked.Length && baked[index])
                return baked[index];
            return clips[index];
        }
    }

    /// <summary>Independent EQ, filters and room controls used by preview, baking and playback.</summary>
    [Serializable]
    public struct Tone
    {
        [Range(-12,12)] public float bass, mid, treble;
        [Range(80,6000)] public float midFrequency;
        [Range(0.2f,4)] public float resonance;
        [Range(20,20000)] public float highPass, lowPass;
        [Range(0,1)] public float size, mix, diffusion, density, reflections, damping;
        [Range(0.1f,8)] public float decay;
        [Range(0,120)] public float preDelay;
        [Range(500,18000)] public float dampingFrequency;
        public static Tone Default => new Tone {
            midFrequency=1000, resonance=0.707f, highPass=20, lowPass=20000, size=.5f,
            decay=1.5f, diffusion=.65f, density=.8f, reflections=.28f, damping=.5f,
            preDelay=12, dampingFrequency=6000
        };
    }
}
