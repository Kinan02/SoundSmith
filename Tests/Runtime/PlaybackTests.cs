using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kinan.SoundSmith.Tests
{
    public class PlaybackTests
    {
        Sound sound;
        SoundSmithSettings cfg;
        AudioClip clip;
        [SetUp] public void Init()
        {
            cfg=ScriptableObject.CreateInstance<SoundSmithSettings>();
            clip=AudioClip.Create("tone",16000,1,16000,false);
            sound=ScriptableObject.CreateInstance<Sound>();
            sound.clips=new[]{clip};sound.maxInstances=64;
            SoundSmithAudio.Initialize(cfg,new VoiceBudget(6,2,1,1));
        }
        [TearDown] public void End()
        {
            SoundSmithAudio.Shutdown();
            Object.Destroy(sound); Object.Destroy(clip); Object.Destroy(cfg);
        }
        [Test] public void BoundsAndHandles()
        {
            var old=SoundSmithAudio.Play(sound);
            for(int i=0;i<500;i++) SoundSmithAudio.Play(sound);
            Assert.AreEqual(3,SoundSmithAudio.Active);
            Assert.AreEqual(498,SoundSmithAudio.Stolen);
            Assert.IsFalse(old.IsValid);
            old.Stop(); Assert.AreEqual(3,SoundSmithAudio.Active);
            sound.bus=AudioBus.UI;
            Assert.IsTrue(SoundSmithAudio.Play(sound).IsValid);
            SoundSmithAudio.PlayMusic(sound); SoundSmithAudio.PlayMusic(sound,restart:true);
            Assert.AreEqual(6,SoundSmithAudio.Active);
            SoundSmithAudio.StopAll(); Assert.AreEqual(0,SoundSmithAudio.Active);
        }
        [Test] public void RejectsSilentOrIncompleteRequests()
        {
            Assert.IsFalse(SoundSmithAudio.Play(null).IsValid);
            sound.clips=new AudioClip[0]; Assert.IsFalse(SoundSmithAudio.Play(sound).IsValid);
        }
        [Test] public void LiveLimitAndDryFallback()
        {
            sound.processing=Processing.Live;
            SoundSmithAudio.Play(sound); SoundSmithAudio.Play(sound);
            Assert.AreEqual(2,SoundSmithAudio.Active); Assert.AreEqual(1,SoundSmithAudio.LiveEffects);
            cfg.dryFallback=false; cfg.steal=false; Assert.IsFalse(SoundSmithAudio.Play(sound).IsValid);
        }
        [Test] public void CooldownAndCap()
        {
            sound.cooldown=5; Assert.IsTrue(SoundSmithAudio.Play(sound).IsValid);
            Assert.IsFalse(SoundSmithAudio.Play(sound).IsValid);
            sound.cooldown=0; sound.maxInstances=1; Assert.IsFalse(SoundSmithAudio.Play(sound).IsValid);
            Assert.AreEqual(2,SoundSmithAudio.Throttled);
        }
        [Test] public void NetworkOptInAndDuplicatePrevention()
        {
            var catalog=ScriptableObject.CreateInstance<SoundCatalog>();
            catalog.entries=new[]{new SoundCatalog.Entry{id=7,sound=sound}};
            var e=new SoundEvent{seed=123,eventId=9,soundId=7,startTime=4};
            Assert.IsFalse(SoundSmithAudio.PlayEvent(catalog,e,4).IsValid);
            cfg.multiplayer=true;SoundSmithAudio.Initialize(cfg);
            Assert.IsTrue(SoundSmithAudio.PlayEvent(catalog,e,4).IsValid);
            Assert.IsFalse(SoundSmithAudio.PlayEvent(catalog,e,4).IsValid);
            e.eventId++; Assert.IsFalse(SoundSmithAudio.PlayEvent(catalog,e,8).IsValid);
            sound.loop=true;e.eventId++; Assert.IsTrue(SoundSmithAudio.PlayEvent(catalog,e,8).IsValid);
            Object.Destroy(catalog);
        }
        [UnityTest] public IEnumerator SchedulingAndLifetime()
        {
            var handle=SoundSmithAudio.PlayDelayed(sound,2);
            yield return null;
            Assert.IsTrue(handle.IsValid);
            var t=new GameObject("follow");
            SoundSmithAudio.SetListener(t.transform);
            Assert.IsFalse(SoundSmithAudio.PlayAt(sound,Vector3.one*99).IsValid);
            var follow=SoundSmithAudio.PlayFollowing(sound,t.transform);
            Object.Destroy(t); yield return null; yield return null;
            Assert.IsFalse(follow.IsValid);
            SoundSmithAudio.Initialize(cfg); Assert.IsFalse(handle.IsValid);
        }
        [Test] public void SavedStartAndMusicLoopDoNotLeakBetweenRequests()
        {
            sound.startSeconds=.4f;
            var handle=SoundSmithAudio.PlayMusic(sound,0);
            Assert.IsTrue(handle.IsValid);
            var voice=System.Array.Find(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None),a=>a.clip==clip);
            Assert.IsNotNull(voice);
            Assert.IsFalse(voice.loop);
            Assert.That(voice.time,Is.InRange(.39f,.55f));
            handle.Stop();
            sound.startSeconds=0; sound.loop=true;
            Assert.IsTrue(SoundSmithAudio.PlayMusic(sound,0).IsValid);
            Assert.IsTrue(voice.loop);
            Assert.Less(voice.time,.15f);
        }
        [Test] public void LateMultiplayerStartAccountsForSavedStartAndPitch()
        {
            var catalog=ScriptableObject.CreateInstance<SoundCatalog>();
            try
            {
                cfg.multiplayer=true; SoundSmithAudio.Initialize(cfg);
                sound.startSeconds=.5f; sound.pitch=2;
                catalog.entries=new[]{new SoundCatalog.Entry{id=7,sound=sound}};
                var message=new SoundEvent{seed=5,eventId=1,soundId=7,startTime=4};
                Assert.IsFalse(SoundSmithAudio.PlayEvent(catalog,message,4.3).IsValid);
                sound.loop=true; message.eventId++;
                Assert.IsTrue(SoundSmithAudio.PlayEvent(catalog,message,4.3).IsValid);
                var voice=System.Array.Find(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None),a=>a.clip==clip);
                Assert.That(voice.time,Is.InRange(.09f,.25f));
            }
            finally { Object.Destroy(catalog); }
        }
        [TestCase(PitchPath.OneWay)]
        [TestCase(PitchPath.BackAndForth)]
        [TestCase(PitchPath.RandomGlide)]
        public void LateSeekIntegratesBoundedPitch(PitchPath path)
        {
            sound.pitchMovement=true; sound.pitchFrom=1.5f; sound.pitchTo=.5f;
            sound.pitchPath=path; sound.secondsPerMove=.125f;
            var motion=new PitchMotion(sound,15);
            var same=new PitchMotion(sound,15);
            double distance=0;
            for(int i=0;i<65000;i++)
            {
                float v=motion.At((i+.5)*.001);
                if(i%1000==0) Assert.AreEqual(same.At((i+.5)*.001),v);
                distance+=v*.001;
            }
            Assert.AreEqual(distance,motion.Travel(65),.001);
            Assert.AreEqual(1.5f,motion.At(0));
            if(path!=PitchPath.RandomGlide) Assert.AreEqual(.5f,motion.At(.125));
            if(path==PitchPath.OneWay) Assert.AreEqual(.5f,motion.At(.25));
            if(path==PitchPath.BackAndForth) Assert.AreEqual(1.5f,motion.At(.25));
        }
        [UnityTest] public IEnumerator PitchMovesPausesAndAllowsHandleOverride()
        {
            sound.pitchMovement=true; sound.pitchPath=PitchPath.OneWay;
            sound.pitchFrom=.5f; sound.pitchTo=1.5f; sound.secondsPerMove=.35f;
            sound.loop=true;
            var handle=SoundSmithAudio.Play(sound);
            var source=System.Array.Find(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None),s=>s.clip==clip);
            Assert.AreEqual(.5f,source.pitch,.01f);
            yield return new WaitForSecondsRealtime(.12f);
            Assert.Greater(source.pitch,.55f);
            handle.Pause(); float held=source.pitch;
            yield return new WaitForSecondsRealtime(.18f);
            Assert.AreEqual(held,source.pitch,.001);
            handle.Pause(false);
            yield return new WaitForSecondsRealtime(.45f);
            Assert.AreEqual(1.5f,source.pitch,.001);
            handle.SetPitch(.7f); yield return null;
            Assert.AreEqual(.7f,source.pitch,.001);
            Assert.AreEqual(1,SoundSmithAudio.Active); Assert.Zero(SoundSmithAudio.LiveEffects);
        }
        [Test] public void RepeatGuardSurvivesStoppedVoiceAndRespectsWeights()
        {
            var second=AudioClip.Create("take",16000,1,16000,false);
            try
            {
                sound.clips=new[]{clip,second};
                sound.avoidRepeats=true;
                AudioClip previous=null;
                for(int i=0;i<6;i++)
                {
                    var handle=SoundSmithAudio.Play(sound);
                    var voice=System.Array.Find(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None),s=>s.clip==clip || s.clip==second);
                    Assert.AreNotSame(previous,voice.clip);
                    previous=voice.clip;
                    handle.Stop();
                }
            }
            finally { Object.Destroy(second); }
        }
