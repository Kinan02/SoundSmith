using System;
using UnityEngine;

namespace Kinan.SoundSmith
{
    /// <summary>How a Sound reaches the listener when it is played from an object or a position.</summary>
    public enum PlayAs
    {
        [InspectorName("3D (from this object)")] ThreeD,
        [InspectorName("2D (everywhere)")] TwoD
    }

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
        /// <summary>Move the pitch while a voice plays. When off, pitch and pitchVariation retain their original meaning.</summary>
        public bool pitchMovement;
        public PitchPath pitchPath=PitchPath.BackAndForth;
        [Range(.1f,3)] public float pitchFrom=.8f, pitchTo=1.2f;
        [Min(.05f)] public float secondsPerMove=1;
        public bool avoidRepeats;
        [Tooltip("Relative weights. Missing weights default to 1. Zero excludes that clip.")]
        public float[] weights=Array.Empty<float>();
        public bool loop;
        [Tooltip("Set In and Out in Studio, then save there to render the selected loop range.")]
        public bool loopRegion;
        [Min(0)] public float loopStart, loopEnd;
        [Tooltip("Use Studio to preview and save the rendered layer mix.")]
        public SoundLayer[] layers=Array.Empty<SoundLayer>();
        [HideInInspector] public AudioClip[] prepared=Array.Empty<AudioClip>();
        [HideInInspector] public string preparationVersion;
        [HideInInspector] public float[] trim=Array.Empty<float>();
        /// <summary>Source seconds where playback ends. Zero plays to the end. With Loop, the part between
        /// startSeconds and endSeconds repeats and Studio renders it on save.</summary>
        [Min(0)] public float endSeconds;
        [Tooltip("3D sounds come from an object or position. 2D sounds are equally loud everywhere. Emitters can override this.")]
        public PlayAs playAs;
        [Tooltip("Who plays this Sound and when. For your team only."),TextArea(1,4)] public string notes="";
        internal bool Cut => endSeconds>0;
        internal bool Region => loop && (loopRegion || Cut);
        internal float RegionStart => loopRegion ? loopStart : startSeconds;
        internal float RegionEnd => loopRegion ? loopEnd : endSeconds;
        // A bake of a cut one-shot holds only the selected part, followed by its reverb.
        internal bool CutBake(int index) => Cut && !loop && processing==Processing.Baked && baked!=null && index<baked.Length && baked[index];
        internal bool NeedsMix => Region || layers is {Length:>0};
        internal float Trim(int i) => trim!=null && i<trim.Length ? Mathf.Clamp01(trim[i]) : 1;
        internal float Weight(int i) => weights!=null && i<weights.Length ? Mathf.Max(0,weights[i]) : 1;
        /// <summary>Source seconds skipped on the first pass. Subsequent loops play the full clip.</summary>
        [Min(0)] public float startSeconds;
        /// <summary>Where playback of the chosen file ends, in its own seconds.</summary>
        internal double EndOffset(int index, double length) =>
            !Cut || Region || CutBake(index) ? length : Math.Min(length,endSeconds);
        internal double StartOffset(int index, double length, double elapsed)
        {
            float start=Region ? (startSeconds>=RegionStart && startSeconds<RegionEnd ? startSeconds-RegionStart : 0) :
                CutBake(index) ? 0 : startSeconds;
            if(!double.IsFinite(length) || length<=0 || !float.IsFinite(startSeconds)) return -1;
            double end=EndOffset(index,length);
            if(start<0 || start>=end) return -1;
            double offset=start+Math.Max(0,elapsed);
            if(offset<end) return offset;
            return loop ? offset%length : -1;
        }
        [Min(0)] public float fadeIn, fadeOut;
        public AnimationCurve fadeInCurve=AnimationCurve.Linear(0,0,1,1);
        public AnimationCurve fadeOutCurve=AnimationCurve.Linear(0,1,1,0);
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
            if(NeedsMix)
                return prepared!=null && index<prepared.Length ? prepared[index] : null;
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
