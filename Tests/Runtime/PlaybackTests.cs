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
            Audio.Initialize(cfg,new VoiceBudget(6,2,1,1));
        }
        [TearDown] public void End()
        {
            Audio.Shutdown();
            Object.Destroy(sound); Object.Destroy(clip); Object.Destroy(cfg);
        }
        [Test] public void BoundsAndHandles()
        {
            var old=Audio.Play(sound);
            for(int i=0;i<500;i++) Audio.Play(sound);
            Assert.AreEqual(3,Audio.Active);
            Assert.AreEqual(498,Audio.Stolen);
            Assert.IsFalse(old.IsValid);
            old.Stop(); Assert.AreEqual(3,Audio.Active);
            sound.bus=AudioBus.UI;
            Assert.IsTrue(Audio.Play(sound).IsValid);
            Audio.PlayMusic(sound); Audio.PlayMusic(sound);
            Assert.AreEqual(6,Audio.Active);
            Audio.StopAll(); Assert.AreEqual(0,Audio.Active);
        }
        [Test] public void RejectsSilentOrIncompleteRequests()
        {
            Assert.IsFalse(Audio.Play(null).IsValid);
            sound.clips=new AudioClip[0]; Assert.IsFalse(Audio.Play(sound).IsValid);
        }
        [Test] public void LiveLimitAndDryFallback()
        {
            sound.processing=Processing.Live;
            Audio.Play(sound); Audio.Play(sound);
            Assert.AreEqual(2,Audio.Active); Assert.AreEqual(1,Audio.LiveEffects);
            cfg.dryFallback=false; cfg.steal=false; Assert.IsFalse(Audio.Play(sound).IsValid);
        }
        [Test] public void CooldownAndCap()
        {
            sound.cooldown=5; Assert.IsTrue(Audio.Play(sound).IsValid);
            Assert.IsFalse(Audio.Play(sound).IsValid);
            sound.cooldown=0; sound.maxInstances=1; Assert.IsFalse(Audio.Play(sound).IsValid);
            Assert.AreEqual(2,Audio.Throttled);
        }
        [Test] public void NetworkOptInAndDuplicatePrevention()
        {
            var catalog=ScriptableObject.CreateInstance<SoundCatalog>();
            catalog.entries=new[]{new SoundCatalog.Entry{id=7,sound=sound}};
            var e=new SoundEvent{seed=123,eventId=9,soundId=7,startTime=4};
            Assert.IsFalse(Audio.PlayEvent(catalog,e,4).IsValid);
            cfg.multiplayer=true;Audio.Initialize(cfg);
            Assert.IsTrue(Audio.PlayEvent(catalog,e,4).IsValid);
            Assert.IsFalse(Audio.PlayEvent(catalog,e,4).IsValid);
            e.eventId++; Assert.IsFalse(Audio.PlayEvent(catalog,e,8).IsValid);
            sound.loop=true;e.eventId++; Assert.IsTrue(Audio.PlayEvent(catalog,e,8).IsValid);
            Object.Destroy(catalog);
        }
        [UnityTest] public IEnumerator SchedulingAndLifetime()
        {
            var handle=Audio.PlayDelayed(sound,2);
            yield return null;
            Assert.IsTrue(handle.IsValid);
            var t=new GameObject("follow");
            Audio.SetListener(t.transform);
            Assert.IsFalse(Audio.PlayAt(sound,Vector3.one*99).IsValid);
            var follow=Audio.PlayFollowing(sound,t.transform);
            Object.Destroy(t); yield return null; yield return null;
            Assert.IsFalse(follow.IsValid);
            Audio.Initialize(cfg); Assert.IsFalse(handle.IsValid);
        }
        [Test] public void SavedStartAndMusicLoopDoNotLeakBetweenRequests()
        {
            sound.startSeconds=.4f;
            var handle=Audio.PlayMusic(sound,0);
            Assert.IsTrue(handle.IsValid);
            var voice=System.Array.Find(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None),a=>a.clip==clip);
            Assert.IsNotNull(voice);
            Assert.IsFalse(voice.loop);
            Assert.That(voice.time,Is.InRange(.39f,.55f));
            handle.Stop();
            sound.startSeconds=0; sound.loop=true;
            Assert.IsTrue(Audio.PlayMusic(sound,0).IsValid);
            Assert.IsTrue(voice.loop);
            Assert.Less(voice.time,.15f);
        }
        [Test] public void LateMultiplayerStartAccountsForSavedStartAndPitch()
        {
            var catalog=ScriptableObject.CreateInstance<SoundCatalog>();
            try
            {
                cfg.multiplayer=true; Audio.Initialize(cfg);
                sound.startSeconds=.5f; sound.pitch=2;
                catalog.entries=new[]{new SoundCatalog.Entry{id=7,sound=sound}};
                var message=new SoundEvent{seed=5,eventId=1,soundId=7,startTime=4};
                Assert.IsFalse(Audio.PlayEvent(catalog,message,4.3).IsValid);
                sound.loop=true; message.eventId++;
                Assert.IsTrue(Audio.PlayEvent(catalog,message,4.3).IsValid);
                var voice=System.Array.Find(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None),a=>a.clip==clip);
                Assert.That(voice.time,Is.InRange(.09f,.25f));
            }
            finally { Object.Destroy(catalog); }
        }
        [Test] public void WarmingAndPlaybackBenchmark()
        {
            for(int i=0;i<100;i++) Audio.Play(sound).Stop();
            var timer=new System.Diagnostics.Stopwatch();
            long start=System.GC.GetAllocatedBytesForCurrentThread();
            timer.Start();
            for(int i=0;i<10000;i++) Audio.Play(sound).Stop();
            timer.Stop();
            long alloc=System.GC.GetAllocatedBytesForCurrentThread()-start;
            Debug.Log($"SoundSmith benchmark 10000 Play/Stop in {timer.Elapsed.TotalMilliseconds:F3} ms, {alloc} bytes on calling thread, {SystemInfo.processorType}, {Application.unityVersion}");
            Assert.AreEqual(0,Audio.Active);
        }
    }
}
