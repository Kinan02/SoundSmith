using UnityEngine;

namespace Kinan.SoundSmith
{
    /// <summary>Attach to a GameObject or wire Play and Stop to UnityEvents.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kinan.AudioKit", "Kinan.AudioKit", "AudioEmitter")]
    public sealed class AudioEmitter : MonoBehaviour
    {
        [UnityEngine.Serialization.FormerlySerializedAs("cue")] public Sound sound;
        public bool playOnEnable = true, spatial = true, stopOnDisable = true;
        [Min(0)] public float fadeOut;
        VoiceHandle current;
        /// <summary>True while the latest sound plays, is paused or waits for the listener to come into range.</summary>
        public bool IsPlaying => current.IsValid;
        void OnEnable() { if (playOnEnable) Play(); }
        void OnDisable() { if (stopOnDisable) Stop(); }
        public void Play()
        {
            if (!sound)
            {
                PlaybackWarnings.Once(this,"emitter","has an Audio Emitter without a Sound. Assign one in the Inspector.");
                return;
            }
            if (sound.loop) current.Stop();
            current = spatial ? SoundSmithAudio.PlayFollowing(sound,transform) : SoundSmithAudio.Play(sound);
        }
        public void Stop() => current.FadeOut(fadeOut);
    }
}
