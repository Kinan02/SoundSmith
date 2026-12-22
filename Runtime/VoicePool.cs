using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Kinan.SoundSmith.SoundDesign;

namespace Kinan.SoundSmith
{
    internal sealed class VoicePool : MonoBehaviour
    {
        sealed class Voice
        {
            internal AudioSource source;
            internal Sound sound;
            internal AudioBus bus;
            internal LiveFilter fx;
            internal Transform target;
            internal ulong ticket;
            internal double start, pausedAt, tailEnd;
            internal bool follows, paused, stopping, live, tail;
            internal float gain, variance, envelope, from, duration, elapsed, trim, pitchDelta, endGain;
            internal double late;
            internal uint motionSeed;
            internal int variation;
            internal PitchMotion motion;
        }
        struct Cooldown { public Sound sound; public double until; }
        struct LastClip { internal Sound sound; internal AudioClip clip; }
        LastClip[] history;
        int nextHistory;
        Voice[] voices;
        AudioClip silence;
        Cooldown[] cooldowns;
        long[] recent;
        int nextEvent;
        ulong counter;
        uint random=0x9E3779B9;
        readonly float[] levels={1,1,1,1,1};
        SoundSmithSettings settings;
        internal Transform Listener;
        internal VoiceBudget Budget;
        internal int Active,Peak,Stolen,Dropped,Throttled,Culled,Effects;

        internal void Setup(SoundSmithSettings cfg, VoiceBudget budget)
        {
            Budget=budget;
            settings=cfg;
            if(cfg)
            {
                levels[0]=cfg.master; levels[1]=cfg.gameplay; levels[2]=cfg.ui;
                levels[3]=cfg.music; levels[4]=cfg.ambience;
                if(cfg.multiplayer) recent=new long[512];
            }
            voices=new Voice[budget.sources];
            if(budget.effects>0)
                silence=AudioClip.Create("SoundSmith tail",2048,2,Math.Max(8000,AudioSettings.outputSampleRate),false);
            history=new LastClip[Math.Max(128,voices.Length*4)];
            cooldowns=new Cooldown[Math.Max(128,voices.Length*4)];
            for(int i=0;i<voices.Length;i++)
            {
                var go=new GameObject("Voice "+(i+1));
                go.transform.SetParent(transform,false);
                var v=voices[i]=new Voice { source=go.AddComponent<AudioSource>() };
                v.source.playOnAwake=false;
                if(i<budget.effects)
                {
                    v.fx=go.AddComponent<LiveFilter>();
                    v.fx.Prepare(AudioSettings.outputSampleRate);
                }
            }
            LocateListener(default,default);
            SceneManager.sceneLoaded+=LocateListener;
        }

