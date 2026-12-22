using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kinan.SoundSmith.Tests
{
    /// <summary>One test for each situation that once left a game silent.</summary>
    [PrebuildSetup(typeof(TestRecordings)),PostBuildCleanup(typeof(TestRecordings))]
    public sealed class ReliabilityTests
    {
        const int Rate=16000;
        readonly List<Object> made=new List<Object>();
        SoundSmithSettings cfg;
        AudioClip clip;
        Sound loop,shot;
        T Keep<T>(T item) where T:Object { made.Add(item); return item; }
        AudioClip Tone(string name,float seconds,float level=.01f)
        {
            var c=Keep(AudioClip.Create(name,(int)(seconds*Rate),1,Rate,false));
            c.SetData(Enumerable.Range(0,c.samples).Select(i=>level*Mathf.Sin(i*.17f)).ToArray(),0);
            return c;
        }
        Sound Make(string name,AudioClip source,bool looping)
        {
            var s=Keep(ScriptableObject.CreateInstance<Sound>());
            s.name=name; s.clips=new[]{source}; s.loop=looping; s.maxInstances=64; s.farDistance=20;
            return s;
        }
        GameObject Ear(Vector3 at,bool on=true)
        {
            var g=Keep(new GameObject("ear")); g.transform.position=at;
            g.AddComponent<AudioListener>().enabled=on;
            return g;
        }
        AudioEmitter Emit(Sound sound,Vector3 at,float fade=0)
        {
            var g=Keep(new GameObject("emitter")); g.SetActive(false); g.transform.position=at;
            var e=g.AddComponent<AudioEmitter>(); e.sound=sound; e.fadeOut=fade;
            g.SetActive(true);
            return e;
        }
        static void Start(SoundSmithSettings settings,int voices=12,int effects=1) =>
            SoundSmithAudio.Initialize(settings,new VoiceBudget(voices,2,2,effects));
        static WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds);
        static AudioSource[] Sounding() => Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(s=>s.isPlaying).ToArray();
        static void Healthy() => Assert.IsNull(SoundSmithAudio.Pool.Inconsistency());

        [SetUp] public void Init()
        {
            PlaybackWarnings.Clear();
            cfg=Keep(ScriptableObject.CreateInstance<SoundSmithSettings>());
            clip=Tone("tone",1);
            loop=Make("ambience",clip,true);
            shot=Make("shot",clip,false);
        }
        [TearDown] public void End()
        {
            LiveFilter.Supported=true;
            SoundSmithAudio.Shutdown();
            foreach(var item in made) if(item) Object.DestroyImmediate(item);
            made.Clear();
        }

        [UnityTest] public IEnumerator FarLoopStartsOnArrivalAndRestsWhenThePlayerLeaves()
        {
            var ear=Ear(Vector3.right*100);
            Start(cfg);
            var emitter=Emit(loop,Vector3.zero);
            yield return Wait(.2f);
            Assert.IsTrue(emitter.IsPlaying);
            Assert.AreEqual(0,SoundSmithAudio.Active); Assert.AreEqual(1,SoundSmithAudio.Waiting);
            ear.transform.position=Vector3.zero;
            yield return Wait(.3f);
            Assert.AreEqual(1,SoundSmithAudio.Active); Assert.AreEqual(0,SoundSmithAudio.Waiting);
            Assert.AreEqual(1,Sounding().Length);
            ear.transform.position=Vector3.right*100;
            yield return Wait(.2f);
            Assert.AreEqual(0,SoundSmithAudio.Active,"The voice should be free for other sounds.");
            ear.transform.position=Vector3.zero;
            yield return Wait(.3f);
            Assert.AreEqual(1,SoundSmithAudio.Active);
            emitter.gameObject.SetActive(false);
            Assert.AreEqual(0,SoundSmithAudio.Active+SoundSmithAudio.Waiting);
            Healthy();
        }
        [UnityTest] public IEnumerator LoopOutlivesGunfire()
        {
            Ear(Vector3.zero); Start(cfg);
            var ambience=SoundSmithAudio.Play(loop);
            for(int i=0;i<100;i++) Assert.IsTrue(SoundSmithAudio.Play(shot).IsValid);
            Assert.IsTrue(ambience.IsValid); Assert.IsFalse(ambience.IsWaiting);
            yield return Wait(.1f);
            Assert.IsTrue(ambience.Source.isPlaying); Healthy();
        }
        [UnityTest] public IEnumerator StolenLoopResumesInTime()
        {
            Ear(Vector3.zero); Start(cfg,5);
            var track=Make("three seconds",Tone("long",3),true);
            var first=SoundSmithAudio.Play(track);
            double began=AudioSettings.dspTime;
            shot.priority=10;
            var hit=SoundSmithAudio.Play(shot);
            Assert.IsTrue(hit.IsValid); Assert.IsTrue(first.IsValid); Assert.IsTrue(first.IsWaiting);
            Healthy();
            yield return Wait(1.6f);
            Assert.IsFalse(first.IsWaiting,"The loop should return when the shot ends.");
            double expected=(AudioSettings.dspTime-began)%3;
            Assert.AreEqual(expected,first.Source.time,.15,"The loop should continue as if it never stopped.");
            first.SetPitch(2); Assert.AreEqual(2,first.Source.pitch);
            first.Stop(); Assert.IsFalse(first.IsValid); Healthy();
        }
        [UnityTest] public IEnumerator NearestOfManyEmittersIsAlwaysHeard()
        {
            var ear=Ear(Vector3.zero); Start(cfg,10);
            loop.maxInstances=3; loop.farDistance=60;
            var torches=Enumerable.Range(0,40).Select(i=>Emit(loop,Vector3.right*i*8)).ToArray();
            Assert.IsTrue(torches.All(t=>t.IsPlaying),"Every torch keeps a place, even past the instance limit.");
            foreach(int stop in new[]{20,39,3})
            {
                ear.transform.position=torches[stop].transform.position;
                yield return Wait(1.2f);
                Assert.LessOrEqual(SoundSmithAudio.Active,3);
                Assert.IsTrue(Sounding().Any(s=>Vector3.Distance(s.transform.position,ear.transform.position)<.1f),"Silent torch "+stop);
                Healthy();
            }
        }
        [Test] public void RepeatedLoopRequestsStillRespectTheInstanceLimit()
        {
            Ear(Vector3.zero); Start(cfg); loop.maxInstances=1;
            var target=Keep(new GameObject("alarm")).transform;
            Assert.IsTrue(SoundSmithAudio.PlayFollowing(loop,target).IsValid);
            Assert.IsFalse(SoundSmithAudio.PlayFollowing(loop,target).IsValid);
            Assert.IsFalse(SoundSmithAudio.Play(loop).IsValid);
            Assert.AreEqual(0,SoundSmithAudio.Waiting);
        }
        [Test] public void DisabledListenerIsNeverUsedForDistance()
        {
            foreach(bool disabledFirst in new[]{true,false})
            {
                var a=Ear(disabledFirst?Vector3.right*500:Vector3.zero,!disabledFirst);
                var b=Ear(disabledFirst?Vector3.zero:Vector3.right*500,disabledFirst);
                Start(cfg);
                Assert.IsTrue(SoundSmithAudio.PlayAt(shot,Vector3.zero).IsValid);
                Assert.IsFalse(SoundSmithAudio.PlayAt(shot,Vector3.right*500).IsValid);
                SoundSmithAudio.Shutdown();
                Object.DestroyImmediate(a); Object.DestroyImmediate(b);
            }
        }
        [UnityTest] public IEnumerator SwitchingCamerasMovesTheListener()
        {
            var menu=Ear(Vector3.right*500); var player=Ear(Vector3.zero,false);
            Start(cfg);
            Assert.IsFalse(SoundSmithAudio.PlayAt(shot,Vector3.zero).IsValid);
            menu.GetComponent<AudioListener>().enabled=false;
            player.GetComponent<AudioListener>().enabled=true;
            yield return Wait(.7f);
            Assert.IsTrue(SoundSmithAudio.PlayAt(shot,Vector3.zero).IsValid);
            Assert.IsFalse(SoundSmithAudio.PlayAt(shot,Vector3.right*500).IsValid);
            var custom=Keep(new GameObject("custom")).transform; custom.position=Vector3.up*300;
            SoundSmithAudio.SetListener(custom);
            Assert.IsTrue(SoundSmithAudio.PlayAt(shot,Vector3.up*300).IsValid);
            SoundSmithAudio.SetListener(null);
            Assert.IsFalse(SoundSmithAudio.PlayAt(shot,Vector3.up*300).IsValid);
        }
        [UnityTest] public IEnumerator SoundsContinueAfterAnAudioDeviceChange()
        {
            Ear(Vector3.zero); Start(cfg);
            var theme=Make("theme",TestRecordings.Load("calm"),true);
            loop.clips=new[]{TestRecordings.Load("wind")}; shot.clips=new[]{TestRecordings.Load("second")};
            var effect=Make("engine",TestRecordings.Load("motor"),true); effect.processing=Processing.Live; effect.tone.mix=.4f;
            var music=SoundSmithAudio.PlayMusic(theme,0);
            var engine=SoundSmithAudio.Play(effect);
            var hit=SoundSmithAudio.Play(shot);
            var paused=SoundSmithAudio.Play(loop); paused.Pause();
            yield return Wait(.6f);
            float before=music.Source.time;
            AudioSettings.Reset(AudioSettings.GetConfiguration());
            Assert.IsTrue(music.IsValid && engine.IsValid && hit.IsValid && paused.IsValid);
            yield return Wait(.3f);
            Assert.IsTrue(music.Source.isPlaying); Assert.IsTrue(engine.Source.isPlaying);
            Assert.That(music.Source.time,Is.InRange(before,before+.8f),"Music should not restart from the top.");
            Assert.IsFalse(paused.Source.isPlaying);
            paused.Pause(false); yield return null;
            Assert.IsTrue(paused.Source.isPlaying);
            yield return Wait(.7f);
            Assert.IsFalse(hit.IsValid,"One-shots still end on time.");
            Assert.IsTrue(SoundSmithAudio.PlayDelayed(shot,.1).IsValid);
            Healthy();
        }
        [UnityTest] public IEnumerator GeneratedClipsAreReleasedWhenTheDeviceEmptiesThem()
        {
            Ear(Vector3.right*100); Start(cfg);
            var playing=SoundSmithAudio.Play(loop); var waiting=SoundSmithAudio.PlayAt(loop,Vector3.zero);
            Assert.IsTrue(playing.IsValid && waiting.IsWaiting);
            LogAssert.Expect(LogType.Warning,new Regex("generated from code"));
            AudioSettings.Reset(AudioSettings.GetConfiguration());
            Assert.IsFalse(playing.IsValid || waiting.IsValid);
            yield return Wait(.2f);
            clip.SetData(new float[clip.samples>0?clip.samples:1],0);
            Healthy();
        }
        [UnityTest] public IEnumerator FadeOutCancelsASoundThatHasNotStarted()
        {
            Ear(Vector3.zero); Start(cfg);
            var later=SoundSmithAudio.PlayDelayed(shot,1); later.FadeOut(.5f);
            Assert.IsFalse(later.IsValid); Assert.AreEqual(0,SoundSmithAudio.Active);
            yield return Wait(.1f); Healthy();
        }
        [UnityTest] public IEnumerator EmitterFadesAfterItsObjectIsDestroyed()
        {
            Ear(Vector3.zero); Start(cfg);
            var emitter=Emit(loop,Vector3.one,.5f);
            yield return Wait(.1f);
            Object.Destroy(emitter.gameObject);
            yield return Wait(.2f);
            Assert.AreEqual(1,SoundSmithAudio.Active,"The fade was cut short.");
            var source=Sounding().Single();
            Assert.That(source.volume,Is.InRange(.05f,.75f));
            Assert.AreEqual(Vector3.one,source.transform.position);
            yield return Wait(.5f);
            Assert.AreEqual(0,SoundSmithAudio.Active); Healthy();
        }
        [Test] public void EverySessionSoundsDifferent()
        {
            string Session()
            {
                Start(cfg); shot.pitchVariation=.5f;
                var text="";
                for(int i=0;i<6;i++) { var h=SoundSmithAudio.Play(shot); text+=h.Source.pitch.ToString("F4")+" "; h.Stop(); }
                return text;
            }
            Assert.AreNotEqual(Session(),Session());
        }
        [Test] public void CountingUpNetworkSeedsStillMixesVariationsAndClientsAgree()
        {
            cfg.multiplayer=true; Start(cfg);
            shot.clips=Enumerable.Range(0,4).Select(i=>Tone("take "+i,.5f)).ToArray();
            shot.weights=new float[]{1,1,1,1};
            var catalog=Keep(ScriptableObject.CreateInstance<SoundCatalog>());
            catalog.entries=new[]{new SoundCatalog.Entry{id=1,sound=shot}};
            string Client()
            {
                SoundSmithAudio.Initialize(cfg,new VoiceBudget(12,2,2,1));
                var picks="";
                for(uint seed=1;seed<=400;seed++)
                {
                    var h=SoundSmithAudio.PlayEvent(catalog,new SoundEvent{soundId=1,eventId=seed,seed=seed},0);
                    picks+=h.Source.clip.name.Last(); h.Stop();
                }
                return picks;
            }
            string one=Client(), two=Client();
            Assert.AreEqual(one,two);
            for(char take='0';take<'4';take++) Assert.That(one.Count(c=>c==take),Is.InRange(70,130));
        }
        [Test] public void QuittingNeverCreatesANewPool()
        {
            const System.Reflection.BindingFlags hidden=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
            SoundSmithAudio.Shutdown();
            typeof(SoundSmithAudio).GetMethod("Quit",hidden).Invoke(null,null);
            try
            {
                Assert.IsFalse(SoundSmithAudio.Play(shot).IsValid);
                SoundSmithAudio.SetVolume(AudioBus.Master,1);
                Assert.IsFalse(SoundSmithAudio.Initialized);
            }
            finally { typeof(SoundSmithAudio).GetMethod("Reset",hidden).Invoke(null,null); }
            Assert.IsTrue(SoundSmithAudio.Play(shot).IsValid);
        }
        [UnityTest] public IEnumerator MusicKeepsPlayingUntilToldOtherwise()
        {
            Ear(Vector3.zero); Start(cfg);
            var other=Make("other",clip,true);
            var theme=SoundSmithAudio.PlayMusic(loop,0);
            yield return Wait(.2f);
            Assert.AreEqual(theme,SoundSmithAudio.PlayMusic(loop,0));
            Assert.AreEqual(1,SoundSmithAudio.Active);
            Assert.IsTrue(SoundSmithAudio.IsPlaying(loop)); Assert.IsFalse(SoundSmithAudio.IsPlaying(other));
            Assert.AreNotEqual(theme,SoundSmithAudio.PlayMusic(loop,0,restart:true));
            SoundSmithAudio.PlayMusic(other,.2f);
            Assert.IsFalse(SoundSmithAudio.IsPlaying(loop),"A track that fades out no longer counts.");
            yield return Wait(.35f);
            Assert.AreEqual(1,SoundSmithAudio.Active);
            SoundSmithAudio.StopMusic(.1f);
            yield return Wait(.25f);
            Assert.AreEqual(0,SoundSmithAudio.Active); Healthy();
        }
        [UnityTest] public IEnumerator PauseMenuSilencesTheGameButNotTheInterface()
        {
            Ear(Vector3.zero); Start(cfg);
            var click=Make("click",clip,false); click.bus=AudioBus.UI;
            var engine=SoundSmithAudio.Play(loop); var hit=SoundSmithAudio.Play(shot);
            yield return Wait(.2f);
            SoundSmithAudio.PauseBus(AudioBus.Gameplay);
            Assert.IsTrue(SoundSmithAudio.IsBusPaused(AudioBus.Gameplay));
            yield return null;
            float held=hit.Source.time;
            var press=SoundSmithAudio.Play(click);
            Assert.IsFalse(SoundSmithAudio.Play(shot).IsValid);
            var queued=SoundSmithAudio.Play(loop);
            Assert.IsTrue(queued.IsValid);
            yield return Wait(1.2f);
            Assert.AreEqual(held,hit.Source.time,.001f);
            Assert.IsFalse(engine.Source.isPlaying || queued.Source.isPlaying);
            Assert.IsFalse(press.IsValid,"The click should have played to its end.");
            engine.Pause();
            SoundSmithAudio.PauseBus(AudioBus.Gameplay,false);
            yield return Wait(.2f);
            Assert.Greater(hit.Source.time,held); Assert.IsTrue(queued.Source.isPlaying);
            Assert.IsFalse(engine.Source.isPlaying,"A sound paused by its own handle stays paused.");
            SoundSmithAudio.StopBus(AudioBus.Gameplay);
            Assert.AreEqual(0,SoundSmithAudio.Active); Healthy();
        }
        [UnityTest] public IEnumerator PausedScheduleKeepsItsRemainingDelay()
        {
            Ear(Vector3.zero); Start(cfg);
            var later=SoundSmithAudio.PlayDelayed(shot,.4);
            yield return Wait(.1f);
            later.Pause();
            yield return Wait(.6f);
            later.Pause(false);
            yield return Wait(.1f);
            Assert.Zero(later.Source.timeSamples,"It must not start early.");
            yield return Wait(.5f);
            Assert.Greater(later.Source.timeSamples,0);
        }
        [Test] public void MistakesAreExplainedOnce()
        {
            Start(cfg);
            var empty=Make("Empty Sound",null,false); empty.clips=new AudioClip[0];
            LogAssert.Expect(LogType.Warning,new Regex("Empty Sound has no recordings"));
            for(int i=0;i<3;i++) SoundSmithAudio.Play(empty);
            LogAssert.Expect(LogType.Warning,new Regex("without a Sound"));
            Emit(null,Vector3.zero);
            LogAssert.NoUnexpectedReceived();
            cfg.warnings=false; PlaybackWarnings.Clear();
            SoundSmithAudio.Play(empty); SoundSmithAudio.Play(null);
            LogAssert.NoUnexpectedReceived();
        }
        [Test] public void PlatformsWithoutLiveEffectsPlayDry()
        {
            LiveFilter.Supported=false; cfg.dryFallback=false; Start(cfg,12,4);
            shot.processing=Processing.Live; shot.tone.mix=.5f;
            LogAssert.Expect(LogType.Warning,new Regex("Live effects"));
            Assert.IsTrue(SoundSmithAudio.Play(shot).IsValid);
            Assert.AreEqual(0,SoundSmithAudio.LiveEffects); Assert.AreEqual(0,SoundSmithAudio.Capacity.effects);
        }
#pragma warning disable 618
        [Test] public void OldNameStillWorks()
        {
            Audio.Initialize(cfg,new VoiceBudget(6,2,1,1));
            var h=Audio.Play(shot);
            Assert.IsTrue(h.IsValid); Assert.AreEqual(1,Audio.Active); Assert.AreEqual(1,SoundSmithAudio.Active);
            Audio.Shutdown(); Assert.IsFalse(SoundSmithAudio.Initialized);
        }
#pragma warning restore 618
    }
}
