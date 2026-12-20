using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kinan.AudioKit
{
    internal sealed class VoicePool : MonoBehaviour
    {
        sealed class Voice
        {
            internal AudioSource source;
            internal AudioCue cue;
            internal AudioBus bus;
            internal LiveFilter fx;
            internal Transform target;
            internal ulong ticket;
            internal double start, pausedAt, tailEnd;
            internal bool follows, paused, stopping, live, tail;
            internal float gain, variance, envelope, from, duration, elapsed;
        }
        struct Cooldown { public AudioCue cue; public double until; }
        Voice[] voices;
        AudioClip silence;
        Cooldown[] cooldowns;
        long[] recent;
        int nextEvent;
        ulong counter;
        uint random=0x9E3779B9;
        readonly float[] levels={1,1,1,1,1};
        AudioKitSettings settings;
        internal Transform Listener;
        internal VoiceBudget Budget;
        internal int Active,Peak,Stolen,Dropped,Throttled,Culled,Effects;

        internal void Setup(AudioKitSettings cfg, VoiceBudget budget)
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
                silence=AudioClip.Create("AudioKit tail",2048,2,Math.Max(8000,AudioSettings.outputSampleRate),false);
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
        internal string VoiceName(int i) => (uint)i<voices.Length && voices[i].ticket!=0 && voices[i].cue ? voices[i].cue.name : null;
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
            v.cue=null;
            v.target=null;
            v.ticket=0;
            Active--;
        }

        static uint Next(ref uint state)
        {
            state^=state<<13; state^=state>>17; state^=state<<5;
            return state;
        }
        static float Range(ref uint seed,float amount) => ((Next(ref seed)>>8)*(2f/16777216)-1)*amount;

        internal VoiceHandle Receive(SoundCatalog catalog,SoundEvent msg,double now)
        {
            if(recent==null || msg.eventId==0 || !double.IsFinite(now) || !double.IsFinite(msg.startTime)) return default;
            for(int i=0;i<recent.Length;i++) if(recent[i]==msg.eventId) return default;
            var cue=catalog.Find(msg.soundId);
            if(!cue) return default;
            recent[nextEvent++ & 511]=msg.eventId;
            return Trigger(cue,msg.spatial,msg.position,delay:msg.startTime-now,seed:msg.seed==0?1:msg.seed,network:true);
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

        internal VoiceHandle Trigger(AudioCue cue,bool spatial=false,Vector3 position=default,
            Transform follow=null,bool music=false,float fade=0,double delay=0,uint seed=0,bool network=false)
        {
            if(!cue || cue.clips==null || cue.clips.Length==0 || !double.IsFinite(delay)) return default;
            double now=AudioSettings.dspTime;
            if(spatial && cue.spatialBlend>0 && (!settings || settings.cullDistant) && Listener &&
                (Listener.position-position).sqrMagnitude>cue.farDistance*cue.farDistance)
            { Culled++; return default; }
            int count=0, cd=-1;
            for(int i=0;i<voices.Length;i++) if(voices[i].ticket!=0 && !voices[i].tail && voices[i].cue==cue) count++;
            if(count>=cue.maxInstances && !music) { Throttled++; return default; }
            if(cue.cooldown>0)
            {
                for(int i=0;i<cooldowns.Length;i++)
                {
                    if(cooldowns[i].until<=now) { if(cd<0) cd=i; continue; }
                    if(cooldowns[i].cue==cue) { Throttled++; return default; }
                }
                if(cd<0) { Throttled++; return default; }
            }
            if(seed==0) seed=Next(ref random);
            int index=(int)(Next(ref seed)%(uint)cue.clips.Length);
            var clip=cue.Clip(index);
            if(!clip || clip.loadState==AudioDataLoadState.Failed || clip.length<=0) return default;
            float pitch=Mathf.Clamp(cue.pitch+Range(ref seed,cue.pitchVariation),.1f,3);
            double offset=network ? Math.Max(0,-delay)*pitch : 0;
            if(offset>=clip.length && !cue.loop && !music) return default;
            var bus=music ? AudioBus.Music : cue.bus;
            bool live=cue.processing==Processing.Live;
            bool fallback=live && (!settings || settings.dryFallback);
            int id=Pick(bus,cue.priority,live,music,fallback);
            if(fallback && id<0)
            {
                id=Pick(bus,cue.priority,false,music);
                live=id>=0 && voices[id].fx;
            }
            if(id<0) { Dropped++; return default; }
            var v=voices[id];
            if(v.ticket!=0) { Release(id); Stolen++; }
            if(music)
                for(int i=0;i<voices.Length;i++)
                    if(voices[i].ticket!=0 && voices[i].bus==AudioBus.Music) Fade(i,fade);
            if(cd>=0) cooldowns[cd]=new Cooldown {cue=cue,until=now+cue.cooldown};
            v.ticket=++counter; v.cue=cue; v.bus=bus;
            v.target=follow; v.follows=follow; v.live=live;
            v.stopping=v.paused=v.tail=false;
            v.duration=music ? fade : cue.fadeIn;
            v.elapsed=0; v.from=v.envelope=v.duration>0 ? 0 : 1;
            v.variance=Range(ref seed,cue.volumeVariation);
            v.gain=1;
            v.start=now+Math.Max(0,delay);
            var s=v.source;
            s.clip=clip; s.loop=cue.loop || music;
            s.outputAudioMixerGroup=settings ? settings.Route(bus) : null;
            s.pitch=pitch; s.panStereo=Mathf.Clamp(cue.pan+Range(ref seed,cue.panVariation),-1,1);
            s.priority=cue.priority;
            s.transform.position=position; s.spatialBlend=spatial ? cue.spatialBlend : 0;
            s.minDistance=Mathf.Max(.01f,cue.nearDistance); s.maxDistance=Mathf.Max(s.minDistance,cue.farDistance);
            s.spread=cue.spread; s.dopplerLevel=cue.doppler; s.rolloffMode=cue.rolloff;
            if(live) { v.fx.Publish(cue.tone,true); Effects++; }
            Apply(v);
            if(offset>0) s.time=(float)(offset%clip.length);
            if(delay>0) s.PlayScheduled(v.start); else s.Play();
            Active++; Peak=Math.Max(Peak,Active);
            return new VoiceHandle(this,id,v.ticket);
        }

        void Apply(Voice v)
        {
            float bus=v.bus==AudioBus.Master ? 1 : levels[(int)v.bus];
            v.source.volume=Mathf.Clamp01(v.cue.volume+v.variance)*v.gain*v.envelope*levels[0]*bus;
        }
        internal void Gain(int id,float gain) { voices[id].gain=Mathf.Clamp01(gain); Apply(voices[id]); }
        internal void Pitch(int id,float pitch) => voices[id].source.pitch=Mathf.Clamp(pitch,.1f,3);
        internal float Volume(AudioBus bus) => levels[(int)bus];
        internal void Volume(AudioBus bus,float level)
        {
            levels[(int)bus]=Mathf.Clamp01(level);
            foreach(var v in voices) if(v.ticket!=0 && v.cue) Apply(v);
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
        internal void Refresh(AudioCue cue)
        {
            foreach(var v in voices)
            {
                if(v.cue!=cue || v.ticket==0) continue;
                v.source.pitch=cue.pitch; v.source.panStereo=cue.pan;
                if(v.live) v.fx.Publish(cue.tone,false);
                Apply(v);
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
                if(!v.cue || (v.follows && !v.target)) { Release(i); continue; }
                if(v.follows) v.source.transform.position=v.target.position;
                if(v.paused || now<v.start) continue;
                if(v.tail && now>=v.tailEnd) { Release(i); continue; }
                if(!v.source.isPlaying && v.source.clip.loadState!=AudioDataLoadState.Loading)
                {
                    if(!v.live || v.tail || v.cue.tone.mix<=0 || v.source.clip.loadState==AudioDataLoadState.Failed)
                    { Release(i); continue; }
                    // Drive the existing filter with silence so a short clip can ring out.
                    v.tail=true; v.tailEnd=now+v.cue.tone.decay+v.cue.tone.preDelay*.001+.15;
                    v.source.clip=silence; v.source.loop=true; v.source.pitch=1; v.source.Play();
                }
                if(v.duration<=0) continue;
                v.elapsed+=Time.unscaledDeltaTime;
                v.envelope=Mathf.Lerp(v.from,v.stopping ? 0 : 1,v.elapsed/v.duration);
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
