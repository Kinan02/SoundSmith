using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace Kinan.SoundSmith.Editor
{
    internal static class ToolbarDrop
    {
        const string ImportFolder="Assets/SoundSmith/Imports";
        internal static bool Supported(string path)
        {
            if(string.IsNullOrEmpty(path)) return false;
            return path.EndsWith(".mp3",StringComparison.OrdinalIgnoreCase) ||
                   path.EndsWith(".wav",StringComparison.OrdinalIgnoreCase);
        }
        internal static string[] Paths(string[] paths,Object[] references)
        {
            var result=new List<string>();
            void Add(string path)
            {
                if(!Supported(path)) return;
                path=path.Replace('\\','/');
                if(!result.Contains(path)) result.Add(path);
            }
            if(paths!=null) foreach(var path in paths) Add(path);
            if(result.Count==0 && references!=null)
                foreach(var obj in references) if(obj is AudioClip) Add(AssetDatabase.GetAssetPath(obj));
            return result.ToArray();
        }
        internal static void Bind(VisualElement button)
        {
            void Leave()=>button.RemoveFromClassList("ss-drop");
            button.RegisterCallback<DragLeaveEvent>(_=>Leave());
            button.RegisterCallback<DragExitedEvent>(_=>Leave());
            button.RegisterCallback<DragUpdatedEvent>(e=>{
                bool valid=false;
                foreach(var path in DragAndDrop.paths)
                    if(Supported(path)) { valid=true; break; }
                if(!valid) foreach(var obj in DragAndDrop.objectReferences)
                    if(obj is AudioClip && Supported(AssetDatabase.GetAssetPath(obj))) { valid=true; break; }
                button.EnableInClassList("ss-drop",valid);
                if(!valid) return;
                DragAndDrop.visualMode=DragAndDropVisualMode.Copy;
                e.StopPropagation();
            },TrickleDown.TrickleDown);
            button.RegisterCallback<DragPerformEvent>(e=>{
                Leave();
                var paths=Paths(DragAndDrop.paths,DragAndDrop.objectReferences);
                if(paths.Length==0) return;
                DragAndDrop.AcceptDrag();
                e.StopImmediatePropagation();
                // Opening windows and importing assets inside the toolbar's event can rebuild the panel mid-drag.
                SoundSmithToolbar.AfterEvent(()=>{
                    var studio=SoundSmithStudio.Open();
                    studio.Focus();
                    studio.Safe(()=>studio.DropRecordings(paths));
                });
            },TrickleDown.TrickleDown);
        }

        internal static AudioClip Resolve(string source)
        {
            if(!Supported(source)) return null;
            if(source.StartsWith("Assets/",StringComparison.Ordinal) || source.StartsWith("Packages/",StringComparison.Ordinal))
                return AssetDatabase.LoadAssetAtPath<AudioClip>(source);
            if(!Path.IsPathRooted(source) || !File.Exists(source)) return null;
            string local=FileUtil.GetProjectRelativePath(Path.GetFullPath(source).Replace('\\','/'));
            if(!string.IsNullOrEmpty(local) && (local.StartsWith("Assets/",StringComparison.Ordinal) || local.StartsWith("Packages/",StringComparison.Ordinal)))
            {
                var existing=AssetDatabase.LoadAssetAtPath<AudioClip>(local);
                if(existing) return existing;
                AssetDatabase.ImportAsset(local,ImportAssetOptions.ForceSynchronousImport);
                return AssetDatabase.LoadAssetAtPath<AudioClip>(local);
            }
            if(!AssetDatabase.IsValidFolder(ImportFolder))
            {
                Directory.CreateDirectory(ImportFolder);
                AssetDatabase.Refresh();
            }
            string filename=Path.GetFileName(source);
            string dest=AssetDatabase.GenerateUniqueAssetPath(ImportFolder+"/"+filename);
            File.Copy(source,dest,false);
            try
            {
                AssetDatabase.ImportAsset(dest,ImportAssetOptions.ForceSynchronousImport);
                var imported=AssetDatabase.LoadAssetAtPath<AudioClip>(dest);
                if(imported) return imported;
                throw new IOException("Unity could not decode "+filename);
            }
            catch
            {
                // Only this operation's new project copy can be removed. Never touch the dropped file.
                AssetDatabase.DeleteAsset(dest);
                throw;
            }
        }
    }

    public sealed partial class SoundSmithStudio
    {
        internal void DropRecordings(string[] paths)
        {
            if(paths.Length==0 || !ResolveChanges()) return;
            Sound first=null;
            int created=0,skipped=0;
            string reason="";
            foreach(string path in paths)
            {
                try
                {
                    var clip=ToolbarDrop.Resolve(path);
                    if(!clip) { skipped++; continue; }
                    var sound=CreateSoundAsset(clip);
                    if(!first) first=sound;
                    created++;
                }
                catch(Exception e) { reason=e.GetBaseException().Message; skipped++; }
            }
            if(first)
            {
                EditorGUIUtility.PingObject(first);
                SelectSound(first);
            }
            Notice(skipped>0 ? $"Created {created} • Skipped {skipped}   {reason}" :
                created==1 ? "Created   /   "+first.name : $"Created {created} Sounds   /   Open Library to view all");
        }
    }
}
