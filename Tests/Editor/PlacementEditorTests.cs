using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kinan.SoundSmith.Tests;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace Kinan.SoundSmith.Editor.Tests
{
    public sealed class PlacementEditorTests
    {
        readonly List<string> files=new List<string>();
        readonly List<Object> made=new List<Object>();
        [SetUp] public void Init() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        [TearDown] public void End()
        {
            foreach(var item in made) if(item) Object.DestroyImmediate(item);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            foreach(string f in files) AssetDatabase.DeleteAsset(f);
            made.Clear(); files.Clear();
        }
        string Temp(string extension)
        {
            string path="Assets/SoundSmithTest-"+Guid.NewGuid().ToString("N")+extension; files.Add(path); return path;
        }
        Sound Saved(string name,AudioClip clip=null)
        {
            var s=ScriptableObject.CreateInstance<Sound>();
            if(clip) s.clips=new[]{clip};
            AssetDatabase.CreateAsset(s,Temp(".asset"));
            return s;
        }
        AudioClip Recording(float seconds)
        {
            string path=Temp(".wav");
            File.WriteAllBytes(path,AudioRender.Wav(Enumerable.Repeat(.5f,(int)(seconds*8000)).ToArray(),1,8000));
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        SoundSmithStudio Studio(Sound sound)
        {
            var w=ScriptableObject.CreateInstance<SoundSmithStudio>(); made.Add(w);
            w.CreateGUI(); w.EditFromToolbar(sound);
            return w;
        }
        static string Uses(Sound s) => string.Join("\n",SoundUses.Of(s).Select(u=>u.who+" | "+u.place+" | "+u.how));

        [Test] public void AttachCreatesAChildAndUndoRemovesIt()
        {
            var s=Saved("Engine"); var car=new GameObject("Car");
            car.transform.position=Vector3.one*3;
            var e=SoundAttach.Attach(s,car,true);
            Assert.AreSame(s,e.sound); Assert.AreSame(car.transform,e.transform.parent);
            Assert.AreEqual(car.transform.position,e.transform.position); Assert.AreSame(e.gameObject,Selection.activeGameObject);
            Undo.PerformUndo();
            Assert.AreEqual(0,car.transform.childCount);
            SoundAttach.Attach(s,car,false);
            Assert.AreSame(s,car.GetComponent<AudioEmitter>().sound);
            Undo.PerformUndo();
            Assert.IsFalse(car.GetComponent<AudioEmitter>());
            Assert.IsNull(SoundAttach.Attach(s,null,true,Vector3.up).transform.parent);
            string prefab=Temp(".prefab"); var asset=PrefabUtility.SaveAsPrefabAsset(car,prefab);
            Assert.Throws<InvalidOperationException>(()=>SoundAttach.Attach(s,asset,true));
        }
        [Test] public void DroppingOnTheHierarchyAttaches()
        {
            var s=Saved("Engine"); var car=new GameObject("Car"); var wheel=new GameObject("Wheel"); wheel.transform.SetParent(car.transform);
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.objectReferences=new Object[]{car};
            Assert.AreEqual(DragAndDropVisualMode.None,SoundAttach.DropInHierarchy(car.GetEntityId(),HierarchyDropFlags.DropUpon,null,true),"Leave other drags to Unity.");
            DragAndDrop.objectReferences=new Object[]{s};
            SoundAttach.DropInHierarchy(car.GetEntityId(),HierarchyDropFlags.DropUpon,null,false);
            Assert.AreEqual(1,car.transform.childCount,"Hovering must not change anything.");
            SoundAttach.DropInHierarchy(wheel.GetEntityId(),HierarchyDropFlags.DropUpon,null,true);
            Assert.AreEqual(1,wheel.transform.childCount);
            SoundAttach.DropInHierarchy(wheel.GetEntityId(),HierarchyDropFlags.DropBetween,null,true);
            Assert.AreEqual(2,car.transform.childCount);
            SoundAttach.DropInScene(car,Vector3.up*4,Vector2.zero,null,true);
            Assert.AreEqual(Vector3.up*4,Selection.activeTransform.position);
            DragAndDrop.PrepareStartDrag();
        }

        [Test] public void UsesNameTheObjectTheMomentAndTheButton()
        {
            var s=Saved("Engine");
            Assert.AreEqual("",Uses(s));
            var car=new GameObject("Car"); var hood=new GameObject("Hood"); hood.transform.SetParent(car.transform);
            var e=SoundAttach.Attach(s,hood,false);
            e.playWhen=PlayWhen.Trigger; e.onlyTag="Player"; e.voice=EmitterVoice.Own;
            var button=new GameObject("Start Button").AddComponent<PlacementProbe>();
            UnityEventTools.AddPersistentListener(button.onClick,e.Play);
            var player=new GameObject("Hero").AddComponent<PlacementProbe>(); player.pickup=s;
            EditorApplication.RepaintHierarchyWindow();
            string scene=Temp(".unity");
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),scene); AssetDatabase.Refresh();
            string open=Uses(s);
            StringAssert.Contains("Car / Hood",open); StringAssert.Contains("when something enters its trigger (Player)  •  3D  •  own voice",open);
            StringAssert.Contains("played by Start Button (On Click)",open);
            StringAssert.Contains("Hero",open); StringAssert.Contains("Placement Probe script  •  Pickup",open);

            // The same answer, read from the file while another scene is open. Unity unloads the Sound on the way.
            string path=AssetDatabase.GetAssetPath(s);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            s=AssetDatabase.LoadAssetAtPath<Sound>(path);
            var closed=SoundUses.Of(s);
            Assert.AreEqual(2,closed.Count,Uses(s));
            var use=closed.Single(u=>u.who=="Car / Hood");
            StringAssert.Contains("when something enters its trigger (Player)  •  3D  •  own voice",use.how);
            StringAssert.Contains("Placement Probe script",closed.Single(u=>u.who=="Hero").how);
            SoundUses.Show(use);
            Assert.AreEqual("Hood",Selection.activeGameObject.name);
        }
        [Test] public void UsesCoverPrefabsCatalogsAndScenesSavedByOlderVersions()
        {
            var s=Saved("Torch");
            var torch=new GameObject("Torch"); torch.AddComponent<AudioEmitter>().sound=s;
            PrefabUtility.SaveAsPrefabAsset(torch,Temp(".prefab")); Object.DestroyImmediate(torch);
            var catalog=ScriptableObject.CreateInstance<SoundCatalog>(); catalog.entries=new[]{new SoundCatalog.Entry{id=7,sound=s}};
            AssetDatabase.CreateAsset(catalog,Temp(".asset"));
            string uses=Uses(s);
            StringAssert.Contains("prefab | when it appears  •  3D",uses); StringAssert.Contains("ID 7",uses);
            const string id="0123456789abcdef0123456789abcdef";
            string script=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(new GameObject("x").AddComponent<AudioEmitter>())));
            string old="%YAML 1.1\n--- !u!1 &10\nGameObject:\n  m_Name: Menu\n--- !u!114 &12\nMonoBehaviour:\n  m_GameObject: {fileID: 10}\n  m_Script: {fileID: 11500000, guid: "+script+
                ", type: 3}\n  sound: {fileID: 11400000, guid: "+id+", type: 2}\n  playOnEnable: 0\n  spatial: 0\n--- !u!4 &11\nTransform:\n  m_GameObject: {fileID: 10}\n  m_Father: {fileID: 0}\n";
            var parsed=SoundUses.Parse(old,new HashSet<string>{id},"Old","Assets/Old.unity").Single();
            Assert.AreEqual("Menu",parsed.who); Assert.AreEqual("when called  •  2D",parsed.how);
        }

        [Test] public void CutIsValidatedSavedAndUndoable()
        {
            var s=Saved("Voice",Recording(4)); var w=Studio(s);
            w.SetCut(1,3);
            var draft=w.rootVisualElement;
            Assert.IsTrue(w.hasUnsavedChanges); Assert.Zero(s.endSeconds);
            Assert.Throws<InvalidOperationException>(()=>w.SetCut(2,1.5f)); Assert.Throws<InvalidOperationException>(()=>w.SetCut(5,0));
            Undo.PerformUndo(); Assert.IsFalse(w.hasUnsavedChanges);
            w.SetCut(1,3); w.SaveChanges();
            Assert.AreEqual(1,s.startSeconds); Assert.AreEqual(3,s.endSeconds); Assert.IsEmpty(s.prepared,"A one-shot needs no extra file.");
            w.SetCut(1,99); w.SaveChanges(); Assert.Zero(s.endSeconds,"Past the end means play to the end.");
            Assert.IsNotNull(draft.Q<EnumField>("play-as")); Assert.IsNotNull(draft.Q<TextField>("notes"));
        }
        [Test] public void CutLoopsAndBakesHoldOnlyTheSelectedPart()
        {
            var s=Saved("Loop",Recording(4)); s.startSeconds=1; s.endSeconds=2.5f; s.loop=true;
            PreparedAudio.Prepare(s); files.Add(AssetDatabase.GetAssetPath(s.prepared[0]));
            Assert.AreEqual(12000,s.prepared[0].samples);
            Assert.AreEqual(0,s.StartOffset(0,1.5,0)); Assert.AreEqual(.5,s.StartOffset(0,1.5,2),.0001);
            s.loop=false; s.prepared=Array.Empty<AudioClip>(); s.preparationVersion=""; s.tone.mix=.3f; s.tone.decay=.5f;
            AudioRender.Bake(s); string baked=AssetDatabase.GetAssetPath(s.baked[0]); files.Add(baked);
            Assert.AreEqual(1.5f+.5f+.012f+.15f,s.baked[0].length,.01f);
            Assert.AreEqual(0,s.StartOffset(0,s.baked[0].length,0)); Assert.AreEqual(s.baked[0].length,s.EndOffset(0,s.baked[0].length));
            string stamp=s.bakeVersion; s.endSeconds=2; Assert.AreNotEqual(stamp,AudioRender.Stamp(s),"A new cut needs a new bake.");
            s.processing=Processing.Dry;
            Assert.AreEqual(1,s.StartOffset(0,4,0)); Assert.AreEqual(2,s.EndOffset(0,4)); Assert.AreEqual(-1,s.StartOffset(0,4,1.2));
        }
        [Test] public void EditedPreviewStopsAtTheCutAndOriginalDoesNot()
        {
            var clip=Recording(2); var s=Saved("Voice",clip); s.volume=1; s.startSeconds=.5f; s.endSeconds=1;
            using var input=new PreviewSource(clip,false);
            float Heard(bool original)
            {
                var stream=new PreviewStream(input,s,original,.5f); var block=new float[input.rate*2*2]; stream.Read(block);
                return block.Where((_,i)=>i%2==0).Count(v=>Mathf.Abs(v)>.001f)/(float)input.rate;
            }
            Assert.AreEqual(.5f,Heard(false),.005f); Assert.AreEqual(1.5f,Heard(true),.005f);
            var part=AudioRender.Slice(Enumerable.Repeat(1f,8000).ToArray(),1,8000,.25f,.75f);
            Assert.AreEqual(4000,part.Length); Assert.AreEqual(1,part[0]); Assert.Less(part[part.Length-1],.01f);
        }
        [Test] public void DraggingAHandleMovesOnlyThatEdge()
        {
            var wave=new Waveform(Recording(4),0,0,_=>{});
            float a=-1,b=-1; wave.Cut(1,3,(x,y)=>{a=x;b=y;});
            wave.Drag(1,2.5f); wave.Drag(2,1); wave.Release();
            Assert.AreEqual(2.5f,a); Assert.AreEqual(2.51f,b,.001f);
            wave.Drag(2,4); wave.Release(); Assert.Zero(b,"The right edge means play to the end.");
        }
        [Test] public void LibraryShowsWhoPlaysEachSound()
        {
            var s=Saved("Engine",Recording(1)); SoundAttach.Attach(s,new GameObject("Car"),false);
            var w=Studio(s); Assert.IsTrue(w.rootVisualElement.Query<Label>().ToList().Any(l=>l.text.Contains("Car")));
            Assert.IsTrue(w.rootVisualElement.Query<Button>().ToList().Any(b=>b.text=="As a child"));
        }
    }
}
