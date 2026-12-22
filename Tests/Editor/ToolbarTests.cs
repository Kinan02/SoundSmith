using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Toolbars;
using UnityEngine;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace Kinan.SoundSmith.Editor.Tests
{
    public sealed class ToolbarTests
    {
        [Test] public void ToolbarUsesStudioIconAndDoesNotBindTwice()
        {
            var descriptor=SoundSmithToolbar.Create();
            Assert.IsInstanceOf<MainToolbarDropdown>(descriptor);
            Assert.AreSame(SoundSmithToolbar.Logo(SoundSmithToolbar.Theme),descriptor.content.image);
            var view=new EditorToolbarDropdown();
            SoundSmithToolbar.Decorate(view);
            var count=view.childCount;
            SoundSmithToolbar.Decorate(view);
            Assert.AreEqual(count,view.childCount);
            Assert.IsTrue(view.ClassListContains("skin-"+SoundSmithToolbar.Theme));
            Assert.IsNotNull(SoundSmithToolbar.Sheet);
        }

        [TestCase("tone.Mp3",true)]
        [TestCase("sound.WAV",true)]
        [TestCase("folder/audio.wav.meta",false)]
        [TestCase("sound.aiff",false)]
        [TestCase(null,false)]
        public void OnlySupportedExtensionsQualify(string path,bool allowed)
        {
            Assert.AreEqual(allowed,ToolbarDrop.Supported(path));
        }

        [Test] public void MixedSelectionPreservesOrderAndSkipsUnsupportedFiles()
        {
            var selected=ToolbarDrop.Paths(new[]{"Assets/music.MP3","Assets/level.unity","Assets/hit.wav","Assets/hit.wav"},null);
            CollectionAssert.AreEqual(new[]{"Assets/music.MP3","Assets/hit.wav"},selected);
        }

        [Test] public void ExternalWaveIsCopiedSafelyAndExistingClipsAreReused()
        {
            string basename="SoundSmithDropTest-"+Guid.NewGuid().ToString("N")+".wav";
            string path=Path.Combine(Path.GetTempPath(),basename);
            var data=AudioRender.Wav(new float[2205],1,22050);
            File.WriteAllBytes(path,data);
            string a=null,b=null,first=null,second=null;
            try
            {
                var clip=ToolbarDrop.Resolve(path);
                Assert.IsNotNull(clip);
                a=AssetDatabase.GetAssetPath(clip);
                StringAssert.StartsWith("Assets/SoundSmith/Imports/",a);
                CollectionAssert.AreEqual(data,File.ReadAllBytes(a));
                var copy=ToolbarDrop.Resolve(path);
                b=AssetDatabase.GetAssetPath(copy);
                Assert.AreNotEqual(a,b);
                CollectionAssert.AreEqual(data,File.ReadAllBytes(path));
                Assert.AreSame(clip,ToolbarDrop.Resolve(a));
                Assert.AreSame(clip,ToolbarDrop.Resolve(Path.GetFullPath(a)));
                CollectionAssert.AreEqual(new[]{a},ToolbarDrop.Paths(Array.Empty<string>(),new Object[]{clip}));
                var s=SoundSmithStudio.CreateSoundAsset(clip);
                first=AssetDatabase.GetAssetPath(s);
                var other=SoundSmithStudio.CreateSoundAsset(clip);
                second=AssetDatabase.GetAssetPath(other);
                Assert.AreNotEqual(first,second);
                Assert.AreSame(clip,s.clips[0]);
                Assert.AreSame(clip,other.clips[0]);
            }
            finally
            {
                foreach(string file in new[]{first,second,a,b})
                    if(!string.IsNullOrEmpty(file)) AssetDatabase.DeleteAsset(file);
                File.Delete(path);
            }
        }

        [Test] public void QuickPanelSwitchesContentWithoutStartingThePool()
        {
            bool before=SoundSmithAudio.Initialized;
            var edit=new QuickPanel(false);
            var live=new QuickPanel(true);
            try
            {
                var editor=edit.CreateGUI();
                var monitor=live.CreateGUI();
                Assert.IsTrue(editor.Query<Button>().ToList().Any(b=>b.text.Contains("Create New Sound")));
                Assert.IsTrue(monitor.Query<Button>().ToList().Any(b=>b.text=="Monitor"));
                Assert.IsFalse(monitor.Query<Button>().ToList().Any(b=>b.text.Contains("Create New Sound")));
                Assert.IsTrue(monitor.Query<Label>().ToList().Any(l=>l.text.Contains("Dropped")));
                Assert.AreEqual(before,SoundSmithAudio.Initialized);
            }
            finally {edit.OnClose();live.OnClose();}
        }
    }
}
