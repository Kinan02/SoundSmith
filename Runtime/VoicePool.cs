using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Kinan.SoundSmith.SoundDesign;

namespace Kinan.SoundSmith
{
    internal sealed class VoicePool : MonoBehaviour
    {
        // A physical AudioSource. Loops can give theirs up and pick up another one later.
        sealed class Slot
        {
            internal int index;
            internal AudioSource source;
            internal LiveFilter fx;
            internal Voice owner;
        }
        // One play request. Handles point here, so they stay valid while a loop waits for a source.
        sealed class Voice
        {
            internal int index, variation, parkedAt=-1;
            internal Slot slot;
            internal Sound sound;
            internal AudioClip clip;
            internal AudioBus bus;
            internal Transform target;
            internal Vector3 position;
            internal ulong ticket, pass;
            internal double start, pausedAt, tailEnd, late, retry;
            // Source seconds at the last known position and the distance the motion had covered by then.
            internal double origin, traveled;
            internal bool spatial, follows, held, busHeld, armed, stopping, yielding, loop, live, tail;
            internal float gain, variance, envelope, from, duration, elapsed, trim, pan, pitchDelta, endGain, swell, rank;
            internal uint motionSeed;
            internal PitchMotion motion;
            internal bool Paused => held || busHeld;
            internal double Length => (double)clip.samples/clip.frequency;
        }
        struct Cooldown { public Sound sound; public double until; }
        struct LastClip { internal Sound sound; internal AudioClip clip; }

        internal const int WaitingLimit=256;
        const float Ramp=.12f, WakeInterval=.1f, SearchInterval=.5f, Rest=.6f;
        LastClip[] history;
        int nextHistory;
        Slot[] slots;
        Voice[] voices, parked;
        int[] free;
        int freeCount, parkedCount;
        AudioClip silence;
        Cooldown[] cooldowns;
        long[] recent;
        int nextEvent;
        ulong counter, wakePass;
        uint random;
        readonly float[] levels={1,1,1,1,1};
        readonly bool[] pausedBus=new bool[5];
        SoundSmithSettings settings;
        AudioListener ears;
        Transform listener;
        bool manualListener;
        float nextSearch, nextWake;
        double clockShift, lastTime;
        internal VoiceBudget Budget;
        internal int Active,Peak,Stolen,Dropped,Throttled,Culled,Effects;
        internal int Waiting => parkedCount;

        internal void Setup(SoundSmithSettings cfg, VoiceBudget budget)
        {
            // No OnAudioFilterRead on this platform means no live slots to reserve.
            if(!LiveFilter.Supported) budget.effects=0;
            Budget=budget;
            settings=cfg;
            if(cfg)
            {
                levels[0]=cfg.master; levels[1]=cfg.gameplay; levels[2]=cfg.ui;
                levels[3]=cfg.music; levels[4]=cfg.ambience;
                if(cfg.multiplayer) recent=new long[512];
            }
            random=Scramble(unchecked((uint)System.Diagnostics.Stopwatch.GetTimestamp()^(uint)DateTime.UtcNow.Ticks));
            slots=new Slot[budget.sources];
            voices=new Voice[slots.Length+WaitingLimit];
            parked=new Voice[WaitingLimit];
            free=new int[voices.Length];
            for(int i=voices.Length-1;i>=0;i--)
            {
                voices[i]=new Voice{index=i};
                free[freeCount++]=i;
            }
            history=new LastClip[Math.Max(128,slots.Length*4)];
            cooldowns=new Cooldown[Math.Max(128,slots.Length*4)];
            CreateSilence();
            for(int i=0;i<slots.Length;i++)
            {
                var go=new GameObject("Voice "+(i+1));
                go.transform.SetParent(transform,false);
                var slot=slots[i]=new Slot { index=i, source=go.AddComponent<AudioSource>() };
                slot.source.playOnAwake=false;
                if(i<budget.effects)
                {
                    slot.fx=go.AddComponent<LiveFilter>();
                    slot.fx.Prepare(AudioSettings.outputSampleRate);
                }
            }
            lastTime=AudioSettings.dspTime;
            FindListener();
            SceneManager.sceneLoaded+=SceneLoaded;
            AudioSettings.OnAudioConfigurationChanged+=DeviceChanged;
        }
        void OnDisable()
        {
            SceneManager.sceneLoaded-=SceneLoaded;
            AudioSettings.OnAudioConfigurationChanged-=DeviceChanged;
        }
        void OnDestroy() { if(silence) Destroy(silence); }
        void CreateSilence()
        {
            if(silence) Destroy(silence);
            silence=Budget.effects>0 ?
                AudioClip.Create("SoundSmith tail",2048,2,Math.Max(8000,AudioSettings.outputSampleRate),false) : null;
        }

