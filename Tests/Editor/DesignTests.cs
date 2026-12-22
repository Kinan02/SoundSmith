using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor;
using Object=UnityEngine.Object;

namespace Kinan.SoundSmith.Editor.Tests
{
    public sealed class DesignTests
    {
        Sound sound;
        AudioClip tone,quiet;
        const int Rate=16000;
        [SetUp] public void Init()
        {
            sound=ScriptableObject.CreateInstance<Sound>();
            tone=AudioClip.Create("tone",Rate,1,Rate,false);
            quiet=AudioClip.Create("layer",Rate,1,Rate,false);
            tone.SetData(Enumerable.Repeat(.4f,Rate).ToArray(),0);
            quiet.SetData(Enumerable.Repeat(.1f,Rate).ToArray(),0);
            sound.clips=new[]{tone};
            sound.volume=1;
        }
        [TearDown] public void End()
        {
            Object.DestroyImmediate(sound); Object.DestroyImmediate(tone); Object.DestroyImmediate(quiet);
        }

        [Test] public void WeightedChoiceSkipsEmptySlotsAndDuplicateRecordings()
        {
            sound.clips=new[]{tone,null,tone,quiet};
            sound.weights=new[]{3f,1,0,1};
            Assert.AreEqual(0,SoundDesign.Pick(sound,0,null));
            Assert.AreEqual(0,SoundDesign.Pick(sound,0xBFFFFFFF,null));
            Assert.AreEqual(3,SoundDesign.Pick(sound,0xC0000000,null));
            Assert.AreEqual(3,SoundDesign.Pick(sound,0,tone));
            sound.weights[3]=0;
            Assert.AreEqual(0,SoundDesign.Pick(sound,1,tone));
            sound.weights[0]=0;
            Assert.AreEqual(-1,SoundDesign.Pick(sound,1,null));
        }
        [Test] public void LevelsLayersAndRegionUseOneStereoRecording()
        {
            var gain=PreparedAudio.Balance(new[]{tone,quiet});
            Assert.AreEqual(.25f,gain[0],.0001f);
            Assert.AreEqual(1,gain[1]);
            sound.layers=new[]{new SoundLayer{clip=quiet,delay=.5f,volume=1,pan=1}};
            var all=PreparedAudio.Mix(sound,0,out int channels);
            Assert.AreEqual(2,channels);
            Assert.AreEqual(3*Rate,all.Length);
            Assert.AreEqual(.4f,all[0]);
            Assert.AreEqual(.5f,all[Rate+1],.001f);
            sound.loop=sound.loopRegion=true; sound.loopStart=.25f; sound.loopEnd=.75f;
            var region=PreparedAudio.Mix(sound,0,out _);
            Assert.AreEqual(Rate,region.Length);
            Assert.AreEqual(.4f,region[0]);
            Assert.AreEqual(.5f,region[Rate-1],.001f);
            sound.loopEnd=.1f;
            Assert.Throws<InvalidOperationException>(()=>PreparedAudio.Mix(sound,0,out _));
        }
        [Test] public void LivePitchEditsAffectOnlyEditedPreviewAndFollowTheClock()
        {
            using var input=new PreviewSource(tone,false);
            sound.pitchMovement=true;
            sound.pitchFrom=.5f; sound.pitchTo=1.5f;
            sound.pitchPath=PitchPath.OneWay;
            var original=new PreviewStream(input,sound,true,0);
            var edited=new PreviewStream(input,sound,false,0);
            var block=new float[Rate];
            original.Read(block); edited.Read(block);
            Assert.AreEqual(.5f,original.Position,.0001f);
            Assert.AreEqual(.375f,edited.Position,.0001f);
            sound.pitchTo=.5f;
            edited.Configure(sound,false);
            edited.Read(block);
            Assert.AreEqual(.625f,edited.Position,.0001f);
        }
        [Test] public void EditedToneHasRisingAudibleFrequencyAndFadedEdges()
        {
            tone.SetData(Enumerable.Range(0,Rate).Select(i=>.2f*Mathf.Sin(2*Mathf.PI*220*i/Rate)).ToArray(),0);
            using var input=new PreviewSource(tone,false);
            sound.pitchMovement=true; sound.pitchPath=PitchPath.OneWay;
            sound.pitchFrom=.5f; sound.pitchTo=1.5f;
            sound.fadeIn=sound.fadeOut=.1f;
            var edited=new PreviewStream(input,sound,false,0);
            var block=new float[Rate*2];
            edited.Read(block);
            int Cycles(int start,int end)
            {
                int n=0;
                for(int i=start+2;i<end;i+=2) if(block[i-2]<=0 && block[i]>0) n++;
                return n;
            }
            Assert.That(Cycles(0,Rate),Is.InRange(81,84));
            Assert.That(Cycles(Rate,Rate*2),Is.InRange(136,139));
            Assert.Less(Math.Abs(block[10]),.01f);
            Assert.Less(Math.Abs(block[block.Length-4]),.01f);
        }
        [Test] public void InspectorFindsMissingAndDuplicateTakes()
        {
            sound.clips=new[]{tone,null,tone};
            var issues=new List<string>();
            AudioAudit.Inspect(sound,issues);
            Assert.AreEqual(2,issues.Count);
            Assert.AreEqual(64000,AudioAudit.DecodedBytes(tone));
        }
        [Test] public void PitchToggleEditsDraftAndBothDiagnosticsPagesOpen()
        {
            var w=ScriptableObject.CreateInstance<SoundSmithStudio>();
            const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
            try
            {
                w.ShowUtility();
                if(w.rootVisualElement.childCount==0) w.CreateGUI();
                typeof(SoundSmithStudio).GetMethod("SelectSound",flags).Invoke(w,new object[]{sound});
                var toggle=w.rootVisualElement.Q<Toggle>("pitch-motion");
                Assert.IsFalse(toggle.value);
                toggle.value=true;
                Assert.IsTrue(w.hasUnsavedChanges);
                Assert.IsFalse(sound.pitchMovement);
                Assert.IsTrue(w.rootVisualElement.Query<Label>().ToList().Any(l=>l.text=="Seconds / move"));
                w.DiscardChanges();
                foreach(string tab in new[]{"Monitor","Diagnostics"})
                {
                    typeof(SoundSmithStudio).GetMethod("Go",flags).Invoke(w,new object[]{tab});
                    Assert.IsTrue(w.rootVisualElement.Query<Button>().ToList().Any(b=>b.text==(tab=="Monitor"?"Clear history":"Scan library")));
                }
            }
            finally { if(w) { w.DiscardChanges(); w.Close(); } }
        }
    }
}