#if UNITY_EDITOR
        [Test] public void StressBurstLeavesTheGamePoolAndLogUntouched()
        {
            var handle=SoundSmithAudio.Play(sound);
            int revision=PlaybackLog.Revision;
            var type=System.Type.GetType("Kinan.SoundSmith.Editor.SoundSmithStudio, Kinan.SoundSmith.Editor",true);
            var method=type.GetMethod("Burst",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            var report=(string)method.Invoke(null,new object[]{sound,cfg,500});
            StringAssert.Contains("500 requests",report);
            Assert.AreEqual(1,SoundSmithAudio.Active);
            Assert.IsTrue(handle.IsValid);
            Assert.AreEqual(revision,PlaybackLog.Revision);
        }

        [Test] public void LogIsBoundedAndRecordsRejectionReason()
        {
            PlaybackLog.Clear();
            sound.cooldown=4; SoundSmithAudio.Play(sound);
            Assert.AreEqual("Playing",PlaybackLog.Latest(0).result);
            for(int i=0;i<140;i++) SoundSmithAudio.Play(sound);
            Assert.AreEqual(128,PlaybackLog.Count);
            Assert.AreEqual("Cooldown",PlaybackLog.Latest(0).result);
        }
#endif
        [Test] public void WarmingAndPlaybackBenchmark()
        {
            for(int i=0;i<100;i++) SoundSmithAudio.Play(sound).Stop();
            var timer=new System.Diagnostics.Stopwatch();
            long start=System.GC.GetAllocatedBytesForCurrentThread();
            timer.Start();
            for(int i=0;i<10000;i++) SoundSmithAudio.Play(sound).Stop();
            timer.Stop();
            long alloc=System.GC.GetAllocatedBytesForCurrentThread()-start;
            Debug.Log($"SoundSmith benchmark 10000 Play/Stop in {timer.Elapsed.TotalMilliseconds:F3} ms, {alloc} bytes on calling thread, {SystemInfo.processorType}, {Application.unityVersion}");
            Assert.AreEqual(0,SoundSmithAudio.Active);
            Assert.Zero(alloc);
        }
    }
}
