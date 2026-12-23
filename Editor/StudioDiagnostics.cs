using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kinan.SoundSmith.Editor
{
    internal static class AudioAudit
    {
        internal static long DecodedBytes(AudioClip clip) => (long)clip.samples*clip.channels*4;

        internal static string Advice(AudioClip c,bool mobile)
        {
            if(!(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(c)) is AudioImporter importer)) return "";
            string platform=mobile?"Android":"Standalone";
            var settings=importer.ContainsSampleSettingsOverride(platform) ?
                importer.GetOverrideSampleSettings(platform) : importer.defaultSampleSettings;
            var result=new StringBuilder();
            if(c.length>=(mobile?10:30) && settings.loadType==AudioClipLoadType.DecompressOnLoad)
                result.Append("Try Streaming for long tracks. Check disk and DSP load. ");
            if(c.length<1 && settings.loadType==AudioClipLoadType.Streaming)
                result.Append("Try Decompress On Load for short, frequent effects. ");
            if(c.length>3 && settings.compressionFormat==AudioCompressionFormat.PCM)
                result.Append("Compare Vorbis for size. Keep PCM for precise loops. ");
            if(mobile && c.frequency>32000 && c.length<4)
                result.Append("Audition 32 kHz for mobile effects. ");
            return result.ToString();
        }

        internal static void Inspect(Sound s,List<string> issues)
        {
            string path=AssetDatabase.GetAssetPath(s);
            if(s.clips==null || s.clips.Length==0) { issues.Add(path+" • No source clips"); return; }
            var seen=new HashSet<AudioClip>();
            bool playable=false;
            for(int i=0;i<s.clips.Length;i++)
            {
                if(!s.clips[i]) issues.Add($"{path} • Missing variation {i+1}");
                else
                {
                    if(!seen.Add(s.clips[i])) issues.Add($"{path} • Repeated clip {s.clips[i].name}. Use weights instead.");
                    if(s.Weight(i)>0) playable=true;
                }
                if(s.processing==Processing.Baked && (s.baked==null || i>=s.baked.Length || !s.baked[i]))
                    issues.Add($"{path} • Missing baked variation {i+1}");
                if(s.NeedsMix && (s.prepared==null || i>=s.prepared.Length || !s.prepared[i]))
                    issues.Add($"{path} • Missing mix {i+1}. Save in Studio.");
            }
            if(!playable) issues.Add(path+" • No playable variation with positive weight");
            if(s.Cut && s.endSeconds<=s.startSeconds) issues.Add(path+" • The cut ends before it starts");
            foreach(var layer in s.layers) if(layer==null || !layer.clip) issues.Add(path+" • Missing layer");
            if(s.NeedsMix && PreparedAudio.Stamp(s)!=s.preparationVersion) issues.Add(path+" • Outdated mix. Rebuild in Studio.");
            if(s.processing==Processing.Baked && AudioRender.Stamp(s)!=s.bakeVersion) issues.Add(path+" • Outdated bake");
        }

        internal static string Scan(bool mobile,bool compareFiles)
        {
            var issues=new List<string>();
            var files=new Dictionary<string,string>();
            var recordings=new List<(long size,string path,string advice)>();
            long bytes=0;
            int sounds=0;
            string[] Find(string type)=>AssetDatabase.FindAssets("t:"+type,new[]{"Assets"});
            foreach(var guid in Find(typeof(Sound).FullName))
            {
                var sound=AssetDatabase.LoadAssetAtPath<Sound>(AssetDatabase.GUIDToAssetPath(guid));
                if(sound) { Inspect(sound,issues); sounds++; }
            }
            foreach(var guid in Find("Prefab"))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(!prefab) continue;
                foreach(var emitter in prefab.GetComponentsInChildren<AudioEmitter>(true))
                    if(!emitter.sound) issues.Add($"{path} • {emitter.name} has an unassigned emitter");
            }
            foreach(var guid in Find("SoundCatalog"))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                var catalog=AssetDatabase.LoadAssetAtPath<SoundCatalog>(path);
                if(catalog) foreach(var entry in catalog.entries)
                    if(!entry.sound) issues.Add($"{path} • Missing Sound for ID {entry.id}");
            }
            string[] ids=Find("AudioClip");
            try
            {
                using var sha=System.Security.Cryptography.SHA256.Create();
                for(int i=0;i<ids.Length;i++)
                {
                    string path=AssetDatabase.GUIDToAssetPath(ids[i]);
                    if(EditorUtility.DisplayCancelableProgressBar("SoundSmith • Library scan",path,(float)i/ids.Length))
                        return "Scan canceled. No files changed.";
                    var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if(!clip) { issues.Add(path+" • Unreadable recording"); continue; }
                    long size=DecodedBytes(clip);
                    bytes+=size;
                    recordings.Add((size,path,Advice(clip,mobile)));
                    if(!compareFiles || !File.Exists(path) || !(AssetImporter.GetAtPath(path) is AudioImporter)) continue;
                    using var input=File.OpenRead(path);
                    string hash=Convert.ToBase64String(sha.ComputeHash(input));
                    if(files.TryGetValue(hash,out var match)) issues.Add($"Identical files • {match} and {path}");
                    else files.Add(hash,path);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            recordings.Sort((a,b)=>b.size.CompareTo(a.size));
            var text=new StringBuilder();
            text.AppendLine($"{sounds} Sounds   /   {recordings.Count} recordings   /   {bytes/1048576d:N2} MiB decoded");
            text.AppendLine("Estimate for fully decoded 32-bit samples. Actual resident memory depends on load settings.");
            text.AppendLine().AppendLine($"Reference and duplicate findings   /   {issues.Count}");
            foreach(string issue in issues) text.AppendLine(issue);
            text.AppendLine().AppendLine(mobile?"Android import review":"PC import review");
            foreach(var c in recordings)
            {
                text.AppendLine($"{c.size/1048576d:N2} MiB   {c.path}");
                if(c.advice.Length>0) text.AppendLine(c.advice);
            }
            return text.ToString();
        }
    }

    public sealed partial class SoundSmithStudio
    {
        string auditReport="", stressReport="";
        bool mobileReview=true, compareFiles=true;
        Sound testSound;
        bool selectedTestSound;
        int requests=500;
        void InspectorPanel()
        {
            var log=Card(page,"Sound Inspector","Last 128 requests and steals, newest first. Times use the audio clock.");
            var row=Row(log);
            bool frozen=false;
            var toggle=new Toggle{text="Freeze list"};
            row.Add(toggle);
            toggle.RegisterValueChangedCallback(e=>frozen=e.newValue);
            var events=Text(log,"Waiting for playback…");
            int revision=-1;
            Btn(row,"Clear history",()=>{ PlaybackLog.Clear(); events.text="History cleared."; });
            var output=new StringBuilder();
            log.schedule.Execute(()=>{
                if(frozen || revision==PlaybackLog.Revision) return;
                revision=PlaybackLog.Revision;
                output.Clear();
                for(int i=0;i<PlaybackLog.Count;i++)
                {
                    var item=PlaybackLog.Latest(i);
                    var sound=EditorUtility.EntityIdToObject(item.sound) as Sound;
                    output.Append(item.time.ToString("F2")).Append(" s    ").Append(sound?sound.name:"—")
                        .Append("    /    ").Append(item.result);
                    if(item.voice>0) output.Append("    /    Voice ").Append(item.voice);
                    output.AppendLine();
                }
                events.text=output.Length==0?"Waiting for playback…":output.ToString();
            }).Every(300);
            var scroll=new ScrollView();
            scroll.style.maxHeight=220;
            events.style.flexShrink=0;
            events.style.whiteSpace=WhiteSpace.Normal;
            scroll.Add(events); log.Add(scroll);
        }
        void Diagnostics()
        {
            Heading("Diagnostics","Run checks when needed. Reports stay in the editor.");
            var scan=Card(page,"Library audit","Review saved Sounds, catalogs and recordings in Assets. Import suggestions leave source files and settings unchanged.");
            Check(scan,"Android profile",mobileReview,x=>mobileReview=x,"Turn off to review PC import settings.");
            Check(scan,"Compare file contents",compareFiles,x=>compareFiles=x,"Read each recording locally to find exact copies, even if renamed.");
            var row=Row(scan);
            var report=Text(scan,auditReport);
            var results=new ScrollView();
            results.style.maxHeight=320;
            report.style.flexShrink=0;
            results.Add(report); scan.Add(results);
            Btn(row,"Scan library",()=>{report.text=auditReport=AudioAudit.Scan(mobileReview,compareFiles);},primary:true);
            Btn(row,"Copy report",()=>EditorGUIUtility.systemCopyBuffer=auditReport);
            GeneratedFilesPanel();
            var stress=Card(page,"Stress test","Run a muted burst in Play Mode. A temporary pool uses the desktop profile without touching the game pool. This measures request handling, not device DSP load.");
            if(!selectedTestSound) testSound=asset;
            Asset(stress,"Saved sound",testSound,s=>{testSound=s;selectedTestSound=true;});
            Int(stress,"Requests",requests,10,2000,n=>requests=n);
            var summary=Text(stress,stressReport);
            Btn(stress,"Run burst",()=>summary.text=stressReport=Burst(testSound,config,requests),primary:true)
                .SetEnabled(Application.isPlaying);
            if(!Application.isPlaying) Text(stress,"Enter Play Mode to enable Run burst.");
        }
        internal static string Burst(Sound sound,SoundSmithSettings settings,int count)
        {
            if(!Application.isPlaying || !sound) throw new InvalidOperationException("Enter Play Mode and select a saved Sound.");
            var root=new GameObject("SoundSmith muted test"){hideFlags=HideFlags.HideAndDontSave};
            var pool=root.AddComponent<VoicePool>();
            try
            {
                pool.isolated=true;
                var budget=settings.Resolve(false).Limit(AudioSettings.GetConfiguration().numRealVoices,settings.headroom);
                pool.Setup(settings,budget);
                pool.Volume(AudioBus.Master,0);
                int accepted=0;
                var timer=System.Diagnostics.Stopwatch.StartNew();
                for(int i=0;i<count;i++) if(pool.Trigger(sound).IsValid) accepted++;
                timer.Stop();
                string hint=accepted==0?"Check source clips, positive weights, FX and reservations.":
                    pool.Throttled>0?"Review instance limits and cooldown before increasing the pool.":
                    pool.Dropped+pool.Stolen>0?"Check priorities, bake effects or space out simultaneous plays.":
                    "All requests fit the current profile.";
                return $"{count} requests in {timer.Elapsed.TotalMilliseconds:F2} ms   /   {accepted} accepted   /   peak {pool.Peak} of {budget.sources}\n"+
                    $"{pool.Stolen} stolen   /   {pool.Dropped} dropped   /   {pool.Throttled} throttled   /   {pool.Waiting} waiting   /   {count-accepted-pool.Dropped-pool.Throttled} invalid\n"+hint;
            }
            finally { pool.StopAll(); root.SetActive(false); Destroy(root); }
        }
    }
}
