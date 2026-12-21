using UnityEngine;
namespace Kinan.SoundSmith
{
    /// <summary>A reference to one play request. Safe after stealing, shutdown and pool reuse.</summary>
    public readonly struct VoiceHandle
    {
        readonly VoicePool pool;
        readonly int index;
        readonly ulong ticket;
        internal VoiceHandle(VoicePool pool, int index, ulong ticket)
        {
            this.pool=pool; this.index=index; this.ticket=ticket;
        }
        public bool IsValid => pool && pool.Valid(index,ticket);
        public void Stop() { if (IsValid) pool.Release(index); }
        public void FadeOut(float seconds) { if(IsValid) pool.Fade(index,seconds); }
        public void SetVolume(float multiplier) { if(IsValid) pool.Gain(index,multiplier); }
        public void SetPitch(float pitch) { if(IsValid) pool.Pitch(index,pitch); }
        public void Pause(bool pause=true) { if(IsValid) pool.Pause(index,pause); }
    }

    /// <summary>Local audio facade. Call from the main thread in Play Mode.</summary>
    public static class Audio
    {
        internal static VoicePool Pool;
        public static bool Initialized => Pool;
        public static VoiceBudget Capacity => Pool ? Pool.Budget : default;
        public static int Active => Pool ? Pool.Active : 0;
        public static int Peak => Pool ? Pool.Peak : 0;
        public static int Stolen => Pool ? Pool.Stolen : 0;
        public static int Dropped => Pool ? Pool.Dropped : 0;
        public static int Culled => Pool ? Pool.Culled : 0;
        public static int Throttled => Pool ? Pool.Throttled : 0;
        public static int LiveEffects => Pool ? Pool.Effects : 0;
        public static string VoiceName(int index) => Pool ? Pool.VoiceName(index) : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Pool=null;

        /// <summary>Initialize on startup or at a loading screen. Reconfiguration stops existing sounds.</summary>
        public static void Initialize(SoundSmithSettings settings=null, VoiceBudget? budget=null)
        {
#if !UNITY_SERVER
            if(!Application.isPlaying) return;
            Shutdown();
            if(!settings) settings=Resources.Load<SoundSmithSettings>("SoundSmith");
            var requested=budget ?? (settings ? settings.Resolve(Application.isMobilePlatform) :
                VoiceBudget.Preset(Application.isMobilePlatform ? QualityTier.MobileBalanced : QualityTier.PCBalanced));
            var config=AudioSettings.GetConfiguration();
            var effective=requested.Limit(config.numRealVoices, settings ? settings.headroom : 0);
            var root=new GameObject("SoundSmith");
            Object.DontDestroyOnLoad(root);
            Pool=root.AddComponent<VoicePool>();
            Pool.Setup(settings,effective);
#endif
        }

        /// <summary>Stops all voices and retires the pool. The next play call initializes a fresh pool.</summary>
        public static void Shutdown()
        {
            if(!Pool) return;
            Pool.StopAll();
            Pool.enabled=false;
            Object.Destroy(Pool.gameObject);
            Pool=null;
        }
        static VoicePool Instance
        {
            get { if(!Pool) Initialize(); return Pool; }
        }

        /// <summary>Play a non-positional sound. Returns an invalid handle if rejected.</summary>
        public static VoiceHandle Play(Sound sound) => PlayDelayed(sound,0);
        /// <summary>Delay in seconds, measured on the DSP clock.</summary>
        public static VoiceHandle PlayDelayed(Sound sound,double seconds) =>
            Instance ? Pool.Trigger(sound, delay:seconds) : default;
        /// <summary>Schedule against Unity's DSP clock.</summary>
        public static VoiceHandle PlayScheduled(Sound sound,double dspTime) =>
            PlayDelayed(sound,dspTime-AudioSettings.dspTime);
        /// <summary>Trigger at a fixed world position using the sound's spatial settings.</summary>
        public static VoiceHandle PlayAt(Sound sound, Vector3 position) =>
            Instance ? Pool.Trigger(sound,true,position) : default;
        /// <summary>Follow a transform until the sound ends or the target is destroyed.</summary>
        public static VoiceHandle PlayFollowing(Sound sound,Transform target) =>
            target && Instance ? Pool.Trigger(sound,true,target.position,target) : default;
        /// <summary>Play on the Music bus using the saved Loop setting and crossfade previous music when capacity permits.</summary>
        public static VoiceHandle PlayMusic(Sound sound,float fadeDuration=1) =>
            Instance ? Pool.Trigger(sound,music:true,fade:Mathf.Max(0,fadeDuration)) : default;
        /// <summary>Set a linear bus gain from zero (silent) to one. Does not write preferences.</summary>
        public static void SetVolume(AudioBus bus,float volume) { if(Instance) Pool.Volume(bus,volume); }
        public static float GetVolume(AudioBus bus) => Instance ? Pool.Volume(bus) : 0;
        public static void StopAll() { if(Pool) Pool.StopAll(); }
        /// <summary>Override the distance culling reference, e.g. for a camera that follows the player.</summary>
        public static void SetListener(Transform listener) { if(Instance) Pool.Listener=listener; }

        /// <summary>Pass the sender's startTime and your current synchronized session clock in seconds.</summary>
        public static VoiceHandle PlayEvent(SoundCatalog catalog, SoundEvent message,double networkNow) =>
            catalog && Instance ? Pool.Receive(catalog,message,networkNow) : default;

#if UNITY_EDITOR
        public static void RefreshSound(Sound sound,Sound preview=null) { if(Pool && sound) Pool.Refresh(sound,preview?preview:sound); }
#endif
    }
}