        void LocateListener(Scene scene,LoadSceneMode mode)
        {
            var found=FindFirstObjectByType<AudioListener>();
            Listener=found ? found.transform : null;
        }
        void OnDestroy()
        {
            SceneManager.sceneLoaded-=LocateListener;
            if(silence) Destroy(silence);
        }
        internal bool Valid(int i,ulong ticket) => ticket!=0 && voices[i].ticket==ticket;
        internal string VoiceName(int i) => (uint)i<voices.Length && voices[i].ticket!=0 && voices[i].sound ? voices[i].sound.name : null;
        internal void StopAll()
        {
            if(voices==null) return;
            for(int i=0;i<voices.Length;i++) if(voices[i].ticket!=0) Release(i);
        }
        internal void Release(int i)
        {
            var v=voices[i];
            v.source.Stop();
            v.source.clip=null;
            v.source.outputAudioMixerGroup=null;
            if(v.live) { v.fx.Bypass(); Effects--; }
            v.live=false;
            v.sound=null;
            v.target=null;
            v.ticket=0;
            Active--;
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

        internal VoiceHandle Receive(SoundCatalog catalog,SoundEvent msg,double now)
        {
            if(recent==null || msg.eventId==0 || !double.IsFinite(now) || !double.IsFinite(msg.startTime)) return default;
            for(int i=0;i<recent.Length;i++) if(recent[i]==msg.eventId) return Reject(null,"Duplicate event");
            var sound=catalog.Find(msg.soundId);
            if(!sound) return Reject(null,"Unknown sound ID");
            recent[nextEvent++ & 511]=msg.eventId;
            return Trigger(sound,msg.spatial,msg.position,delay:msg.startTime-now,seed:msg.seed==0?1:msg.seed,network:true);
        }

        // Soft reservations protect free slots for music and UI even under SFX pressure.
        int Pick(AudioBus bus,int priority,bool fx,bool replaceMusic,bool freeOnly=false)
        {
            int m=0,u=0;
            for(int i=0;i<voices.Length;i++)
            {
                Voice v=voices[i];
                if(v.ticket==0) continue;
                if(v.bus==AudioBus.Music) m++;
                if(v.bus==AudioBus.UI) u++;
            }
            int best=-1, score=int.MinValue;
            ulong oldest=ulong.MaxValue;
            for(int i=0;i<voices.Length;i++)
            {
                var v=voices[i];
                bool free=v.ticket==0;
                if((freeOnly && !free) || (fx && !v.fx)) continue;
                int music=m+(bus==AudioBus.Music?1:0)-(!free&&v.bus==AudioBus.Music?1:0);
                int ui=u+(bus==AudioBus.UI?1:0)-(!free&&v.bus==AudioBus.UI?1:0);
                if(Active+(free?1:0)+Math.Max(0,Budget.music-music)+Math.Max(0,Budget.ui-ui)>voices.Length) continue;
                bool replacing=!free && replaceMusic && v.bus==AudioBus.Music;
                if(!free && !replacing && ((settings && !settings.steal) || (!v.tail && v.source.priority<priority))) continue;
                int value=free ? 1000+(v.fx?0:1) : replacing ? 500 : v.tail ? 400 : v.source.priority;
                if(value>score || (value==score && v.ticket<oldest))
                { best=i; score=value; oldest=v.ticket; }
            }
            return best;
        }

        internal VoiceHandle Trigger(Sound sound,bool spatial=false,Vector3 position=default,
            Transform follow=null,bool music=false,float fade=0,double delay=0,uint seed=0,bool network=false)
        {
            if(!sound || sound.clips==null || sound.clips.Length==0 || !double.IsFinite(delay)) return Reject(sound,"Missing sound, clips or invalid delay");
            double now=AudioSettings.dspTime;
            if(spatial && sound.spatialBlend>0 && (!settings || settings.cullDistant) && Listener &&
                (Listener.position-position).sqrMagnitude>sound.farDistance*sound.farDistance)
            { Culled++; return Reject(sound,"Too far"); }
            int count=0, cd=-1;
            for(int i=0;i<voices.Length;i++) if(voices[i].ticket!=0 && !voices[i].tail && voices[i].sound==sound) count++;
            if(count>=sound.maxInstances && !music) { Throttled++; return Reject(sound,"Instance limit"); }
            if(sound.cooldown>0)
            {
                for(int i=0;i<cooldowns.Length;i++)
                {
                    if(cooldowns[i].until<=now) { if(cd<0) cd=i; continue; }
                    if(cooldowns[i].sound==sound) { Throttled++; return Reject(sound,"Cooldown"); }
                }
                if(cd<0) { Throttled++; return Reject(sound,"Cooldown table full"); }
            }
            if(seed==0) seed=Next(ref random);
            // Network events must agree regardless of local rejection or arrival order.
            int last=-1;
            if(sound.avoidRepeats && !network)
                for(int i=0;i<history.Length;i++)
                    if(history[i].sound==sound) { last=i; break; }
            int index=SoundDesign.Pick(sound,Next(ref seed),last<0?null:history[last].clip);
            if(index<0) return Reject(sound,"No playable variation");
            var clip=sound.Clip(index);
            if(!clip || clip.loadState==AudioDataLoadState.Failed || clip.length<=0)
                return Reject(sound,sound.NeedsMix?"Missing mix. Save in Studio":"Clip unavailable");
            float pitchDelta=Range(ref seed,sound.pitchVariation);
            uint motionSeed=seed;
            var motion=new PitchMotion(sound,motionSeed,pitchDelta);
            double late=network ? Math.Max(0,-delay) : 0;
            double offset=sound.StartOffset(clip.length,motion.Travel(late),1);
            if(offset<0) return Reject(sound,"Start past end");
            var bus=music ? AudioBus.Music : sound.bus;
            bool live=sound.processing==Processing.Live;
            bool fallback=live && (!settings || settings.dryFallback);
            int id=Pick(bus,sound.priority,live,music,fallback);
            if(fallback && id<0)
            {
                id=Pick(bus,sound.priority,false,music);
                live=id>=0 && voices[id].fx;
            }
            if(id<0)
            {
                Dropped++;
                Trace(sound,live?"Live FX unavailable":Active<Budget.sources?"Reserved for UI or music":
                    settings && !settings.steal?"Pool full • stealing off":"Pool full • priority protected");
                return default;
            }
            if(sound.avoidRepeats && !network)
            {
                if(last<0) last=(int)((uint)nextHistory++%(uint)history.Length);
                history[last]=new LastClip { sound=sound,clip=sound.clips[index] };
            }
            var v=voices[id];
            if(v.ticket!=0) { Trace(v.sound,"Stolen by incoming priority",id); Release(id); Stolen++; }
            if(music)
                for(int i=0;i<voices.Length;i++)
                    if(voices[i].ticket!=0 && voices[i].bus==AudioBus.Music) Fade(i,fade);
            if(cd>=0) cooldowns[cd]=new Cooldown {sound=sound,until=now+sound.cooldown};
            v.ticket=++counter; v.sound=sound; v.bus=bus;
            v.target=follow; v.follows=follow; v.live=live;
            v.stopping=v.paused=v.tail=false;
            v.duration=music ? fade : sound.fadeIn;
            v.elapsed=0; v.from=v.envelope=v.duration>0 ? 0 : 1;
            v.variance=Range(ref seed,sound.volumeVariation);
            v.motion=motion; v.motionSeed=motionSeed; v.pitchDelta=pitchDelta; v.late=late;
            v.variation=index; v.trim=sound.Trim(index); v.gain=v.endGain=1;
            v.start=now+Math.Max(0,delay);
            var s=v.source;
            s.clip=clip; s.loop=sound.loop;
            s.outputAudioMixerGroup=settings ? settings.Route(bus) : null;
            s.pitch=motion.At(late); s.panStereo=Mathf.Clamp(sound.pan+Range(ref seed,sound.panVariation),-1,1);
            s.priority=sound.priority;
            s.transform.position=position; s.spatialBlend=spatial ? sound.spatialBlend : 0;
            s.minDistance=Mathf.Max(.01f,sound.nearDistance); s.maxDistance=Mathf.Max(s.minDistance,sound.farDistance);
            s.spread=sound.spread; s.dopplerLevel=sound.doppler; s.rolloffMode=sound.rolloff;
            if(live) { v.fx.Publish(sound.tone,true); Effects++; }
            Apply(v);
            s.timeSamples=Math.Min(clip.samples-1,(int)(offset*clip.frequency));
            if(delay>0) s.PlayScheduled(v.start); else s.Play();
            Active++; Peak=Math.Max(Peak,Active);
            Trace(sound, sound.processing==Processing.Live && !live ? "Playing dry • FX full" :
                delay>0 ? "Scheduled" : "Playing",id);
            return new VoiceHandle(this,id,v.ticket);
        }

        void Apply(Voice v,Sound draft=null)
        {
            float bus=v.bus==AudioBus.Master ? 1 : levels[(int)v.bus];
            v.source.volume=Mathf.Clamp01((draft?draft:v.sound).volume+v.variance)*v.trim*v.gain*v.envelope*v.endGain*levels[0]*bus;
        }
        internal void Gain(int id,float gain) { voices[id].gain=Mathf.Clamp01(gain); Apply(voices[id]); }
        internal void Pitch(int id,float pitch)
        {
            voices[id].motion=default;
            voices[id].source.pitch=Mathf.Clamp(pitch,.1f,3);
        }
        internal float Volume(AudioBus bus) => levels[(int)bus];
        internal void Volume(AudioBus bus,float level)
        {
            levels[(int)bus]=Mathf.Clamp01(level);
            foreach(var v in voices) if(v.ticket!=0 && v.sound) Apply(v);
        }
        internal void Fade(int i,float seconds)
        {
            var v=voices[i];
            if(seconds<=0 || v.paused) { Release(i); return; }
            v.stopping=true; v.duration=seconds; v.elapsed=0; v.from=v.envelope;
        }
        internal void Pause(int i,bool pause)
        {
            var v=voices[i];
            if(v.paused==pause) return;
            v.paused=pause;
            if(pause) { v.pausedAt=AudioSettings.dspTime; v.source.Pause(); }
            else { v.start+=AudioSettings.dspTime-v.pausedAt; v.tailEnd+=AudioSettings.dspTime-v.pausedAt; v.source.UnPause(); }
        }
#if UNITY_EDITOR
        internal void Refresh(Sound sound,Sound draft)
        {
            foreach(var v in voices)
            {
                if(v.sound!=sound || v.ticket==0) continue;
                if(!v.tail) v.source.loop=draft.loop;
                uint rng=v.motionSeed;
                v.pitchDelta=((rng>>8)*(2f/16777216)-1)*draft.pitchVariation;
                v.variance=Range(ref rng,draft.volumeVariation);
                v.trim=draft.Trim(v.variation);
                v.motion=new PitchMotion(draft,v.motionSeed,v.pitchDelta);
                v.source.pitch=v.motion.At(Math.Max(0,(v.paused?v.pausedAt:AudioSettings.dspTime)-v.start)+v.late);
                v.source.panStereo=Mathf.Clamp(draft.pan+Range(ref rng,draft.panVariation),-1,1);
                if(v.live) v.fx.Publish(draft.tone,false);
                Apply(v,draft);
            }
        }
#endif
        void Update()
        {
            if(Active==0 || AudioListener.pause) return;
            double now=AudioSettings.dspTime;
            for(int i=0;i<voices.Length;i++)
            {
                var v=voices[i];
                if(v.ticket==0) continue;
                if(!v.sound || (v.follows && !v.target)) { Release(i); continue; }
                if(v.follows) v.source.transform.position=v.target.position;
                if(v.paused || now<v.start) continue;
                if(v.tail && now>=v.tailEnd) { Release(i); continue; }
                if(!v.source.isPlaying && v.source.clip.loadState!=AudioDataLoadState.Loading)
                {
                    if(!v.live || v.tail || v.sound.tone.mix<=0 || v.source.clip.loadState==AudioDataLoadState.Failed)
                    { Release(i); continue; }
                    // Drive the existing filter with silence so a short clip can ring out.
                    v.tail=true; v.tailEnd=now+v.sound.tone.decay+v.sound.tone.preDelay*.001+.15;
                    v.source.clip=silence; v.source.loop=true; v.source.pitch=1; v.source.Play();
                }
                if(!v.tail && v.motion.Moving) v.source.pitch=v.motion.At(now-v.start+v.late);
                if(!v.tail && !v.source.loop && v.sound.fadeOut>0)
                {
                    float remaining=v.source.clip.length-(float)v.source.timeSamples/v.source.clip.frequency;
                    v.endGain=SoundDesign.Fade(v.sound.fadeOutCurve,1-remaining/v.sound.fadeOut,true);
                    Apply(v);
                }
                if(v.duration<=0) continue;
                v.elapsed+=Time.unscaledDeltaTime;
                v.envelope=v.stopping ? v.from*SoundDesign.Fade(v.sound.fadeOutCurve,v.elapsed/v.duration,true)
                    : SoundDesign.Fade(v.sound.fadeInCurve,v.elapsed/v.duration,false);
                if(v.elapsed>=v.duration)
                {
                    if(v.stopping) { Release(i); continue; }
                    v.duration=0;
                }
                Apply(v);
            }
        }
    }
}
