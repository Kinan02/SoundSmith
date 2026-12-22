using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Kinan.SoundSmith.Editor
{
    /// <summary>Finds rendered WAVs that nothing refers to any more. Only files Studio named itself are considered.</summary>
    internal static class GeneratedFiles
    {
        internal static readonly string[] Folders={"Assets/SoundSmith/Mixes","Assets/SoundSmith/Baked"};
        static readonly Regex Name=new Regex(@"^[0-9a-f]{32}-\d+( \d+)?\.wav$",RegexOptions.IgnoreCase);
        static readonly HashSet<string> Plain=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {".cs",".asmdef",".asmref",".dll",".wav",".mp3",".ogg",".aif",".aiff",".flac",".png",".jpg",".jpeg",".tga",".psd",".exr",".hdr",".tif",".tiff",".fbx",".obj",".txt",".md",".json",".hlsl",".cginc",".compute",".ttf",".otf",".mp4",".uss"};

        internal static bool IsGenerated(string path) =>
            Folders.Any(f=>path.StartsWith(f+"/",StringComparison.Ordinal)) && Name.IsMatch(Path.GetFileName(path));

        internal static List<string> Unused()
        {
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save your open scenes first so their references are counted.");
            var all=AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/",StringComparison.Ordinal)).ToArray();
            var unused=new HashSet<string>(all.Where(IsGenerated));
            void Keep(AudioClip[] clips)
            {
                if(clips!=null) foreach(var c in clips) if(c) unused.Remove(AssetDatabase.GetAssetPath(c));
            }
            void KeepAll(Sound s) { Keep(s.clips); Keep(s.prepared); Keep(s.baked); Keep(s.layers?.Select(l=>l?.clip).ToArray()); }
            // Unsaved values are not on disk yet, so ask loaded Sounds and open drafts directly.
            foreach(var s in Resources.FindObjectsOfTypeAll<Sound>()) KeepAll(s);
            try
            {
                for(int i=0;i<all.Length && unused.Count>0;i++)
                {
                    if(Plain.Contains(Path.GetExtension(all[i])) || AssetDatabase.IsValidFolder(all[i])) continue;
                    if((i&31)==0 && EditorUtility.DisplayCancelableProgressBar("SoundSmith • Checking references",all[i],(float)i/all.Length))
                        throw new OperationCanceledException("Check canceled. No files changed.");
                    foreach(string used in AssetDatabase.GetDependencies(all[i],false)) unused.Remove(used);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            return unused.OrderBy(p=>p,StringComparer.Ordinal).ToList();
        }
        internal static long Size(IEnumerable<string> paths) => paths.Sum(p=>File.Exists(p)?new FileInfo(p).Length:0);

        // Check again at the last moment. A file may have come back into use since the list was shown.
        internal static int Trash(IReadOnlyCollection<string> shown)
        {
            var paths=Unused().Where(shown.Contains).ToArray();
            if(paths.Length==0) return 0;
            var failed=new List<string>();
            AssetDatabase.MoveAssetsToTrash(paths,failed);
            if(failed.Count>0) throw new IOException($"Moved {paths.Length-failed.Count} files. Could not move {failed[0]}");
            return paths.Length;
        }
    }

    public sealed partial class SoundSmithStudio
    {
        void GeneratedFilesPanel()
        {
            var card=Card(page,"Generated files","Saving layers or loop regions and baking create new WAVs. Older versions stay in Assets/SoundSmith/Mixes and Baked until you remove them.");
            var row=Row(card);
            var text=Text(card,"");
            var list=new ScrollView{style={maxHeight=200}};
            text.style.flexShrink=0;
            list.Add(text); card.Add(list);
            var found=new List<string>();
            Button trash=null;
            void Show(string empty)
            {
                text.text=found.Count==0?empty:$"{found.Count} unused   /   {GeneratedFiles.Size(found)/1048576d:N1} MB\n"+string.Join("\n",found);
                trash.SetEnabled(found.Count>0);
            }
            Btn(row,"Find unused files",()=>{ found=GeneratedFiles.Unused(); Show("Every generated file is in use."); },
                "Check every asset in the project. Nothing is changed.",true);
            trash=Btn(row,"Move to trash…",()=>{
                if(!EditorUtility.DisplayDialog("Move unused files to the trash?",
                    $"{found.Count} generated WAVs ({GeneratedFiles.Size(found)/1048576d:N1} MB) are not used by any asset.\n\nYour recordings and Sounds stay. Undo in Studio cannot return to an older mix or bake afterwards. You can restore the files from the system trash.",
                    "Move to trash","Cancel")) return;
                int moved=GeneratedFiles.Trash(found);
                found=new List<string>();
                Show("Done.");
                Notice($"Moved {moved} unused files to the trash.");
            },"Asks before moving anything.");
            Show("");
        }
    }
}
