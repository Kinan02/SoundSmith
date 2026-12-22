using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace Kinan.SoundSmith.Editor.Tests
{
    public sealed class WorkflowTests
    {
        const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
        readonly List<string> files=new List<string>();
        readonly List<Object> made=new List<Object>();
        [TearDown] public void End()
        {
            InlinePreview.Stop();
            Audition.ClearCache();
            foreach(var item in made)
                if(item is EditorWindow w && w && w.rootVisualElement.panel!=null) w.Close(); else if(item) Object.DestroyImmediate(item);
            foreach(string f in files) if(File.Exists(f)) AssetDatabase.DeleteAsset(f);
            made.Clear(); files.Clear();
        }
        string Temp(string extension)
        {
            string path="Assets/SoundSmithTest-"+Guid.NewGuid().ToString("N")+extension;
            files.Add(path);
            return path;
        }
        AudioClip Recording(float seconds,AudioClipLoadType mode=AudioClipLoadType.DecompressOnLoad)
        {
            string path=Temp(".wav");
            const int rate=8000;
            File.WriteAllBytes(path,AudioRender.Wav(Enumerable.Range(0,(int)(seconds*rate)).Select(i=>.01f*Mathf.Sin(i*.2f)).ToArray(),1,rate));
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);
            var s=importer.defaultSampleSettings;
            s.loadType=mode; s.compressionFormat=AudioCompressionFormat.Vorbis; s.quality=.4f;
            importer.defaultSampleSettings=s;
            s.quality=.2f; s.loadType=AudioClipLoadType.CompressedInMemory;
            importer.SetOverrideSampleSettings(BuildTargetGroup.Android,s);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        Sound Saved(AudioClip clip)
        {
            var s=ScriptableObject.CreateInstance<Sound>();
            if(clip) s.clips=new[]{clip};
            AssetDatabase.CreateAsset(s,Temp(".asset"));
            return s;
        }
        SoundSmithStudio Studio(Sound sound)
        {
            var w=ScriptableObject.CreateInstance<SoundSmithStudio>(); made.Add(w);
            w.CreateGUI();
            if(sound) w.EditFromToolbar(sound);
            return w;
        }
        static T Field<T>(object target,string name) => (T)target.GetType().GetField(name,Hidden).GetValue(target);

        [Test] public void WelcomeKeepsPlatformProfilesApart()
        {
            const string path="Assets/SoundSmith/Resources/SoundSmith.asset";
            if(File.Exists(path)) Assert.Ignore("This project has its own settings.");
            files.Add(path);
            var w=Studio(null);
            typeof(SoundSmithStudio).GetField("welcome",Hidden).SetValue(w,true);
            typeof(SoundSmithStudio).GetMethod("Build",Hidden).Invoke(w,null);
            Assert.AreEqual(QualityTier.MobileBalanced,w.rootVisualElement.Q<EnumField>("welcome-mobile").value);
            Assert.AreEqual(QualityTier.PCBalanced,w.rootVisualElement.Q<EnumField>("welcome-desktop").value);
            void Apply(QualityTier mobile,QualityTier desktop) =>
                typeof(SoundSmithStudio).GetMethod("ApplyWelcome",Hidden).Invoke(w,new object[]{mobile,desktop,false});
            Apply(QualityTier.MobileBalanced,QualityTier.PCBalanced);
            var saved=AssetDatabase.LoadAssetAtPath<SoundSmithSettings>(path);
            Assert.AreEqual(QualityTier.PCBalanced,saved.desktop); Assert.IsTrue(saved.warnings);
            var stamp=File.GetLastWriteTimeUtc(path);
            Apply(QualityTier.MobileBalanced,QualityTier.PCBalanced);
            Assert.AreEqual(stamp,File.GetLastWriteTimeUtc(path),"Accepting the team's settings must not write them again.");
            Apply(QualityTier.MobileLow,QualityTier.PCHigh);
            Assert.AreEqual(QualityTier.MobileLow,saved.mobile); Assert.AreEqual(QualityTier.PCHigh,saved.desktop);
        }

        [Test] public void LongRendersLoadLikeTheirSourceAndShortOnesStayUncompressed()
        {
            var song=Recording(14,AudioClipLoadType.Streaming);
            var sound=Saved(song);
            sound.loop=sound.loopRegion=true; sound.loopStart=1; sound.loopEnd=13;
            PreparedAudio.Prepare(sound);
            string path=AssetDatabase.GetAssetPath(sound.prepared[0]); files.Add(path);
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(AudioClipLoadType.Streaming,importer.defaultSampleSettings.loadType);
            Assert.AreEqual(AudioCompressionFormat.Vorbis,importer.defaultSampleSettings.compressionFormat);
            Assert.AreEqual(.4f,importer.defaultSampleSettings.quality,.01f);
            Assert.IsTrue(importer.ContainsSampleSettingsOverride(BuildTargetGroup.Android));
            Assert.IsFalse(importer.ContainsSampleSettingsOverride(BuildTargetGroup.iOS));
            Assert.AreEqual(AudioClipLoadType.CompressedInMemory,importer.GetOverrideSampleSettings(BuildTargetGroup.Android).loadType);
            Assert.AreEqual(12*8000,sound.prepared[0].samples,"The loop must keep its exact length.");
            sound.loopEnd=3;
            PreparedAudio.Prepare(sound);
            path=AssetDatabase.GetAssetPath(sound.prepared[0]); files.Add(path);
            importer=(AudioImporter)AssetImporter.GetAtPath(path);
            Assert.AreEqual(AudioClipLoadType.DecompressOnLoad,importer.defaultSampleSettings.loadType);
            Assert.AreEqual(AudioCompressionFormat.PCM,importer.defaultSampleSettings.compressionFormat);
        }

        [Test] public void CleanupFindsOnlyAbandonedRenders()
        {
            var sound=Saved(Recording(2));
            sound.loop=sound.loopRegion=true; sound.loopEnd=1;
            PreparedAudio.Prepare(sound);
            string old=AssetDatabase.GetAssetPath(sound.prepared[0]); files.Add(old);
            sound.loopEnd=1.5f; PreparedAudio.Prepare(sound);
            string used=AssetDatabase.GetAssetPath(sound.prepared[0]); files.Add(used);
            EditorUtility.SetDirty(sound); AssetDatabase.SaveAssetIfDirty(sound);
            string mine="Assets/SoundSmith/Mixes/My own file.wav"; files.Add(mine);
            Assert.IsTrue(AssetDatabase.CopyAsset(used,mine));
            var unused=GeneratedFiles.Unused();
            CollectionAssert.Contains(unused,old);
            CollectionAssert.DoesNotContain(unused,used); CollectionAssert.DoesNotContain(unused,mine);
            Assert.Greater(GeneratedFiles.Size(new[]{old}),1000);

            // A prefab can point at a render directly. It counts, even without a Sound.
            string prefab=Temp(".prefab");
            var g=new GameObject("speaker"); made.Add(g);
            g.AddComponent<AudioSource>().clip=AssetDatabase.LoadAssetAtPath<AudioClip>(old);
            PrefabUtility.SaveAsPrefabAsset(g,prefab);
            CollectionAssert.DoesNotContain(GeneratedFiles.Unused(),old);
            Assert.AreEqual(0,GeneratedFiles.Trash(new[]{old}),"It came back into use after the list was shown.");
            AssetDatabase.DeleteAsset(prefab);
            Assert.AreEqual(1,GeneratedFiles.Trash(new[]{old}));
            Assert.IsFalse(File.Exists(old)); Assert.IsTrue(File.Exists(used)); Assert.IsTrue(File.Exists(mine));
        }

        [Test] public void DoubleClickOpensTheSoundInStudio()
        {
            var sound=Saved(Recording(.5f));
            Assert.IsTrue(AssetDatabase.OpenAsset(sound));
            var studio=Resources.FindObjectsOfTypeAll<SoundSmithStudio>().Single();
            made.Add(studio);
            Assert.AreSame(sound,Field<Sound>(studio,"asset"));
            Assert.AreEqual("Designer",Field<string>(studio,"tab"));
        }

        [UnityTest] public IEnumerator InspectorsOfferPlayAndEditBesideSounds()
        {
            var sound=Saved(Recording(.5f));
            var g=new GameObject("speaker"); made.Add(g);
            var emitter=g.AddComponent<AudioEmitter>();
            var window=ScriptableObject.CreateInstance<EditorWindow>(); made.Add(window);
            window.ShowUtility();
            window.rootVisualElement.Add(new InspectorElement(emitter));
            for(int i=0;i<10;i++) yield return null;
            var play=window.rootVisualElement.Q<Button>("sound-play");
            var edit=window.rootVisualElement.Q<Button>("sound-edit");
            Assert.IsNotNull(play,"The Sound field has no play button."); Assert.IsNotNull(edit);
            Assert.IsFalse(edit.enabledSelf);
            Assert.AreEqual(HelpBoxMessageType.Warning,window.rootVisualElement.Q<HelpBox>("emitter-hint").messageType);
            var so=new SerializedObject(emitter);
            so.FindProperty("sound").objectReferenceValue=sound; so.ApplyModifiedProperties();
            double until=EditorApplication.timeSinceStartup+2;
            while(!(edit.enabledSelf && play.enabledSelf) && EditorApplication.timeSinceStartup<until) yield return null;
            Assert.IsTrue(edit.enabledSelf && play.enabledSelf);
            StringAssert.Contains("35",AudioEmitterInspector.Hint(emitter));

            window.rootVisualElement.Clear();
            sound.clips=new AudioClip[]{null};
            window.rootVisualElement.Add(new InspectorElement(sound));
            for(int i=0;i<10;i++) yield return null;
            Assert.IsTrue(window.rootVisualElement.Query<Button>().ToList().Any(b=>b.text=="Open in Studio"));
            Assert.Greater(window.rootVisualElement.Q("sound-issues").childCount,0);
        }

        [Test] public void InlinePreviewYieldsToStudio()
        {
            var sound=Saved(Recording(3));
            InlinePreview.Toggle(sound);
            Assert.IsTrue(InlinePreview.Playing(sound));
            InlinePreview.Toggle(sound);
            Assert.IsFalse(InlinePreview.Playing(sound));
            InlinePreview.Toggle(sound);
            Audition.Play(sound,false,0,0);
            InlinePreview.Stop();
            Assert.IsFalse(InlinePreview.Playing(sound));
            Assert.IsFalse(Audition.Finished,"Stopping the Inspector preview must not stop Studio.");
        }

        [Test] public void DiagnosticsShowsCleanupWithNothingSelected()
        {
            var w=Studio(null);
            w.NavigateTo("Diagnostics");
            var trash=w.rootVisualElement.Query<Button>().ToList().Single(b=>b.text=="Move to trash…");
            Assert.IsFalse(trash.enabledSelf);
        }
    }
}
