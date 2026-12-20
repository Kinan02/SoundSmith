using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kinan.AudioKit.Tests
{
    public class PlaybackTests
    {
        AudioCue cue;
        AudioKitSettings cfg;
        AudioClip clip;
        [SetUp] public void Init()
        {
            cfg=ScriptableObject.CreateInstance<AudioKitSettings>();
            clip=AudioClip.Create("tone",16000,1,16000,false);
            cue=ScriptableObject.CreateInstance<AudioCue>();
            cue.clips=new[]{clip};cue.maxInstances=64;
            Audio.Initialize(cfg,new VoiceBudget(6,2,1,1));
        }
        [TearDown] public void End()
        {
            Audio.Shutdown();
            Object.Destroy(cue); Object.Destroy(clip); Object.Destroy(cfg);
        }
        [Test] public void BoundsAndHandles()
        {
            var old=Audio.Play(cue);
            for(int i=0;i<500;i++) Audio.Play(cue);
            Assert.AreEqual(3,Audio.Active);
            Assert.AreEqual(498,Audio.Stolen);
            Assert.IsFalse(old.IsValid);
            old.Stop(); Assert.AreEqual(3,Audio.Active);
            cue.bus=AudioBus.UI;
            Assert.IsTrue(Audio.Play(cue).IsValid);
            Audio.PlayMusic(cue); Audio.PlayMusic(cue);
            Assert.AreEqual(6,Audio.Active);
            Audio.StopAll(); Assert.AreEqual(0,Audio.Active);
        }
        [Test] public void RejectsSilentOrIncompleteRequests()
        {
            Assert.IsFalse(Audio.Play(null).IsValid);
            cue.clips=new AudioClip[0]; Assert.IsFalse(Audio.Play(cue).IsValid);
        }
        [Test] public void LiveLimitAndDryFallback()
        {
            cue.processing=Processing.Live;
            Audio.Play(cue); Audio.Play(cue);
            Assert.AreEqual(2,Audio.Active); Assert.AreEqual(1,Audio.LiveEffects);
            cfg.dryFallback=false; cfg.steal=false; Assert.IsFalse(Audio.Play(cue).IsValid);
        }
        [Test] public void CooldownAndCap()
        {
            cue.cooldown=5; Assert.IsTrue(Audio.Play(cue).IsValid);
            Assert.IsFalse(Audio.Play(cue).IsValid);
            cue.cooldown=0; cue.maxInstances=1; Assert.IsFalse(Audio.Play(cue).IsValid);
            Assert.AreEqual(2,Audio.Throttled);
        }
        [Test] public void NetworkOptInAndDuplicatePrevention()
        {
            var catalog=ScriptableObject.CreateInstance<SoundCatalog>();
            catalog.entries=new[]{new SoundCatalog.Entry{id=7,cue=cue}};
            var e=new SoundEvent{seed=123,eventId=9,soundId=7,startTime=4};
            Assert.IsFalse(Audio.PlayEvent(catalog,e,4).IsValid);
            cfg.multiplayer=true;Audio.Initialize(cfg);
            Assert.IsTrue(Audio.PlayEvent(catalog,e,4).IsValid);
            Assert.IsFalse(Audio.PlayEvent(catalog,e,4).IsValid);
            e.eventId++; Assert.IsFalse(Audio.PlayEvent(catalog,e,8).IsValid);
            cue.loop=true;e.eventId++; Assert.IsTrue(Audio.PlayEvent(catalog,e,8).IsValid);
            Object.Destroy(catalog);
        }
        [UnityTest] public IEnumerator SchedulingAndLifetime()
        {
            var handle=Audio.PlayDelayed(cue,2);
            yield return null;
            Assert.IsTrue(handle.IsValid);
            var t=new GameObject("follow");
            Audio.SetListener(t.transform);
            Assert.IsFalse(Audio.PlayAt(cue,Vector3.one*99).IsValid);
            var follow=Audio.PlayFollowing(cue,t.transform);
            Object.Destroy(t); yield return null; yield return null;
            Assert.IsFalse(follow.IsValid);
            Audio.Initialize(cfg); Assert.IsFalse(handle.IsValid);
        }
        [Test] public void WarmingAndPlaybackBenchmark()
        {
            for(int i=0;i<100;i++) Audio.Play(cue).Stop();
            var timer=new System.Diagnostics.Stopwatch();
            long start=System.GC.GetAllocatedBytesForCurrentThread();
            timer.Start();
            for(int i=0;i<10000;i++) Audio.Play(cue).Stop();
            timer.Stop();
            long alloc=System.GC.GetAllocatedBytesForCurrentThread()-start;
            Debug.Log($"AudioKit benchmark 10000 Play/Stop in {timer.Elapsed.TotalMilliseconds:F3} ms, {alloc} bytes on calling thread, {SystemInfo.processorType}, {Application.unityVersion}");
            Assert.AreEqual(0,Audio.Active);
        }
    }
}