        // The DSP clock can restart from zero with a new audio device. Keep one continuous timeline.
        double Now
        {
            get
            {
                double now=AudioSettings.dspTime+clockShift;
                if(now<lastTime-.25) { clockShift+=lastTime-now; now=lastTime; }
                return lastTime=now;
            }
        }

        // Unity stops every source when the output device or its sample rate changes.
        void DeviceChanged(bool deviceWasChanged)
        {
            double now=Now;
            CreateSilence();
            foreach(var slot in slots)
            {
                if(slot.fx) slot.fx.Prepare(AudioSettings.outputSampleRate);
                var v=slot.owner;
                if(v==null) continue;
                slot.source.Stop();
                v.armed=false;
                if(v.tail || Lost(v) || (!v.loop && Offset(v,now)>=v.Length)) { Release(v); continue; }
                slot.source.clip=v.clip;
                if(v.live) slot.fx.Publish(v.sound.tone,true);
                Begin(v);
                Trace(v.sound,"Restarted • audio device changed",slot.index);
            }
            for(int i=parkedCount-1;i>=0;i--) if(Lost(parked[i])) Release(parked[i]);
        }
        // Imported recordings reload by themselves. Clips generated from code come back empty.
        bool Lost(Voice v)
        {
            if(!v.sound || !v.clip) return true;
            if(v.clip.samples>0) return false;
            if(!settings || settings.warnings)
                PlaybackWarnings.Once(v.sound,"Clip lost","uses a clip generated from code, which Unity emptied when the audio device changed. Create the clip again in AudioSettings.OnAudioConfigurationChanged.");
            return true;
        }

        void SceneLoaded(Scene scene,LoadSceneMode mode) => FindListener();
        internal void SetListener(Transform target)
        {
            manualListener=target;
            listener=target;
            ears=null;
            if(!target) FindListener();
        }
        // A disabled AudioListener on another camera must never decide what is in range.
        void FindListener()
        {
            nextSearch=Time.unscaledTime+SearchInterval;
            if(manualListener && listener) return;
            manualListener=false; ears=null; listener=null;
            foreach(var candidate in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if(!candidate.isActiveAndEnabled) continue;
                ears=candidate; listener=candidate.transform;
                return;
            }
        }
        // Null when nothing is listening. Sounds are not culled in that case.
        Transform Ears
        {
            get
            {
                if(listener && (manualListener || (ears && ears.isActiveAndEnabled))) return listener;
                if(Time.unscaledTime<nextSearch) return null;
                FindListener();
                return listener;
            }
        }
        bool Culls => !settings || settings.cullDistant;
        // Squared distance relative to the range. Above 1 is out of range.
        float Rank(Sound sound,bool spatial,Vector3 position)
        {
            if(!spatial || sound.spatialBlend<=0) return 0;
            var ear=Ears;
            if(!ear) return 0;
            float range=Mathf.Max(.01f,sound.farDistance);
            return (ear.position-position).sqrMagnitude/(range*range);
        }

        internal bool Valid(int i,ulong ticket) => ticket!=0 && voices[i].ticket==ticket;
        internal bool IsWaiting(int i) => voices[i].slot==null;
        internal string VoiceName(int i) => slots!=null && (uint)i<slots.Length && slots[i].owner!=null && slots[i].owner.sound ? slots[i].owner.sound.name : null;
        internal string WaitingName(int i) => (uint)i<parkedCount && parked[i].sound ? parked[i].sound.name : null;
        internal bool IsPlaying(Sound sound)
        {
            foreach(var slot in slots) if(Counts(slot.owner,sound)) return true;
            for(int i=0;i<parkedCount;i++) if(Counts(parked[i],sound)) return true;
            return false;
        }
        static bool Counts(Voice v,Sound sound) => v!=null && v.sound==sound && !v.stopping && !v.tail;

