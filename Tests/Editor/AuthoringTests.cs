using NUnit.Framework;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor;
using System.Linq;
using System.Reflection;

namespace Kinan.SoundSmith.Editor.Tests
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
        static string TestPath(string extension) => "Assets/SoundSmithTest-"+System.Guid.NewGuid().ToString("N")+extension;

        static AudioClip ImportSound(string path,AudioClipLoadType mode,int channels)
        {
            var samples=new float[44100*channels];
            for(int i=0;i<samples.Length;i++) samples[i]=.4f*Mathf.Sin(.03f*(i/channels));
            File.WriteAllBytes(path,AudioRender.Wav(samples,channels,44100));
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);
            var options=importer.defaultSampleSettings;
            options.compressionFormat=AudioCompressionFormat.Vorbis;
            options.loadType=mode;
            importer.defaultSampleSettings=options;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static AudioClip RenderPreview(Sound sound,int index)
        {
            var source=Audition.Source(sound.clips[index]);
            int length=(int)(source.frames/sound.pitch);
            var buffer=new float[length*2];
            new PreviewStream(source,sound,false,0).Read(buffer);
            var result=AudioClip.Create("test",length,2,source.rate,false);
            result.SetData(buffer,0);
            return result;
        }

        [TestCase(AudioClipLoadType.Streaming,2)]
        [TestCase(AudioClipLoadType.CompressedInMemory,1)]
        [TestCase(AudioClipLoadType.DecompressOnLoad,2)]
        public void EditedPreviewKeepsOriginalImport(AudioClipLoadType mode,int channels)
        {
            string path=TestPath(".wav");
            var sound=ScriptableObject.CreateInstance<Sound>();
            var existing=Directory.GetFiles("Assets","SoundSmithPreview-*");
            AudioClip first=null,second=null;
            try
            {
                var clip=ImportSound(path,mode,channels);
                Assert.AreEqual(mode,clip.loadType);
                var meta=File.ReadAllBytes(path+".meta");
                sound.clips=new[]{clip}; sound.pitch=2; sound.volume=.5f;
                sound.processing=Processing.Live; sound.tone.bass=2;
                first=RenderPreview(sound,0);
                Assert.AreEqual(2,first.channels);
                Assert.AreEqual(.5f,first.length,.03f);
                var pcm=AudioRender.Read(first);
                Assert.IsTrue(pcm.Any(x=>Mathf.Abs(x)>.01f));
                sound.volume=0;
                second=RenderPreview(sound,0);
                Assert.IsTrue(AudioRender.Read(second).All(x=>x==0));
                CollectionAssert.AreEqual(meta,File.ReadAllBytes(path+".meta"));
                CollectionAssert.AreEquivalent(existing,Directory.GetFiles("Assets","SoundSmithPreview-*"));
                Assert.AreEqual(mode,clip.loadType);
            }
            finally
            {
                Audition.ClearCache();
                if(first) Object.DestroyImmediate(first);
                if(second) Object.DestroyImmediate(second);
                Object.DestroyImmediate(sound);
                AssetDatabase.DeleteAsset(path);
            }
        }

        [Test] public void MultichannelPreviewIsFoldedToStereo()
        {
            var clip=AudioClip.Create("quad",1024,4,44100,false);
            var pcm=new float[4096]; pcm[2]=.75f; pcm[3]=-.5f;
            clip.SetData(pcm,0);
            var sound=ScriptableObject.CreateInstance<Sound>();
            sound.clips=new[]{clip}; sound.volume=1;
            AudioClip preview=null;
            try
            {
                preview=RenderPreview(sound,0);
                Assert.AreEqual(2,preview.channels);
                var output=AudioRender.Read(preview);
                Assert.AreEqual(.375f,output[0],.001f);
                Assert.AreEqual(-.25f,output[1],.001f);
            }
            finally
            {
                if(preview) Object.DestroyImmediate(preview);
                Object.DestroyImmediate(sound); Object.DestroyImmediate(clip);
            }
        }

        [Test] public void TrashRemovesOnlyConfirmedSound()
        {
            var wav=TestPath(".wav"); var target=TestPath(".asset"); var keep=TestPath(".asset");
            try
            {
                var clip=ImportSound(wav,AudioClipLoadType.DecompressOnLoad,1);
                var sound=ScriptableObject.CreateInstance<Sound>();
                sound.clips=sound.baked=new[]{clip};
                AssetDatabase.CreateAsset(sound,target);
                var sibling=ScriptableObject.CreateInstance<Sound>();
                sibling.clips=new[]{clip};
                AssetDatabase.CreateAsset(sibling,keep);
                bool stopped=false;
                Assert.IsFalse(SoundSmithStudio.TrashSound(sound,_=>false,()=>stopped=true));
                Assert.IsTrue(File.Exists(target)); Assert.IsFalse(stopped);
                Assert.IsTrue(SoundSmithStudio.TrashSound(sound,path=>path==target,()=>stopped=true));
                Assert.IsTrue(stopped); Assert.IsFalse(File.Exists(target));
                Assert.IsTrue(File.Exists(wav)); Assert.IsTrue(File.Exists(keep));
                Assert.AreSame(clip,sibling.clips[0]);
            }
            finally
            {
                if(File.Exists(target)) AssetDatabase.DeleteAsset(target);
                if(File.Exists(keep)) AssetDatabase.DeleteAsset(keep);
                if(File.Exists(wav)) AssetDatabase.DeleteAsset(wav);
            }
        }

        [Test] public void DesignerKeepsBothPreviewButtonsVisible()
        {
            var w=ScriptableObject.CreateInstance<SoundSmithStudio>();
            var sound=ScriptableObject.CreateInstance<Sound>();
            try
            {
                w.CreateGUI();
                typeof(SoundSmithStudio).GetMethod("SelectSound",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,new object[]{sound});
                var root=w.rootVisualElement;
                Assert.AreEqual("A   Original",root.Q<Button>("preview-original").text);
                Assert.AreEqual("B   Edited",root.Q<Button>("preview-edited").text);
                Assert.IsTrue(root.Query<Button>().ToList().Any(b=>b.text=="Delete Sound"));
            }
            finally { Object.DestroyImmediate(w); Object.DestroyImmediate(sound); }
        }
        [Test] public void SeekAndLiveEditsKeepPositionAndUseTheRuntimeFilter()
        {
            const int rate=16000;
            var clip=AudioClip.Create("long",rate*120,2,rate,false);
            var sound=ScriptableObject.CreateInstance<Sound>();
            try
            {
                var block=new float[1024];
                for(int i=0;i<block.Length;i++) block[i]=.3f*Mathf.Sin(.05f*i);
                clip.SetData(block,105*rate);
                sound.clips=new[]{clip}; sound.volume=1; sound.processing=Processing.Live;
                sound.tone.mix=.25f; sound.tone.bass=4;
                using var src=new PreviewSource(clip,false);
                var stream=new PreviewStream(src,sound,false,105);
                var output=new float[block.Length]; stream.Read(output);
                var runtime=new ToneProcessor(rate);
                runtime.Configure(sound.tone); runtime.Process(block,2);
                CollectionAssert.AreEqual(block,output);
                Assert.AreEqual(105.032f,stream.Position,.0001f);
                sound.pitch=2; sound.volume=0;
                stream.Configure(sound,false); stream.Read(output);
                Assert.AreEqual(105.096f,stream.Position,.0001f);
                Assert.IsTrue(output.All(v=>v==0));
                Assert.Zero(sound.startSeconds);
            }
            finally { Object.DestroyImmediate(sound); Object.DestroyImmediate(clip); }
        }
        [Test] public void SoundDraftDiscardsAndSavesIndependentlyOfProjectSave()
        {
            var path=TestPath(".asset");
            var sound=ScriptableObject.CreateInstance<Sound>();
            AssetDatabase.CreateAsset(sound,path);
            var window=ScriptableObject.CreateInstance<SoundSmithStudio>();
            object Call(string method,params object[] args)=>typeof(SoundSmithStudio)
                .GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(window,args);
            try
            {
                window.CreateGUI(); Call("SelectSound",sound); Call("SetStart",.25f);
                AssetDatabase.SaveAssetIfDirty(sound);
                Assert.Zero(sound.startSeconds);
                Assert.IsTrue(window.hasUnsavedChanges);
                window.DiscardChanges();
                Assert.IsFalse(window.hasUnsavedChanges);
                Undo.PerformUndo();
                Assert.IsTrue(window.hasUnsavedChanges);
                window.SaveChanges();
                Assert.AreEqual(.25f,sound.startSeconds);
                Assert.IsFalse(window.hasUnsavedChanges);
            }
            finally { Object.DestroyImmediate(window); AssetDatabase.DeleteAsset(path); }
        }
        [Test] public void EvidenceRequiresCreditWhenRequested()
        {
            var r=new Rights.Record {owner="Artist",license="Original",proof="Notes",needsCredit=true};
            Assert.IsTrue(r.Missing); r.attribution="By Artist"; Assert.IsFalse(r.Missing);
        }
        [Test] public void OptionalPagesFollowSettings()
        {
            var w=ScriptableObject.CreateInstance<SoundSmithStudio>();
            try {
                w.CreateGUI();
                var root=w.rootVisualElement;
                Assert.AreEqual(Rights.Enabled,root.Query<Button>().ToList().Any(b=>b.text=="Rights"));
                var cfg=(SoundSmithSettings)typeof(SoundSmithStudio).GetField("config",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(w);
                Assert.AreEqual(cfg.multiplayer,root.Query<Button>().ToList().Any(b=>b.text=="Multiplayer"));
                if(!Rights.Enabled) Assert.IsFalse(Rights.Online);
            } finally { Object.DestroyImmediate(w); }
        }
    }
}
