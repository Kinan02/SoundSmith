using System;
using UnityEngine;
namespace Kinan.SoundSmith
{
    /// <summary>The 0.3.0 name of <see cref="SoundSmithAudio"/>. Existing calls keep working.</summary>
    [Obsolete("Audio was renamed to SoundSmithAudio to avoid clashes with namespaces such as MyGame.Audio.")]
    public static class Audio
    {
        public static bool Initialized => SoundSmithAudio.Initialized;
        public static VoiceBudget Capacity => SoundSmithAudio.Capacity;
        public static int Active => SoundSmithAudio.Active;
        public static int Peak => SoundSmithAudio.Peak;
        public static int Stolen => SoundSmithAudio.Stolen;
        public static int Dropped => SoundSmithAudio.Dropped;
        public static int Culled => SoundSmithAudio.Culled;
        public static int Throttled => SoundSmithAudio.Throttled;
        public static int LiveEffects => SoundSmithAudio.LiveEffects;
        public static string VoiceName(int index) => SoundSmithAudio.VoiceName(index);
        public static void Initialize(SoundSmithSettings settings=null,VoiceBudget? budget=null) => SoundSmithAudio.Initialize(settings,budget);
        public static void Shutdown() => SoundSmithAudio.Shutdown();
        public static VoiceHandle Play(Sound sound) => SoundSmithAudio.Play(sound);
        public static VoiceHandle PlayDelayed(Sound sound,double seconds) => SoundSmithAudio.PlayDelayed(sound,seconds);
        public static VoiceHandle PlayScheduled(Sound sound,double dspTime) => SoundSmithAudio.PlayScheduled(sound,dspTime);
        public static VoiceHandle PlayAt(Sound sound,Vector3 position) => SoundSmithAudio.PlayAt(sound,position);
        public static VoiceHandle PlayFollowing(Sound sound,Transform target) => SoundSmithAudio.PlayFollowing(sound,target);
        public static VoiceHandle PlayMusic(Sound sound,float fadeDuration=1) => SoundSmithAudio.PlayMusic(sound,fadeDuration);
        public static void SetVolume(AudioBus bus,float volume) => SoundSmithAudio.SetVolume(bus,volume);
        public static float GetVolume(AudioBus bus) => SoundSmithAudio.GetVolume(bus);
        public static void StopAll() => SoundSmithAudio.StopAll();
        public static void SetListener(Transform listener) => SoundSmithAudio.SetListener(listener);
        public static VoiceHandle PlayEvent(SoundCatalog catalog,SoundEvent message,double networkNow) => SoundSmithAudio.PlayEvent(catalog,message,networkNow);
#if UNITY_EDITOR
        public static void RefreshSound(Sound sound,Sound preview=null) => SoundSmithAudio.RefreshSound(sound,preview);
#endif
    }
}