        internal void StopAll()
        {
            if(voices==null) return;
            foreach(var v in voices) if(v.ticket!=0) Release(v);
        }
        internal void StopBus(AudioBus bus,float fade)
        {
            foreach(var v in voices)
                if(v.ticket!=0 && (bus==AudioBus.Master || v.bus==bus)) Fade(v,fade);
        }
        internal void Release(int i) => Release(voices[i]);
        void Release(Voice v)
        {
            if(v.slot!=null) Detach(v);
            if(v.parkedAt>=0) Unpark(v);
            v.sound=null; v.clip=null; v.target=null;
            v.ticket=0;
            free[freeCount++]=v.index;
        }
        void Detach(Voice v)
        {
            var slot=v.slot;
            slot.source.Stop();
            slot.source.clip=null;
            slot.source.outputAudioMixerGroup=null;
            if(v.live) { slot.fx.Bypass(); Effects--; }
            v.live=v.armed=v.yielding=false;
            v.slot=null; slot.owner=null;
            Active--;
        }
        // Keep a loop's place in time and wait for a source. The handle stays valid.
        bool Park(Voice v,string reason)
        {
            if(parkedCount==parked.Length) return false;
            if(v.slot!=null)
            {
                Rebase(v,Now);
                Trace(v.sound,reason,v.slot.index);
                Detach(v);
            }
            else Trace(v.sound,reason);
            v.parkedAt=parkedCount;
            parked[parkedCount++]=v;
            return true;
        }
        void Unpark(Voice v)
        {
            var moved=parked[--parkedCount];
            parked[parkedCount]=null;
            if(moved!=v) { parked[v.parkedAt]=moved; moved.parkedAt=v.parkedAt; }
            v.parkedAt=-1;
        }

        // Calls are omitted entirely in players, including evaluation of their arguments.
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        void Trace(Sound sound,string result,int id=-1)
        {
#if UNITY_EDITOR
            if(!isolated) PlaybackLog.Record(sound,result,id);
#endif
        }
#if UNITY_EDITOR
        internal bool isolated;
#endif
        VoiceHandle Reject(Sound sound,string result)
        {
            Trace(sound,result);
            return default;
        }
        // A setup mistake, not a busy moment. Tell the developer once in the Console.
        VoiceHandle Refuse(Sound sound,string result,string help)
        {
            if(!settings || settings.warnings) PlaybackWarnings.Once(sound,result,help);
            return Reject(sound,result);
        }

        internal VoiceHandle Receive(SoundCatalog catalog,SoundEvent msg,double now)
        {
            if(recent==null) return Refuse(null,"Multiplayer is off","PlayEvent was ignored. Turn on Multiplayer in SoundSmith Studio before audio initializes.");
            if(msg.eventId==0 || !double.IsFinite(now) || !double.IsFinite(msg.startTime)) return Reject(null,"Invalid event");
            for(int i=0;i<recent.Length;i++) if(recent[i]==msg.eventId) return Reject(null,"Duplicate event");
            var sound=catalog.Find(msg.soundId);
            if(!sound) return Refuse(null,"Unknown sound ID","The catalog has no single Sound for the received ID. Check for missing or repeated IDs.");
            recent[nextEvent++ & 511]=msg.eventId;
            return Trigger(sound,msg.spatial,msg.position,delay:msg.startTime-now,seed:msg.seed==0?1:msg.seed,network:true);
        }

        // Soft reservations protect free slots for music and UI even under SFX pressure.
        // Finished tails go first, then one-shots. Loops keep up to half of the gameplay voices.
        // Past that the farthest loop yields first, so a crowd of torches cannot mute the action.
        Slot Pick(AudioBus bus,int priority,bool fx,bool replaceMusic,bool freeOnly,bool strict)
        {
            int m=0,u=0,loops=0;
            foreach(var slot in slots)
            {
                if(slot.owner==null) continue;
                if(slot.owner.bus==AudioBus.Music) m++;
                if(slot.owner.bus==AudioBus.UI) u++;
                if(slot.owner.loop && slot.owner.bus!=AudioBus.Music) loops++;
            }
            int loopScore=loops*2>Budget.Gameplay ? 2 : 0;
            float farthest=0;
            Slot best=null;
            int score=int.MinValue;
            ulong oldest=ulong.MaxValue;
            foreach(var slot in slots)
            {
                var v=slot.owner;
                bool empty=v==null;
                if((freeOnly && !empty) || (fx && !slot.fx)) continue;
                int music=m+(bus==AudioBus.Music?1:0)-(!empty&&v.bus==AudioBus.Music?1:0);
                int ui=u+(bus==AudioBus.UI?1:0)-(!empty&&v.bus==AudioBus.UI?1:0);
                if(Active+(empty?1:0)+Math.Max(0,Budget.music-music)+Math.Max(0,Budget.ui-ui)>slots.Length) continue;
                bool replacing=!empty && replaceMusic && v.bus==AudioBus.Music;
                if(!empty && !replacing)
                {
                    if(settings && !settings.steal) continue;
                    int theirs=slot.source.priority;
                    if(!v.tail && (strict ? theirs<=priority : theirs<priority)) continue;
                }
                int value=empty ? 30000+(slot.fx?0:1) : replacing ? 20000 : v.tail ? 10000 : slot.source.priority*4+(v.loop?loopScore:1);
                ulong ticket=empty ? 0 : v.ticket;
                float distance=!empty && v.loop ? v.rank : 0;
                if(value<score || (value==score && (distance<farthest || (distance==farthest && ticket>=oldest)))) continue;
                best=slot; score=value; oldest=ticket; farthest=distance;
            }
            return best;
        }
        Slot Choose(Sound sound,AudioBus bus,bool music,bool strict,out bool live)
        {
            live=sound.processing==Processing.Live && LiveFilter.Supported;
            bool fallback=live && (!settings || settings.dryFallback);
            var slot=Pick(bus,sound.priority,live,music,fallback,strict);
            if(slot==null && fallback)
            {
                slot=Pick(bus,sound.priority,false,music,false,strict);
                live=slot!=null && slot.fx;
            }
            return slot;
        }

