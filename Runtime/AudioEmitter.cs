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
        void OnEnable() { if (playOnEnable) Play(); }
        void OnDisable() { if (stopOnDisable) Stop(); }
        public void Play()
        {
            if (sound && sound.loop) current.Stop();
            current = spatial ? Audio.PlayFollowing(sound,transform) : Audio.Play(sound);
        }
        public void Stop() => current.FadeOut(fadeOut);
    }
}
