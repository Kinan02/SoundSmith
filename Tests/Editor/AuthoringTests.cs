using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor;
using System.Linq;
using System.Reflection;

namespace Kinan.AudioKit.Editor.Tests
{
    public class AuthoringTests
    {
        [TestCase(QualityTier.MobileLow,12,1)]
        [TestCase(QualityTier.MobileBalanced,24,4)]
        [TestCase(QualityTier.MobileHigh,32,6)]
        [TestCase(QualityTier.PCBalanced,48,8)]
        [TestCase(QualityTier.PCHigh,64,12)]
        public void Presets(QualityTier tier,int sources,int effects)
        {
            var b=VoiceBudget.Preset(tier);
            Assert.AreEqual(sources,b.sources); Assert.AreEqual(effects,b.effects);
            Assert.AreEqual(sources,b.music+b.ui+b.Gameplay);
        }
        [Test] public void CapAndReserve()
        {
            var b=new VoiceBudget(64,2,4,12).Limit(32,4);
            Assert.AreEqual(28,b.sources); Assert.AreEqual(22,b.Gameplay);
            Assert.AreEqual(0,b.Limit(4,5).sources);
            Assert.AreEqual(1,b.Limit(1).Gameplay);
        }
        [Test] public void FlatTonePassesUnmodified()
        {
            float[] x={.2f,.4f,-.5f,.5f};
            var p=new ToneProcessor(44100); p.Configure(Tone.Default);
            var expected=(float[])x.Clone(); p.Process(x,2); CollectionAssert.AreEqual(expected,x);
        }
        [Test] public void ReverbProducesTailAndResetClearsHistory()
        {
            var tone=Tone.Default; tone.mix=.7f; tone.bass=4;
            var p=new ToneProcessor(44100); p.Configure(tone);
            float[] data=new float[44100]; data[0]=1; p.Process(data,1);
            Assert.IsTrue(data.Skip(1800).Any(x=>Mathf.Abs(x)>.0001f));
            Assert.IsTrue(data.All(x=>float.IsFinite(x)&&Mathf.Abs(x)<=1));
            p.Configure(tone); var silence=new float[data.Length]; p.Process(silence,1);
            Assert.IsTrue(silence.All(x=>x==0));
        }
        [Test] public void BakeLengthsAndWav()
        {
            var clip=AudioClip.Create("test",1000,1,16000,false);
            try {
                var t=Tone.Default; t.mix=.4f;
                var loop=AudioRender.Render(clip,t,true);
                Assert.AreEqual(1000,loop.Length);
                Assert.Greater(AudioRender.Render(clip,t,false).Length,1000);
                Assert.AreEqual(2044,AudioRender.Wav(loop,1,16000).Length);
            } finally {Object.DestroyImmediate(clip);}
        }
        [Test] public void EvidenceRequiresCreditWhenRequested()
        {
            var r=new Rights.Record {owner="Artist",license="Original",proof="Notes",needsCredit=true};
            Assert.IsTrue(r.Missing); r.attribution="By Artist"; Assert.IsFalse(r.Missing);
        }
        [Test] public void OptionalPagesFollowSettings()
        {
            var w=ScriptableObject.CreateInstance<AudioStudio>();
            try {
                w.CreateGUI();
                var root=w.rootVisualElement;
                Assert.AreEqual(Rights.Enabled,root.Query<Button>().ToList().Any(b=>b.text=="Rights"));
                var cfg=(AudioKitSettings)typeof(AudioStudio).GetField("config",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(w);
                Assert.AreEqual(cfg.multiplayer,root.Query<Button>().ToList().Any(b=>b.text=="Multiplayer"));
                if(!Rights.Enabled) Assert.IsFalse(Rights.Online);
            } finally { Object.DestroyImmediate(w); }
        }
    }
}