        internal VoiceHandle Trigger(Sound sound,bool spatial=false,Vector3 position=default,
            Transform follow=null,bool music=false,float fade=0,double delay=0,uint seed=0,bool network=false,bool restart=true)
        {
            if(!sound) return Refuse(null,"Missing sound","A play call received no Sound. Assign one in the Inspector. The stack trace shows which script made the call.");
            if(sound.clips==null || sound.clips.Length==0)
                return Refuse(sound,"No clips","has no recordings. Open it in SoundSmith Studio and add one under Source clips.");
            if(!double.IsFinite(delay)) return Refuse(sound,"Invalid delay","was given a delay that is not a finite number.");
            if(slots.Length==0) return Refuse(null,"No voices","Unity Audio is disabled or the voice budget is zero. Check Project Settings → Audio and the performance profile.");
            var bus=music ? AudioBus.Music : sound.bus;
            if(music && !restart)
                foreach(var current in voices)
                    if(current.ticket!=0 && current.bus==AudioBus.Music && Counts(current,sound))
                        return new VoiceHandle(this,current.index,current.ticket);
            double now=Now;
            bool hold=pausedBus[0] || pausedBus[(int)bus];
            if(hold && !music && !sound.loop) return Reject(sound,"Bus paused");
            float rank=Rank(sound,spatial,position);
            bool far=rank>1 && Culls;
            if(far && !sound.loop) { Culled++; return Reject(sound,"Too far"); }

            int playing=0, waiting=0, cd=-1;
            bool sameTarget=false;
            foreach(var slot in slots)
            {
                var v=slot.owner;
                if(v==null || v.tail || v.sound!=sound) continue;
                playing++;
                if(!v.stopping && v.follows && v.target==follow) sameTarget=true;
            }
            for(int i=0;i<parkedCount;i++)
            {
                if(parked[i].sound!=sound) continue;
                waiting++;
                if(parked[i].follows && parked[i].target==follow) sameTarget=true;
            }
            // Many objects can share one looping Sound. Extra ones take turns, nearest first.
            bool takesTurns=sound.loop && follow && !sameTarget;
            if(!music && !takesTurns && playing+waiting>=sound.maxInstances) { Throttled++; return Reject(sound,"Instance limit"); }
            if(sound.cooldown>0)
            {
                for(int i=0;i<cooldowns.Length;i++)
                {
                    if(cooldowns[i].until<=now) { if(cd<0) cd=i; continue; }
                    if(cooldowns[i].sound==sound) { Throttled++; return Reject(sound,"Cooldown"); }
                }
                if(cd<0) { Throttled++; return Reject(sound,"Cooldown table full"); }
            }
            // Neighboring seeds such as 1, 2, 3 must still give unrelated results.
            seed=Scramble(seed==0 ? Next(ref random) : seed);
            // Network events must agree regardless of local rejection or arrival order.
            int last=-1;
            if(sound.avoidRepeats && !network)
                for(int i=0;i<history.Length;i++)
                    if(history[i].sound==sound) { last=i; break; }
            int index=SoundDesign.Pick(sound,Next(ref seed),last<0?null:history[last].clip);
            if(index<0) return Refuse(sound,"No playable variation","has no assigned recording with a weight above zero.");
            var clip=sound.Clip(index);
            if(!clip || clip.loadState==AudioDataLoadState.Failed || clip.length<=0)
                return sound.NeedsMix ? Refuse(sound,"Missing mix. Save in Studio","uses layers or a loop region that were never rendered. Open it in SoundSmith Studio and press Save.")
                    : Refuse(sound,"Clip unavailable","points to a recording that could not be loaded.");
            float pitchDelta=Range(ref seed,sound.pitchVariation);
            uint motionSeed=seed;
            var motion=new PitchMotion(sound,motionSeed,pitchDelta);
            double late=network ? Math.Max(0,-delay) : 0;
            double offset=sound.StartOffset(clip.length,motion.Travel(late),1);
            if(offset<0) return late>0 ? Reject(sound,"Start past end") :
                Refuse(sound,"Start past end","starts after the end of its recording. Adjust Set Start in SoundSmith Studio.");

            bool live=false;
            bool limited=!music && playing>=sound.maxInstances;
            var chosen=far || limited ? null : Choose(sound,bus,music,false,out live);
            bool wait=chosen==null;
            if(wait && (!sound.loop || parkedCount==parked.Length))
            {
                Dropped++;
                Trace(sound,sound.loop?"Waiting list full":live?"Live FX unavailable":Active<Budget.sources?"Reserved for UI or music":
                    settings && !settings.steal?"Pool full • stealing off":"Pool full • priority protected");
                return default;
            }
            if(sound.processing==Processing.Live && !LiveFilter.Supported && (!settings || settings.warnings))
                PlaybackWarnings.Once(sound,"Live unsupported","uses Live effects, which this platform cannot run. It plays without them. Bake it to keep the effect.");
            if(sound.avoidRepeats && !network)
            {
                if(last<0) last=(int)((uint)nextHistory++%(uint)history.Length);
                history[last]=new LastClip { sound=sound,clip=sound.clips[index] };
            }
            if(chosen!=null && chosen.owner!=null) Evict(chosen.owner,music);
            if(music)
                foreach(var other in voices)
                    if(other.ticket!=0 && other.bus==AudioBus.Music) Fade(other,fade);
            if(cd>=0) cooldowns[cd]=new Cooldown {sound=sound,until=now+sound.cooldown};

            var voice=voices[free[--freeCount]];
            voice.ticket=++counter; voice.sound=sound; voice.clip=clip; voice.bus=bus;
            voice.loop=sound.loop; voice.spatial=spatial; voice.position=position; voice.rank=rank;
            voice.target=follow; voice.follows=follow;
            voice.held=voice.busHeld=voice.stopping=voice.yielding=voice.tail=false;
            voice.duration=music ? fade : sound.fadeIn;
            voice.elapsed=0; voice.from=voice.envelope=voice.duration>0 ? 0 : 1;
            voice.variance=Range(ref seed,sound.volumeVariation);
            voice.pan=Mathf.Clamp(sound.pan+Range(ref seed,sound.panVariation),-1,1);
            voice.motion=motion; voice.motionSeed=motionSeed; voice.pitchDelta=pitchDelta; voice.late=late;
            voice.variation=index; voice.trim=sound.Trim(index); voice.gain=voice.endGain=voice.swell=1;
            voice.start=now+Math.Max(0,delay);
            voice.origin=offset; voice.traveled=motion.Travel(late);
            voice.pausedAt=now; voice.busHeld=hold; voice.retry=0;
            if(wait) Park(voice,far?"Waiting • out of range":limited?"Waiting • instance limit":"Waiting • pool full");
            else
            {
                Attach(voice,chosen,live);
                Trace(sound, sound.processing==Processing.Live && !live ? "Playing dry • FX full" :
                    hold ? "Paused with its bus" : delay>0 ? "Scheduled" : "Playing",chosen.index);
            }
            return new VoiceHandle(this,voice.index,voice.ticket);
        }
        void Evict(Voice v,bool replacedByMusic)
        {
            Stolen++;
            bool replaced=replacedByMusic && v.bus==AudioBus.Music;
            if(v.loop && !v.stopping && !v.tail && !replaced && Park(v,"Waiting • voice reused"))
            {
                // Rest for a moment instead of fluttering between two shots.
                v.retry=Now+Rest;
                return;
            }
            Trace(v.sound,"Stolen by incoming priority",v.slot.index);
            Release(v);
        }

