using UnityEngine;

namespace Kinan.SoundSmith
{
    /// <summary>Follow the Sound's own Play as setting or replace it for one emitter.</summary>
    public enum EmitterPlayAs
    {
        [InspectorName("Same as the Sound")] SameAsSound,
        [InspectorName("3D (from this object)")] ThreeD,
        [InspectorName("2D (everywhere)")] TwoD
    }
    /// <summary>Where the emitter's AudioSource lives.</summary>
    public enum EmitterVoice
    {
        [InspectorName("Shared (SoundSmith's pool)")] Shared,
        [InspectorName("Own (AudioSource on this object)")] Own
    }
    /// <summary>What starts the emitter. Play can always be called as well.</summary>
    public enum PlayWhen
    {
        [InspectorName("When this object appears")] Enabled,
        [InspectorName("When something hits it")] Collision,
        [InspectorName("When something enters its trigger")] Trigger,
        [InspectorName("Only when called")] Called
    }

    /// <summary>Attach to a GameObject or wire Play and Stop to UnityEvents.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, "Kinan.AudioKit", "Kinan.AudioKit", "AudioEmitter")]
    public sealed class AudioEmitter : MonoBehaviour
    {
        [UnityEngine.Serialization.FormerlySerializedAs("cue")] public Sound sound;
        public EmitterPlayAs playAs;
        public PlayWhen playWhen;
        [Tooltip("React only to objects with this tag. Leave empty for any object.")]
        public string onlyTag = "";
        [Tooltip("Stop when the object leaves the trigger or ends the contact.")]
        public bool stopOnExit;
        [Tooltip("Shared suits almost everything. Own is never cut off and accepts Unity's audio filters. Use it for a few important objects.")]
        public EmitterVoice voice;
        [Tooltip("The AudioSource used by an own voice. Created when empty.")]
        public AudioSource source;
        public bool stopOnDisable = true;
        [Min(0)] public float fadeOut;
        // Settings from 0.3. False still wins over playWhen and playAs, so existing scenes and scripts behave the same.
        [HideInInspector] public bool playOnEnable = true, spatial = true;
        VoiceHandle current;

        /// <summary>What starts this emitter, including settings saved by older versions.</summary>
        public PlayWhen StartsWhen => playWhen==PlayWhen.Enabled && !playOnEnable ? PlayWhen.Called : playWhen;
        /// <summary>True when the sound comes from this object. False when it is equally loud everywhere.</summary>
        public bool Is3D => spatial && playAs!=EmitterPlayAs.TwoD &&
            (playAs==EmitterPlayAs.ThreeD || (sound && sound.playAs==PlayAs.ThreeD && sound.spatialBlend>0));
        /// <summary>True while the latest sound plays, is paused or waits for the listener to come into range.</summary>
        public bool IsPlaying => current.IsValid;
        internal bool IsLooping => IsPlaying && isActiveAndEnabled && sound && sound.loop;
        /// <summary>The latest sound started by this emitter.</summary>
        public VoiceHandle Handle => current;

        void OnEnable() { if (StartsWhen==PlayWhen.Enabled) Play(); }
        void OnDisable()
        {
            if (!stopOnDisable) return;
            // An own AudioSource goes silent together with its object, so there is nothing left to fade.
            if (voice==EmitterVoice.Own && !gameObject.activeInHierarchy) current.Stop();
            else Stop();
        }
        public void Play()
        {
            if (!sound)
            {
                PlaybackWarnings.Once(this,"emitter","has an Audio Emitter without a Sound. Assign one in the Inspector.");
                return;
            }
            if (voice==EmitterVoice.Own)
            {
                current.Stop();
                current = SoundSmithAudio.PlayOwn(sound,OwnSource(),Is3D);
                return;
            }
            if (sound.loop) current.Stop();
            current = Is3D ? SoundSmithAudio.PlayFrom(sound,transform) : SoundSmithAudio.Play(sound);
        }
        public void Stop() => current.FadeOut(fadeOut);
        /// <summary>Set the speed and pitch of the playing sound, for example from an engine's revs. 1 is the original.</summary>
        public void SetPitch(float pitch) => current.SetPitch(pitch);
        /// <summary>Scale the volume of the playing sound from 0 to 1.</summary>
        public void SetVolume(float volume) => current.SetVolume(volume);
        public void Pause(bool pause) => current.Pause(pause);

        AudioSource OwnSource()
        {
            if (!source) source=GetComponent<AudioSource>();
            if (!source) source=gameObject.AddComponent<AudioSource>();
            source.playOnAwake=false;
            return source;
        }

        // Physics is optional in Unity. These messages compile only when its modules are enabled.
        void Began(PlayWhen kind,GameObject other)
        {
            if (isActiveAndEnabled && StartsWhen==kind && Accepts(other)) Play();
        }
        void Ended(PlayWhen kind,GameObject other)
        {
            if (isActiveAndEnabled && stopOnExit && StartsWhen==kind && Accepts(other)) Stop();
        }
        bool Accepts(GameObject other) => string.IsNullOrEmpty(onlyTag) || other.CompareTag(onlyTag);
#if SOUNDSMITH_PHYSICS
        void OnCollisionEnter(Collision c) => Began(PlayWhen.Collision,c.gameObject);
        void OnCollisionExit(Collision c) => Ended(PlayWhen.Collision,c.gameObject);
        void OnTriggerEnter(Collider c) => Began(PlayWhen.Trigger,c.gameObject);
        void OnTriggerExit(Collider c) => Ended(PlayWhen.Trigger,c.gameObject);
#endif
#if SOUNDSMITH_PHYSICS_2D
        void OnCollisionEnter2D(Collision2D c) => Began(PlayWhen.Collision,c.gameObject);
        void OnCollisionExit2D(Collision2D c) => Ended(PlayWhen.Collision,c.gameObject);
        void OnTriggerEnter2D(Collider2D c) => Began(PlayWhen.Trigger,c.gameObject);
        void OnTriggerExit2D(Collider2D c) => Ended(PlayWhen.Trigger,c.gameObject);
#endif
    }
}
