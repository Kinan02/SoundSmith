using UnityEngine;

namespace Kinan.AudioKit
{
    /// <summary>Attach to a GameObject or wire Play and Stop to UnityEvents.</summary>
    public sealed class AudioEmitter : MonoBehaviour
    {
        public AudioCue cue;
        public bool playOnEnable = true, spatial = true, stopOnDisable = true;
        [Min(0)] public float fadeOut;
        VoiceHandle current;
        void OnEnable() { if (playOnEnable) Play(); }
        void OnDisable() { if (stopOnDisable) Stop(); }
        public void Play()
        {
            if (cue && cue.loop) current.Stop();
            current = spatial ? Audio.PlayFollowing(cue,transform) : Audio.Play(cue);
        }
        public void Stop() => current.FadeOut(fadeOut);
    }
}