        void Attach(Voice v,Slot slot,bool live)
        {
            if(v.parkedAt>=0) { Unpark(v); v.swell=0; }
            v.slot=slot; slot.owner=v;
            v.live=live; v.yielding=false;
            Active++; Peak=Math.Max(Peak,Active);
            var sound=v.sound;
            var s=slot.source;
            s.clip=v.clip; s.loop=v.loop;
            s.outputAudioMixerGroup=settings ? settings.Route(v.bus) : null;
            s.panStereo=v.pan;
            s.priority=sound.priority;
            s.transform.position=v.position; s.spatialBlend=v.spatial ? sound.spatialBlend : 0;
            s.minDistance=Mathf.Max(.01f,sound.nearDistance); s.maxDistance=Mathf.Max(s.minDistance,sound.farDistance);
            s.spread=sound.spread; s.dopplerLevel=sound.doppler; s.rolloffMode=sound.rolloff;
            if(live) { slot.fx.Publish(sound.tone,true); Effects++; }
            Begin(v);
        }
        // Start the source where this voice should be by now. Paused voices begin when they resume.
        void Begin(Voice v)
        {
            double now=Now;
            var s=v.slot.source;
            s.pitch=v.motion.At(Elapsed(v,now));
            Apply(v);
            if(v.Paused) { v.armed=false; return; }
            s.timeSamples=Math.Clamp((int)(Offset(v,now)*v.clip.frequency),0,v.clip.samples-1);
            if(now<v.start) s.PlayScheduled(v.start-clockShift); else s.Play();
            v.armed=true;
        }
        static double Elapsed(Voice v,double now) => Math.Max(0,(v.Paused?v.pausedAt:now)-v.start)+v.late;
        static double Offset(Voice v,double now)
        {
            double position=v.origin+Math.Max(0,v.motion.Travel(Elapsed(v,now))-v.traveled);
            return v.loop ? position%v.Length : position;
        }
        // Anchor the position before a loop loses its source or changes speed.
        static void Rebase(Voice v,double now)
        {
            bool audible=v.slot!=null && v.armed && !v.tail && now>=v.start && (v.Paused || v.slot.source.isPlaying);
            v.origin=audible ? (double)v.slot.source.timeSamples/v.clip.frequency : Offset(v,now);
            v.traveled=v.motion.Travel(Elapsed(v,now));
        }

