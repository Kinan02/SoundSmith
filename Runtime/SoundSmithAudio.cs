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
        /// <summary>True until the sound ends or is stopped. Loops stay valid while they wait for a voice.</summary>
        public bool IsValid => pool && pool.Valid(index,ticket);
        /// <summary>True while a loop is out of range or waiting for a free voice. It continues on its own.</summary>
        public bool IsWaiting => IsValid && pool.IsWaiting(index);
        public void Stop() { if (IsValid) pool.Release(index); }
        /// <summary>Fade and stop. A sound that is scheduled, paused or waiting ends immediately.</summary>
        public void FadeOut(float seconds) { if(IsValid) pool.Fade(index,seconds); }
        public void SetVolume(float multiplier) { if(IsValid) pool.Gain(index,multiplier); }
        public void SetPitch(float pitch) { if(IsValid) pool.Pitch(index,pitch); }
        public void Pause(bool pause=true) { if(IsValid) pool.Pause(index,pause); }
#if UNITY_INCLUDE_TESTS
        internal AudioSource Source => IsValid ? pool.SourceOf(index) : null;
#endif
    }

    /// <summary>Play and control sounds. Call from the main thread in Play Mode.</summary>
    public static class SoundSmithAudio
    {
        internal static VoicePool Pool;
        static bool quitting;
        public static bool Initialized => Pool;
        public static VoiceBudget Capacity => Pool ? Pool.Budget : default;
        public static int Active => Pool ? Pool.Active : 0;
        /// <summary>Loops that are out of range or waiting for a free voice.</summary>
        public static int Waiting => Pool ? Pool.Waiting : 0;
        /// <summary>Emitters that play through their own AudioSource. They are not part of Active or Capacity.</summary>
        public static int OwnVoices => Pool ? Pool.Own : 0;
        public static int Peak => Pool ? Pool.Peak : 0;
        public static int Stolen => Pool ? Pool.Stolen : 0;
        public static int Dropped => Pool ? Pool.Dropped : 0;
        public static int Culled => Pool ? Pool.Culled : 0;
        public static int Throttled => Pool ? Pool.Throttled : 0;
        public static int LiveEffects => Pool ? Pool.Effects : 0;
        public static string VoiceName(int index) => Pool ? Pool.VoiceName(index) : null;
        internal static string WaitingName(int index) => Pool ? Pool.WaitingName(index) : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Pool=null;
            quitting=false;
            Application.quitting-=Quit;
            Application.quitting+=Quit;
        }
        // Objects may still ask for sounds from OnDestroy. A new pool at that point would leak into the scene.
        static void Quit() => quitting=true;

        /// <summary>Initialize on startup or at a loading screen. Reconfiguration stops existing sounds.
        /// Emitters that were playing a loop start it again.</summary>
        public static void Initialize(SoundSmithSettings settings=null, VoiceBudget? budget=null)
        {
#if !UNITY_SERVER
            if(!Application.isPlaying || quitting) return;
            // Emitters in the scene often start before the game's own startup script gets here.
            AudioEmitter[] looping=null;
            if(Pool) looping=System.Array.FindAll(Object.FindObjectsByType<AudioEmitter>(FindObjectsSortMode.None),e=>e.IsLooping);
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
            if(looping!=null) foreach(var emitter in looping) emitter.Play();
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
        /// <summary>Trigger at a fixed world position using the sound's spatial settings. A 2D Sound is equally loud everywhere.
        /// Loops that are out of range start when the listener arrives.</summary>
        public static VoiceHandle PlayAt(Sound sound, Vector3 position) =>
            Instance ? Pool.Trigger(sound,true,position) : default;
        /// <summary>Follow a transform until the sound ends or the target is destroyed.</summary>
        public static VoiceHandle PlayFollowing(Sound sound,Transform target) =>
            target && Instance ? Pool.Trigger(sound,true,target.position,target) : default;
        internal static VoiceHandle PlayFrom(Sound sound,Transform target) =>
            target && Instance ? Pool.Trigger(sound,true,target.position,target,playAs:PlayAs.ThreeD) : default;
        /// <summary>Play through an AudioSource of your own instead of the shared pool. Bus volumes, pausing, fades and
        /// Live effects still apply. SoundSmith controls the source while it plays, one sound at a time.</summary>
        public static VoiceHandle PlayOwn(Sound sound,AudioSource source,bool spatial=true) =>
            source && Instance ? Pool.TriggerOwn(sound,source,spatial) : default;
        /// <summary>Play on the Music bus using the saved Loop setting and crossfade previous music when capacity permits.
        /// Music that is already playing continues unless restart is true.</summary>
        public static VoiceHandle PlayMusic(Sound sound,float fadeDuration=1,bool restart=false) =>
            Instance ? Pool.Trigger(sound,music:true,fade:Mathf.Max(0,fadeDuration),restart:restart) : default;
        /// <summary>Fade out everything on the Music bus.</summary>
        public static void StopMusic(float fadeDuration=1) => StopBus(AudioBus.Music,fadeDuration);

        /// <summary>True while any copy of the sound is playing, scheduled, paused or waiting. False once it fades out.</summary>
        public static bool IsPlaying(Sound sound) => sound && Pool && Pool.IsPlaying(sound);
        /// <summary>Stop every sound on a bus. Master stops all buses.</summary>
        public static void StopBus(AudioBus bus,float fadeDuration=0) { if(Pool) Pool.StopBus(bus,fadeDuration); }
        /// <summary>Pause or resume a bus, for example Gameplay behind a pause menu. Master pauses all buses.
        /// New one-shots on a paused bus are skipped. New loops and music start when it resumes.</summary>
        public static void PauseBus(AudioBus bus,bool pause=true) { if(Instance) Pool.PauseBus(bus,pause); }
        public static bool IsBusPaused(AudioBus bus) => Pool && Pool.BusPaused(bus);

        /// <summary>Set a linear bus gain from zero (silent) to one. Does not write preferences.</summary>
        public static void SetVolume(AudioBus bus,float volume) { if(Instance) Pool.Volume(bus,volume); }
        public static float GetVolume(AudioBus bus) => Instance ? Pool.Volume(bus) : 0;
        public static void StopAll() { if(Pool) Pool.StopAll(); }
        /// <summary>Measure distance from this transform instead of the active AudioListener, across scene loads.
        /// Pass null to return to the AudioListener.</summary>
        public static void SetListener(Transform listener) { if(Instance) Pool.SetListener(listener); }

        /// <summary>Pass the sender's startTime and your current synchronized session clock in seconds.</summary>
        public static VoiceHandle PlayEvent(SoundCatalog catalog, SoundEvent message,double networkNow) =>
            catalog && Instance ? Pool.Receive(catalog,message,networkNow) : default;

#if UNITY_EDITOR
        public static void RefreshSound(Sound sound,Sound preview=null) { if(Pool && sound) Pool.Refresh(sound,preview?preview:sound); }
#endif
    }
}
