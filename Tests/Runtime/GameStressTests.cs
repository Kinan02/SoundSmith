using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace Kinan.SoundSmith.Tests
{
    /// <summary>
    /// Plays a small game at full speed: a player walks between 48 torches while enemies spawn and die, guns fire,
    /// music changes, the pause menu opens, the player respawns and the audio device resets.
    /// Every frame checks the pool. Runs in the editor and in a built player.
    /// </summary>
    [PrebuildSetup(typeof(TestRecordings)),PostBuildCleanup(typeof(TestRecordings))]
    public sealed class GameStressTests
    {
        const float Length=20;
        readonly List<Object> made=new List<Object>();
        System.Random dice;
        SoundSmithSettings cfg;
        T Keep<T>(T item) where T:Object { made.Add(item); return item; }
        float Roll(float min,float max) => min+(float)dice.NextDouble()*(max-min);

        Sound Make(string name,bool loop,AudioBus bus,int priority,params string[] takes)
        {
            var s=Keep(ScriptableObject.CreateInstance<Sound>());
            s.name=name; s.clips=(takes.Length==0?new[]{name}:takes).Select(TestRecordings.Load).ToArray(); s.loop=loop; s.bus=bus; s.priority=priority; s.farDistance=24;
            return s;
        }
        GameObject Camera(Vector3 at)
        {
            var g=Keep(new GameObject("camera")); g.transform.position=at; g.AddComponent<AudioListener>();
            return g;
        }
        AudioEmitter Emit(Sound sound,Vector3 at,float fade,EmitterVoice voice=EmitterVoice.Shared)
        {
            var g=Keep(new GameObject(sound.name)); g.SetActive(false); g.transform.position=at;
            var e=g.AddComponent<AudioEmitter>(); e.sound=sound; e.fadeOut=fade; e.voice=voice;
            g.SetActive(true);
            return e;
        }
        [SetUp] public void Init() => cfg=Keep(ScriptableObject.CreateInstance<SoundSmithSettings>());
        [TearDown] public void End()
        {
            SoundSmithAudio.Shutdown();
            foreach(var item in made) if(item) Object.DestroyImmediate(item);
            made.Clear();
        }

        [UnityTest,Timeout(120000)] public IEnumerator PhoneSession() => Session("Phone",VoiceBudget.Preset(QualityTier.MobileLow),11);
        [UnityTest,Timeout(120000)] public IEnumerator DesktopSession() => Session("Desktop",VoiceBudget.Preset(QualityTier.PCBalanced),23);
        [UnityTest,Timeout(120000)] public IEnumerator PhoneSessionWithoutStealing()
        {
            cfg.steal=false;
            return Session("No stealing",VoiceBudget.Preset(QualityTier.MobileLow),37);
        }

        IEnumerator Session(string title,VoiceBudget budget,int seed)
        {
            dice=new System.Random(seed);
            cfg.multiplayer=true;
            var torch=Make("torch",true,AudioBus.Ambience,128); torch.maxInstances=4;
            var wind=Make("wind",true,AudioBus.Ambience,60);
            var motor=Make("motor",true,AudioBus.Gameplay,128); motor.pitchMovement=true; motor.maxInstances=3;
            var themes=new[]{Make("calm",true,AudioBus.Music,128),Make("battle",true,AudioBus.Music,128)};
            var step=Make("step",false,AudioBus.Gameplay,128,"step0","step1","step2");
            step.avoidRepeats=true; step.weights=new float[]{3,2,1}; step.pitchVariation=.08f; step.cooldown=.05f;
            var gun=Make("gun",false,AudioBus.Gameplay,128); gun.maxInstances=16; gun.volumeVariation=.1f;
            var blast=Make("blast",false,AudioBus.Gameplay,90);
            blast.processing=Processing.Live; blast.tone.mix=.4f; blast.tone.decay=.8f; blast.fadeOut=.1f;
            gun.startSeconds=.02f; gun.endSeconds=.3f;
            var roar=Make("motor",true,AudioBus.Gameplay,128); var car=Emit(roar,Vector3.zero,.1f,EmitterVoice.Own);
            var click=Make("click",false,AudioBus.UI,40);
            var line=Make("line",false,AudioBus.Gameplay,30); line.playAs=PlayAs.TwoD; line.fadeIn=.05f;
            var catalog=Keep(ScriptableObject.CreateInstance<SoundCatalog>());
            catalog.entries=new[]{new SoundCatalog.Entry{id=1,sound=gun},new SoundCatalog.Entry{id=2,sound=blast}};

            var player=Camera(Vector3.zero);
            SoundSmithAudio.Initialize(cfg,budget);
            var pool=SoundSmithAudio.Pool;
            var torches=new List<AudioEmitter>();
            for(int x=0;x<8;x++) for(int z=0;z<6;z++) torches.Add(Emit(torch,new Vector3(x*15,0,z*15),.1f));
            var enemies=new AudioEmitter[10];
            var ambience=SoundSmithAudio.Play(wind);
            var music=SoundSmithAudio.PlayMusic(themes[0],.3f);
            Assert.IsTrue(ambience.IsValid && music.IsValid);

            var stale=new List<VoiceHandle>();
            var samples=new float[1024];
            float began=Time.realtimeSinceStartup, dead=0, menuUntil=0, standing=0, steps=0, shots=0, clicks=0, spawns=0, events=0;
            int goal=dice.Next(48), visits=0, frames=0, requests=0, stage=0, track=0;
            long eventId=0, bytes=0;
            double slowest=0;
            bool resetHeard=false;
            float resetAt=-1;
            var timer=new System.Diagnostics.Stopwatch();
            VoiceHandle Measured(Func<VoiceHandle> call)
            {
                requests++;
                timer.Restart();
                long before=GC.GetAllocatedBytesForCurrentThread();
                var handle=call();
                // The very first calls compile code. A missing listener triggers a search, which allocates.
                if(frames>60 && dead<=0) bytes+=GC.GetAllocatedBytesForCurrentThread()-before;
                slowest=Math.Max(slowest,frames>60?timer.Elapsed.TotalMilliseconds:0);
                return handle;
            }
            Vector3 Here() => player ? player.transform.position : Vector3.zero;
            Func<VoiceHandle> playStep=()=>SoundSmithAudio.PlayAt(step,Here()), playClick=()=>SoundSmithAudio.Play(click),
                playLine=()=>SoundSmithAudio.PlayAt(line,Vector3.one*5000);
            Vector3 aim=default; Transform near=null; SoundEvent message=default; double network=0;
            Func<VoiceHandle> playGun=()=>SoundSmithAudio.PlayAt(gun,aim), playBlast=()=>SoundSmithAudio.PlayFollowing(blast,near),
                playEvent=()=>SoundSmithAudio.PlayEvent(catalog,message,network);

            while(Time.realtimeSinceStartup-began<Length)
            {
                float time=(Time.realtimeSinceStartup-began)/Length, dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
                bool menu=Time.realtimeSinceStartup<menuUntil;
                if(!menu && SoundSmithAudio.IsBusPaused(AudioBus.Gameplay))
                {
                    SoundSmithAudio.PauseBus(AudioBus.Gameplay,false); SoundSmithAudio.PauseBus(AudioBus.Ambience,false);
                    standing=0;
                }
                if(player && !menu)
                {
                    // Walk to a torch and stand there. It has to be audible by then.
                    var to=torches[goal].transform.position+Vector3.forward;
                    player.transform.position=Vector3.MoveTowards(player.transform.position,to,45*dt);
                    if(player.transform.position==to) standing+=dt; else standing=0;
                    if(standing>.9f)
                    {
                        Assert.IsTrue(torches[goal].IsPlaying,"Lost torch "+goal);
                        if(cfg.steal || SoundSmithAudio.Active<budget.sources-budget.ui)
                            Assert.IsTrue(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Any(s=>s.isPlaying && s.clip==torch.clips[0]
                                && Vector3.Distance(s.transform.position,to)<1.1f),$"Torch {goal} is silent at {time:P0}");
                        visits++; goal=dice.Next(48); standing=0;
                    }
                }
                if(!menu)
                {
                    if((steps-=dt)<0) { steps=.28f; stale.Add(Measured(playStep)); }
                    if((shots-=dt)<0)
                    {
                        shots=.07f; aim=Here()+new Vector3(Roll(-30,30),0,Roll(-30,30));
                        stale.Add(Measured(playGun));
                    }
                    if((spawns-=dt)<0)
                    {
                        spawns=.3f;
                        int i=dice.Next(enemies.Length);
                        if(enemies[i])
                        {
                            near=enemies[i].transform;
                            Measured(playBlast);
                            Object.Destroy(enemies[i].gameObject);
                        }
                        else enemies[i]=Emit(motor,Here()+new Vector3(Roll(-40,40),0,Roll(-40,40)),.2f);
                        if(dice.Next(4)==0) stale.Add(Measured(playLine));
                    }
                    foreach(var e in enemies) if(e) e.transform.position+=new Vector3(Roll(-9,9),0,Roll(-9,9))*dt;
                    if((events-=dt)<0)
                    {
                        events=.2f; network=time*Length;
                        message=new SoundEvent{soundId=1+dice.Next(2),eventId=++eventId,seed=(uint)eventId,spatial=true,position=Here(),startTime=network+Roll(-.1f,.1f)};
                        Measured(playEvent);
                        Assert.IsFalse(SoundSmithAudio.PlayEvent(catalog,message,network).IsValid,"A confirmed event played twice.");
                    }
                }
                if((clicks-=dt)<0)
                {
                    clicks=.35f;
                    Assert.IsTrue(Measured(playClick).IsValid,"The interface must always respond.");
                }
                if(stale.Count>40)
                {
                    var h=stale[dice.Next(stale.Count)];
                    switch(dice.Next(6))
                    {
                        case 0: h.Stop(); break;
                        case 1: h.FadeOut(.05f); break;
                        case 2: h.SetPitch(1.4f); break;
                        case 3: h.SetVolume(.4f); break;
                        case 4: h.Pause(); h.Pause(false); break;
                        default: stale.RemoveRange(0,20); break;
                    }
                }
                if(dead>0 && (dead-=dt)<=0) { player=Camera(torches[goal].transform.position); standing=-.5f; }

                // Scripted moments, spread over the session.
                if(stage<1 && time>.15f) { stage=1; music=SoundSmithAudio.PlayMusic(themes[track=1],.5f); }
                if(stage<2 && time>.28f)
                {
                    stage=2; menuUntil=Time.realtimeSinceStartup+1;
                    SoundSmithAudio.PauseBus(AudioBus.Gameplay); SoundSmithAudio.PauseBus(AudioBus.Ambience);
                }
                if(stage<3 && time>.45f)
                {
                    stage=3; resetAt=Time.realtimeSinceStartup;
                    AudioSettings.Reset(AudioSettings.GetConfiguration());
                }
                if(stage<4 && time>.58f)
                {
                    // The player dies. The death camera stays behind with a disabled listener.
                    stage=4; dead=.4f;
                    player.GetComponent<AudioListener>().enabled=false; player.transform.position=Vector3.one*9000; player=null;
                }
                if(stage<5 && time>.72f) { stage=5; aim=Here(); for(int i=0;i<300;i++) Measured(playGun); }
                if(stage<6 && time>.8f)
                {
                    stage=6;
                    Assert.AreEqual(music,SoundSmithAudio.PlayMusic(themes[track],.5f),"The same track restarted.");
                    for(int i=0;i<=10;i++) SoundSmithAudio.SetVolume(AudioBus.Master,i*.1f);
                }

                car.transform.position=Here()+Vector3.forward*3; car.SetPitch(1+Mathf.Sin(time*40)*.4f);
                yield return null;
                frames++;
                Assert.IsTrue(car.IsPlaying && (menu || car.source.isPlaying || SoundSmithAudio.IsBusPaused(AudioBus.Gameplay)),"The car lost its engine.");
                Assert.IsNull(pool.Inconsistency());
                Assert.IsTrue(ambience.IsValid,"The wind died."); Assert.IsTrue(music.IsValid,"The music died.");
                Assert.IsFalse(music.IsWaiting,"The music lost its reserved voice.");
                if(cfg.steal) Assert.IsFalse(ambience.IsWaiting,"Important ambience lost its voice.");
                Assert.LessOrEqual(SoundSmithAudio.Active,budget.sources);
                if(resetAt>0 && !resetHeard)
                {
                    AudioListener.GetOutputData(samples,0);
                    resetHeard=samples.Any(s=>Mathf.Abs(s)>.0001f);
                    if(!resetHeard) Assert.Less(Time.realtimeSinceStartup-resetAt,1.5f,"No audible output after the device reset.");
                }
            }
            Debug.Log($"SoundSmith game • {title} • {(Application.isEditor?"Editor":"Player")} • {frames} frames, {requests} requests, {visits} torches visited, peak {SoundSmithAudio.Peak}/{budget.sources}, "+
                $"stolen {SoundSmithAudio.Stolen}, dropped {SoundSmithAudio.Dropped}, culled {SoundSmithAudio.Culled}, throttled {SoundSmithAudio.Throttled}, waiting {SoundSmithAudio.Waiting}, "+
                $"slowest request {slowest:F3} ms, {bytes} bytes allocated by requests");
            Assert.AreEqual(6,stage); Assert.GreaterOrEqual(visits,5); Assert.IsTrue(resetHeard);
            Assert.Zero(bytes,"Playing sounds must not feed the garbage collector.");
            foreach(var t in torches) Object.Destroy(t.gameObject);
            Object.Destroy(car.gameObject);
            foreach(var e in enemies) if(e) Object.Destroy(e.gameObject);
            SoundSmithAudio.StopMusic(.1f); SoundSmithAudio.StopBus(AudioBus.Master,.1f);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.AreEqual(0,SoundSmithAudio.Active+SoundSmithAudio.Waiting+SoundSmithAudio.OwnVoices,"Something kept playing after the level ended.");
            Assert.IsNull(pool.Inconsistency());
            SoundSmithAudio.Shutdown();
            yield return null;
            Assert.IsEmpty(Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include,FindObjectsSortMode.None),"Leaked sources.");
        }
    }
}