        void Apply(Voice v,Sound draft=null)
        {
            if(v.slot==null) return;
            float bus=v.bus==AudioBus.Master ? 1 : levels[(int)v.bus];
            v.slot.source.volume=Mathf.Clamp01((draft?draft:v.sound).volume+v.variance)*v.trim*v.gain*v.envelope*v.endGain*v.swell*levels[0]*bus;
        }
        internal void Gain(int id,float gain) { voices[id].gain=Mathf.Clamp01(gain); Apply(voices[id]); }
        internal void Pitch(int id,float pitch)
        {
            var v=voices[id];
            double now=Now;
            Rebase(v,now);
            v.motion=new PitchMotion(pitch);
            v.traveled=v.motion.Travel(Elapsed(v,now));
            if(v.slot!=null && !v.tail) v.slot.source.pitch=v.motion.At(0);
        }
        internal float Volume(AudioBus bus) => levels[(int)bus];
        internal void Volume(AudioBus bus,float level)
        {
            levels[(int)bus]=Mathf.Clamp01(level);
            foreach(var slot in slots) if(slot.owner!=null && slot.owner.sound) Apply(slot.owner);
        }
        internal void Fade(int i,float seconds) => Fade(voices[i],seconds);
        // Nothing to hear means nothing to fade: scheduled, paused and waiting voices end right away.
        void Fade(Voice v,float seconds)
        {
            if(!(seconds>0) || v.Paused || v.slot==null || Now<v.start) { Release(v); return; }
            v.stopping=true; v.duration=seconds; v.elapsed=0; v.from=v.envelope;
        }
        internal void Pause(int i,bool pause) => Hold(voices[i],pause,voices[i].busHeld);
        internal bool BusPaused(AudioBus bus) => pausedBus[(int)bus];
        internal void PauseBus(AudioBus bus,bool pause)
        {
            pausedBus[(int)bus]=pause;
            foreach(var v in voices)
                if(v.ticket!=0) Hold(v,v.held,pausedBus[0] || pausedBus[(int)v.bus]);
        }
        void Hold(Voice v,bool held,bool busHeld)
        {
            bool before=v.Paused;
            double now=Now;
            v.held=held; v.busHeld=busHeld;
            if(before==v.Paused) return;
            if(v.Paused)
            {
                v.pausedAt=now;
                if(v.slot==null) return;
                if(v.armed && now>=v.start) v.slot.source.Pause();
                else { v.slot.source.Stop(); v.armed=false; }
                return;
            }
            v.start+=now-v.pausedAt; v.tailEnd+=now-v.pausedAt;
            if(v.slot==null) return;
            if(v.armed) v.slot.source.UnPause(); else Begin(v);
        }
#if UNITY_EDITOR
        internal void Refresh(Sound sound,Sound draft)
        {
            double now=Now;
            foreach(var v in voices)
            {
                if(v.ticket==0 || v.sound!=sound) continue;
                if(!v.tail) { Rebase(v,now); v.loop=draft.loop; }
                uint rng=v.motionSeed;
                v.pitchDelta=((rng>>8)*(2f/16777216)-1)*draft.pitchVariation;
                v.variance=Range(ref rng,draft.volumeVariation);
                v.trim=draft.Trim(v.variation);
                v.motion=new PitchMotion(draft,v.motionSeed,v.pitchDelta);
                v.traveled=v.motion.Travel(Elapsed(v,now));
                v.pan=Mathf.Clamp(draft.pan+Range(ref rng,draft.panVariation),-1,1);
                if(v.slot==null) continue;
                var s=v.slot.source;
                if(!v.tail) { s.loop=v.loop; s.pitch=v.motion.At(Elapsed(v,now)); }
                s.panStereo=v.pan;
                if(v.live) v.slot.fx.Publish(draft.tone,false);
                Apply(v,draft);
            }
        }
#endif
        static bool Follow(Voice v)
        {
            if(!v.follows) return true;
            if(v.target) { v.position=v.target.position; return true; }
            // The object is gone. Let a fade finish at its last position.
            v.follows=false;
            return v.stopping;
        }
        void Update()
        {
            if(slots==null) return;
            double now=Now;
            if((Active==0 && parkedCount==0) || AudioListener.pause) return;
            foreach(var slot in slots) if(slot.owner!=null) Advance(slot.owner,slot,now);
            if(parkedCount==0 || Time.unscaledTime<nextWake) return;
            nextWake=Time.unscaledTime+WakeInterval;
            Wake(now);
        }
        void Advance(Voice v,Slot slot,double now)
        {
            var s=slot.source;
            if(!v.sound || !v.clip || !Follow(v)) { Release(v); return; }
            if(v.follows) s.transform.position=v.position;
            if(v.Paused || now<v.start) return;
            if(v.tail && now>=v.tailEnd) { Release(v); return; }
            if(!s.isPlaying && s.clip.loadState!=AudioDataLoadState.Loading)
            {
                bool failed=s.clip.loadState==AudioDataLoadState.Failed;
                if(v.loop && !v.tail && !failed)
                {
                    // A loop has no natural end. Something else silenced it.
                    if(now<v.retry) return;
                    v.retry=now+.5;
                    Begin(v);
                    return;
                }
                if(!v.live || v.tail || v.sound.tone.mix<=0 || failed) { Release(v); return; }
                // Drive the existing filter with silence so a short clip can ring out.
                v.tail=true; v.tailEnd=now+v.sound.tone.decay+v.sound.tone.preDelay*.001+.15;
                s.clip=silence; s.loop=true; s.pitch=1; s.Play();
            }
            if(!v.tail && v.motion.Moving) s.pitch=v.motion.At(Elapsed(v,now));
            if(v.loop && !v.stopping && !v.tail)
            {
                v.rank=Rank(v.sound,v.spatial,v.position);
                // Linear rolloff is silent past the range, so the source is worth more elsewhere.
                if(v.rank>1.1f && Culls && v.sound.spatialBlend>=1 && v.sound.rolloff==AudioRolloffMode.Linear &&
                    Park(v,"Waiting • out of range")) return;
                if(v.yielding)
                {
                    v.swell-=Time.unscaledDeltaTime/Ramp;
                    if(v.swell<=0)
                    {
                        v.swell=0;
                        if(Park(v,"Waiting • nearer loop")) return;
                        v.yielding=false;
                    }
                    Apply(v);
                }
            }
            if(!v.yielding && v.swell<1) { v.swell=Mathf.Min(1,v.swell+Time.unscaledDeltaTime/Ramp); Apply(v); }
            if(!v.tail && !s.loop && v.sound.fadeOut>0)
            {
                float remaining=v.clip.length-(float)s.timeSamples/v.clip.frequency;
                v.endGain=SoundDesign.Fade(v.sound.fadeOutCurve,1-remaining/v.sound.fadeOut,true);
                Apply(v);
            }
            if(v.duration<=0) return;
            v.elapsed+=Time.unscaledDeltaTime;
            v.envelope=v.stopping ? v.from*SoundDesign.Fade(v.sound.fadeOutCurve,v.elapsed/v.duration,true)
                : SoundDesign.Fade(v.sound.fadeInCurve,v.elapsed/v.duration,false);
            if(v.elapsed>=v.duration)
            {
                if(v.stopping) { Release(v); return; }
                v.duration=0;
            }
            Apply(v);
        }

