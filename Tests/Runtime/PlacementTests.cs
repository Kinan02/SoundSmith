using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kinan.SoundSmith.Tests
{
    /// <summary>Emitters on GameObjects: 3D or 2D, shared or own voices, what starts them, and cut recordings.</summary>
    [PrebuildSetup(typeof(TestRecordings)),PostBuildCleanup(typeof(TestRecordings))]
    public sealed class PlacementTests
    {
        // Measures what really reaches the speakers.
        sealed class Recorder : MonoBehaviour
        {
            internal volatile int first=-1,last=-1,position;
            internal volatile bool on;
            void OnAudioFilterRead(float[] data,int channels)
            {
                if(!on) return;
                for(int i=0;i<data.Length;i+=channels)
                    if(Mathf.Abs(data[i])>.0004f) { if(first<0) first=position+i/channels; last=position+i/channels; }
                position+=data.Length/channels;
            }
        }
        readonly List<Object> made=new List<Object>();
        SoundSmithSettings cfg;
        T Keep<T>(T item) where T:Object { made.Add(item); return item; }
        Sound Make(string clip,bool loop=false)
        {
            var s=Keep(ScriptableObject.CreateInstance<Sound>());
            s.name=clip; s.clips=new[]{TestRecordings.Load(clip)}; s.loop=loop; s.volume=1; s.maxInstances=64; s.farDistance=20;
            return s;
        }
        GameObject Ear(Vector3 at) { var g=Keep(new GameObject("ear")); g.transform.position=at; g.AddComponent<AudioListener>(); return g; }
        AudioEmitter Emit(Sound sound,Vector3 at,System.Action<AudioEmitter> setup=null)
        {
            var g=Keep(new GameObject("emitter")); g.SetActive(false); g.transform.position=at;
            var e=g.AddComponent<AudioEmitter>(); e.sound=sound; setup?.Invoke(e);
            g.SetActive(true);
            return e;
        }
        static WaitForSecondsRealtime Wait(float seconds) => new WaitForSecondsRealtime(seconds);
        static void Healthy() => Assert.IsNull(SoundSmithAudio.Pool.Inconsistency());
        [SetUp] public void Init()
        {
            cfg=Keep(ScriptableObject.CreateInstance<SoundSmithSettings>());
            SoundSmithAudio.Initialize(cfg,new VoiceBudget(8,2,2,1));
        }
        [TearDown] public void End()
        {
            SoundSmithAudio.Shutdown();
            foreach(var item in made) if(item) Object.DestroyImmediate(item);
            made.Clear();
        }

        [Test] public void SoundDecidesBetween3DAnd2DAndEmittersCanOverride()
        {
            Ear(Vector3.zero); SoundSmithAudio.SetListener(null);
            var far=Vector3.right*500; var s=Make("second",true);
            Assert.IsTrue(Emit(s,far).Handle.IsWaiting,"3D and out of range");
            s.playAs=PlayAs.TwoD;
            Assert.AreEqual(0,Emit(s,far).Handle.Source.spatialBlend);
            Assert.AreEqual(0,SoundSmithAudio.PlayAt(s,far).Source.spatialBlend,"A 2D Sound stays 2D at a position.");
            Assert.AreEqual(1,Emit(s,Vector3.one,e=>e.playAs=EmitterPlayAs.ThreeD).Handle.Source.spatialBlend);
            s.playAs=PlayAs.ThreeD;
            Assert.AreEqual(0,Emit(s,far,e=>e.playAs=EmitterPlayAs.TwoD).Handle.Source.spatialBlend);
            Assert.AreEqual(0,Emit(s,far,e=>e.spatial=false).Handle.Source.spatialBlend,"0.3 scenes keep their choice.");
            Assert.IsFalse(Emit(s,Vector3.zero,e=>e.playOnEnable=false).IsPlaying,"0.3 scenes keep their choice.");
            Assert.IsFalse(Emit(s,Vector3.zero,e=>e.playWhen=PlayWhen.Called).IsPlaying);
            Healthy();
        }
        [UnityTest] public IEnumerator EmittersPickUpAgainWhenTheGameInitializesLate()
        {
            Ear(Vector3.zero);
            var fire=Emit(Make("torch",true),Vector3.one); var car=Emit(Make("motor",true),Vector3.one,e=>e.voice=EmitterVoice.Own);
            var stopped=Emit(Make("wind",true),Vector3.one); stopped.Stop();
            SoundSmithAudio.Initialize(cfg,new VoiceBudget(12,2,2,1));
            yield return Wait(.1f);
            Assert.IsTrue(fire.Handle.Source.isPlaying); Assert.IsTrue(car.source.isPlaying);
            Assert.IsFalse(stopped.IsPlaying,"It was already stopped."); Assert.AreEqual(1,SoundSmithAudio.Active);
            Healthy();
        }
        [UnityTest] public IEnumerator OwnVoiceStaysOnItsObjectAndIsNeverCutOff()
        {
            var ear=Ear(Vector3.zero); SoundSmithAudio.SetListener(null);
            var engine=Make("motor",true); var gun=Make("gun");
            var car=Emit(engine,Vector3.one,e=>e.voice=EmitterVoice.Own);
            Assert.IsNotNull(car.source); Assert.AreSame(car.gameObject,car.source.gameObject);
            Assert.AreEqual(1,SoundSmithAudio.OwnVoices); Assert.AreEqual(0,SoundSmithAudio.Active);
            for(int i=0;i<60;i++) SoundSmithAudio.Play(gun);
            yield return Wait(.1f);
            Assert.IsTrue(car.source.isPlaying); Assert.AreEqual(Vector3.one,car.transform.position);
            car.SetPitch(1.7f); car.SetVolume(.5f);
            Assert.AreEqual(1.7f,car.source.pitch,.001f); Assert.AreEqual(.5f,car.source.volume,.01f);
            SoundSmithAudio.SetVolume(AudioBus.Gameplay,.5f); Assert.AreEqual(.25f,car.source.volume,.01f);
            SoundSmithAudio.PauseBus(AudioBus.Gameplay); Assert.IsFalse(car.source.isPlaying);
            SoundSmithAudio.PauseBus(AudioBus.Gameplay,false); yield return null; Assert.IsTrue(car.source.isPlaying);
            ear.transform.position=Vector3.right*900;
            yield return Wait(.3f);
            Assert.IsTrue(car.IsPlaying && !car.Handle.IsWaiting,"Own voices do not wait.");
            AudioSettings.Reset(AudioSettings.GetConfiguration());
            yield return Wait(.2f);
            Assert.IsTrue(car.source.isPlaying);
            Healthy();
            for(int i=0;i<3;i++)
            {
                car.gameObject.SetActive(false); Assert.AreEqual(0,SoundSmithAudio.OwnVoices);
                car.gameObject.SetActive(true); yield return Wait(.1f);
                Assert.IsTrue(car.source.isPlaying,"It has to start again with its object.");
            }
            car.fadeOut=.3f; car.enabled=false;
            yield return Wait(.15f); Assert.AreEqual(1,SoundSmithAudio.OwnVoices,"The component was disabled, so it fades.");
            yield return Wait(.3f); Assert.AreEqual(0,SoundSmithAudio.OwnVoices);
            car.enabled=true; Object.Destroy(car.gameObject);
            yield return Wait(.1f);
            Assert.AreEqual(0,SoundSmithAudio.OwnVoices); Healthy();
        }
        [UnityTest] public IEnumerator OwnVoiceKeepsAHandDrawnRolloffAndRunsLiveEffects()
        {
            Ear(Vector3.zero);
            var s=Make("second"); s.processing=Processing.Live; s.tone.mix=.5f; s.tone.decay=.5f;
            var e=Emit(s,Vector3.one,x=>{
                x.voice=EmitterVoice.Own; x.playWhen=PlayWhen.Called;
                x.source=x.gameObject.AddComponent<AudioSource>();
                x.source.rolloffMode=AudioRolloffMode.Custom; x.source.maxDistance=77;
            });
            e.Play();
            Assert.AreEqual(77,e.source.maxDistance); Assert.AreEqual(AudioRolloffMode.Custom,e.source.rolloffMode);
            Assert.IsNotNull(e.GetComponent<LiveFilter>()); Assert.AreEqual(0,SoundSmithAudio.LiveEffects,"Live slots belong to the pool.");
            yield return Wait(1.3f);
            Assert.IsTrue(e.IsPlaying,"The room should ring out.");
            yield return Wait(.8f);
            Assert.IsFalse(e.IsPlaying); Healthy();
            e.Play(); var first=e.Handle; e.Play();
            Assert.IsFalse(first.IsValid,"One source, one sound."); Assert.IsTrue(e.IsPlaying);
        }

        [UnityTest] public IEnumerator CutPlaysExactlyTheSelectedPart([Values(1f,1.6f)] float pitch,[Values(0,60)] int slowFrame)
        {
            var recorder=Ear(Vector3.zero).AddComponent<Recorder>();
            var s=Make("second"); s.startSeconds=.2f; s.endSeconds=.7f; s.pitch=pitch;
            yield return Wait(.2f);
            recorder.on=true;
            var h=SoundSmithAudio.Play(s);
            Assert.AreEqual(.2f,h.Source.time,.05f);
            float until=Time.realtimeSinceStartup+1.1f;
            while(Time.realtimeSinceStartup<until) { if(slowFrame>0) System.Threading.Thread.Sleep(slowFrame); yield return null; }
            Assert.IsFalse(h.IsValid);
            float heard=(recorder.last-recorder.first)/(float)AudioSettings.outputSampleRate;
            Assert.AreEqual(.5f/pitch,heard,slowFrame>0?.045f:.03f,"Heard length");
            // The planned end must not stick to the voice and shorten the next sound.
            for(int i=0;i<8;i++)
            {
                var whole=SoundSmithAudio.Play(Make("second"));
                yield return Wait(.02f);
                Assert.IsTrue(whole.IsValid);
            }
            yield return Wait(.75f);
            Assert.AreEqual(4,SoundSmithAudio.Active,"Uncut sounds have to play to their end.");
            Healthy();
        }
        [UnityTest] public IEnumerator CutSurvivesPauseSpeedChangesAndRingsOut()
        {
            Ear(Vector3.zero);
            var s=Make("second"); s.startSeconds=.1f; s.endSeconds=.5f;
            var h=SoundSmithAudio.Play(s);
            yield return Wait(.32f);
            h.Pause();
            yield return Wait(.5f);
            Assert.IsTrue(h.IsValid); float held=h.Source.time; Assert.Less(held,.5f);
            h.Pause(false); h.SetPitch(.2f);
            yield return Wait(.15f);
            Assert.IsTrue(h.IsValid,"Slowed down, so it takes longer to reach the end.");
            Assert.Greater(h.Source.time,held);
            yield return Wait(.9f);
            Assert.IsFalse(h.IsValid);
            s.processing=Processing.Live; s.tone.mix=.5f; s.tone.decay=.6f;
            h=SoundSmithAudio.Play(s);
            yield return Wait(.7f);
            Assert.IsTrue(h.IsValid,"The room rings after the cut."); Assert.Greater(h.Source.volume,.9f);
            yield return Wait(.9f);
            Assert.IsFalse(h.IsValid);
            s.endSeconds=.05f;
            LogAssert.Expect(LogType.Warning,new System.Text.RegularExpressions.Regex("starts after its end"));
            Assert.IsFalse(SoundSmithAudio.Play(s).IsValid);
        }
#if SOUNDSMITH_PHYSICS
        [UnityTest] public IEnumerator TriggersAndCollisionsStartTheSound()
        {
            Ear(Vector3.zero);
            var s=Make("motor",true);
            AudioEmitter Zone(Vector3 at,PlayWhen when,string tag) => Emit(s,at,e=>{
                e.playWhen=when; e.onlyTag=tag; e.stopOnExit=true;
                e.gameObject.AddComponent<BoxCollider>().isTrigger=when==PlayWhen.Trigger;
            });
            GameObject Body(Vector3 at,string tag)
            {
                var g=Keep(new GameObject("body")); g.tag=tag; g.transform.position=at;
                g.AddComponent<SphereCollider>().radius=.4f; var b=g.AddComponent<Rigidbody>(); b.useGravity=false;
                return g;
            }
            var anyone=Zone(Vector3.zero,PlayWhen.Trigger,""); var playerOnly=Zone(Vector3.right*5,PlayWhen.Trigger,"Player");
            var wall=Zone(Vector3.right*10,PlayWhen.Collision,"");
            Assert.IsFalse(anyone.IsPlaying || playerOnly.IsPlaying || wall.IsPlaying);
            var visitor=Body(Vector3.zero,"Untagged"); Body(Vector3.right*5,"Untagged");
            var ball=Body(Vector3.right*10+Vector3.up*2,"Untagged"); ball.GetComponent<Rigidbody>().linearVelocity=Vector3.down*12;
            yield return Wait(.4f);
            Assert.IsTrue(anyone.IsPlaying); Assert.IsFalse(playerOnly.IsPlaying,"Wrong tag"); Assert.IsTrue(wall.IsPlaying || wall.Handle.IsValid || ball.transform.position.y>.8f);
            Body(Vector3.right*5,"Player"); visitor.GetComponent<Rigidbody>().position=Vector3.up*50;
            yield return Wait(.3f);
            Assert.IsTrue(playerOnly.IsPlaying); Assert.IsFalse(anyone.IsPlaying,"It left, so the loop stops.");
            Healthy();
        }
#endif
    }
}
