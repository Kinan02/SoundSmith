using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Kinan.SoundSmith
{
    public enum AudioBus { Master, Gameplay, UI, Music, Ambience }
    public enum QualityTier { MobileLow, MobileBalanced, MobileHigh, PCBalanced, PCHigh, Custom }
    public enum Processing { Dry, Live, Baked }

    /// <summary>Source budget. Live processors are a subset of the source pool.</summary>
    [Serializable]
    public struct VoiceBudget
    {
        public int sources, music, ui, effects;
        public int Gameplay => sources - music - ui;

        public VoiceBudget(int total, int music, int ui, int effects)
        {
            sources = total;
            this.music = music;
            this.ui = ui;
            this.effects = effects;
        }

        public static VoiceBudget Preset(QualityTier tier) => tier switch
        {
            QualityTier.MobileLow => new VoiceBudget(12,2,2,1),
            QualityTier.MobileHigh => new VoiceBudget(32,2,3,6),
            QualityTier.PCBalanced => new VoiceBudget(48,2,4,8),
            QualityTier.PCHigh => new VoiceBudget(64,2,4,12),
            _ => new VoiceBudget(24,2,2,4)
        };

        /// <summary>Leaves at least one gameplay source whenever any capacity exists.</summary>
        public VoiceBudget Limit(int realVoices, int headroom = 0)
        {
            int n = Mathf.Clamp(sources, 0, Mathf.Clamp(realVoices - Mathf.Max(0, headroom), 0, 256));
            int m = Mathf.Clamp(music, 0, Mathf.Max(0,n - 1));
            return new VoiceBudget(n, m, Mathf.Clamp(ui,0,Mathf.Max(0,n-m-1)), Mathf.Clamp(effects,0,n));
        }
    }

    /// <summary>Optional shared settings. SoundSmith Studio stores one under Resources/SoundSmith.</summary>
    [CreateAssetMenu(menuName="SoundSmith/Settings",fileName="SoundSmith")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kinan.AudioKit", "Kinan.AudioKit", "AudioKitSettings")]
    public sealed class SoundSmithSettings : ScriptableObject
    {
        public QualityTier mobile = QualityTier.MobileBalanced;
        public QualityTier desktop = QualityTier.PCBalanced;
        public VoiceBudget custom = new VoiceBudget(24,2,2,4);
        [Range(0,64)] public int headroom;
        public bool multiplayer;
        public bool steal = true, cullDistant = true, dryFallback = true;
        [Tooltip("Explain setup mistakes in the Console, in the editor and development builds.")]
        public bool warnings = true;
        public AudioMixerGroup gameplayOutput, uiOutput, musicOutput, ambienceOutput;
        [Range(0,1)] public float master = 1, gameplay = 1, ui = 1, music = 1, ambience = 1;

        public VoiceBudget Resolve(bool isMobile)
        {
            var tier = isMobile ? mobile : desktop;
            return tier == QualityTier.Custom ? custom : VoiceBudget.Preset(tier);
        }

        internal AudioMixerGroup Route(AudioBus bus) => bus switch
        {
            AudioBus.UI => uiOutput, AudioBus.Music => musicOutput,
            AudioBus.Ambience => ambienceOutput, _ => gameplayOutput
        };
    }
}