        // Give sources to waiting loops: important ones first, then the nearest.
        void Wake(double now)
        {
            wakePass++;
            for(int i=parkedCount-1;i>=0;i--)
            {
                var v=parked[i];
                if(!v.sound || !v.clip || !v.loop || !Follow(v)) { Release(v); continue; }
                v.rank=Rank(v.sound,v.spatial,v.position);
                if(v.Paused || now<v.start || now<v.retry || (v.rank>1 && Culls)) v.pass=wakePass;
            }
            for(int attempt=0;attempt<8;attempt++)
            {
                Voice next=null;
                for(int i=0;i<parkedCount;i++)
                {
                    var v=parked[i];
                    if(v.pass==wakePass) continue;
                    if(next==null || v.sound.priority<next.sound.priority ||
                        (v.sound.priority==next.sound.priority && v.rank<next.rank)) next=v;
                }
                if(next==null) return;
                next.pass=wakePass;
                int playing=0;
                foreach(var slot in slots) if(slot.owner!=null && !slot.owner.tail && slot.owner.sound==next.sound) playing++;
                bool limited=next.bus!=AudioBus.Music && playing>=next.sound.maxInstances;
                bool live=false;
                var chosen=limited ? null : Choose(next.sound,next.bus,false,true,out live);
                if(chosen==null) { MakeRoom(next,limited); continue; }
                if(chosen.owner!=null) Evict(chosen.owner,false);
                Attach(next,chosen,live);
                Trace(next.sound,"Resumed",chosen.index);
            }
        }
        // Fade out the farthest comparable loop. Its source goes to a waiting loop on the next pass.
        void MakeRoom(Voice waiting,bool sameSound)
        {
            Slot farthest=null;
            float rank=waiting.rank*1.3f+.02f;
            bool needsFx=waiting.sound.processing==Processing.Live && LiveFilter.Supported && settings && !settings.dryFallback;
            foreach(var slot in slots)
            {
                var v=slot.owner;
                if(v==null || v.Paused || (needsFx && !slot.fx)) continue;
                if(v.yielding) return;
                if(!v.loop || !v.spatial || v.stopping || v.tail || v.bus!=waiting.bus) continue;
                if(sameSound ? v.sound!=waiting.sound : v.sound.priority<waiting.sound.priority) continue;
                float r=Rank(v.sound,true,v.position);
                if(r<=rank) continue;
                rank=r; farthest=slot;
            }
            if(farthest!=null) farthest.owner.yielding=true;
        }

#if UNITY_INCLUDE_TESTS
        // Cross-checks every counter and link. Used by the stress tests.
        internal string Inconsistency()
        {
            int active=0,effects=0,live=0;
            foreach(var slot in slots)
            {
                var v=slot.owner;
                if(v==null) { if(slot.source.isPlaying) return "Free source is playing"; continue; }
                active++;
                if(v.slot!=slot || v.ticket==0 || v.parkedAt>=0) return "Broken source link "+slot.index;
                if(v.live) effects++;
            }
            foreach(var v in voices)
            {
                if(v.ticket==0) { if(v.slot!=null || v.parkedAt>=0) return "Released voice still linked"; continue; }
                live++;
                if((v.slot==null)==(v.parkedAt<0)) return "Voice is neither playing nor waiting";
                if(v.parkedAt>=0 && parked[v.parkedAt]!=v) return "Broken waiting list";
                if(v.parkedAt>=0 && !v.loop) return "One-shot is waiting";
            }
            if(active!=Active) return $"Active {Active}, counted {active}";
            if(effects!=Effects) return $"Effects {Effects}, counted {effects}";
            if(live!=active+parkedCount) return "Voice totals differ";
            if(freeCount+live!=voices.Length) return "Free list leaked";
            if(Active>slots.Length || Effects>Budget.effects) return "Over budget";
            return null;
        }
        internal AudioSource SourceOf(int i) => voices[i].slot?.source;
#endif
    }
}
