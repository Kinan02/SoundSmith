using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;
using static Kinan.SoundSmith.Editor.SoundSmithStudio;

namespace Kinan.SoundSmith.Editor
{
    [FilePath("ProjectSettings/SoundSmithReview.asset",FilePathAttribute.Location.ProjectFolder)]
    internal sealed class Rights : ScriptableSingleton<Rights>
    {
        [Serializable] internal sealed class Record
        {
            public string guid, path, owner, license, proof, attribution, result, reviewedHash, recognitionHash;
            public bool needsCredit;
            public bool Missing => string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(license)
                || string.IsNullOrWhiteSpace(proof) || (needsCredit && string.IsNullOrWhiteSpace(attribution));
            public string State => !File.Exists(path) ? "Missing file" :
                reviewedHash!=AssetDatabase.GetAssetDependencyHash(path).ToString() ? "Review changes" :
                Missing ? "Missing evidence" : "Recorded";
        }
        [SerializeField] bool enabledReview;
        [SerializeField] List<Record> records=new List<Record>();
        static string OnlineKey=>"Kinan.SoundSmith.AudD."+Hash128.Compute(Application.dataPath);
        internal static bool Enabled
        {
            get=>instance.enabledReview;
            set
            {
                if(value==Enabled) return;
                instance.enabledReview=value; instance.Save(true);
                if(!value) Online=false;
            }
        }
        internal static bool Online
        {
            get=>Enabled && EditorPrefs.GetBool(OnlineKey,false);
            set {EditorPrefs.SetBool(OnlineKey,value && Enabled); if(!value) Cancel();}
        }
        void Store()=>Save(true);
        static void Scan()
        {
            if(!Enabled) return;
            var known=instance.records.ToDictionary(x=>x.guid);
            foreach(string id in AssetDatabase.FindAssets("t:AudioClip",new[]{"Assets"}))
            {
                if(!known.TryGetValue(id,out var r))
                {
                    r=new Record {guid=id}; instance.records.Add(r);
                }
                r.path=AssetDatabase.GUIDToAssetPath(id);
            }
            instance.Store();
        }
        static void Export(bool credits)
        {
            if(!Enabled) return;
            string file=EditorUtility.SaveFilePanel("Export review","",credits?"Audio Credits":"Audio Review","md");
            if(file=="") return;
            var text=new StringBuilder(credits?"# Audio credits\n":"# Audio review\n\nManual inventory of Assets. Evidence and matches require human review. External and downloaded content may be absent.\n");
            foreach(var r in instance.records)
            {
                if(credits)
                {
                    if(r.needsCredit) text.AppendLine("\n"+(string.IsNullOrWhiteSpace(r.attribution)?"[Missing attribution for "+r.path+"]":r.attribution));
                }
                else text.AppendLine($"\n## {r.path}\n\n- {r.State}\n- Owner {r.owner}\n- License {r.license}\n- Evidence {r.proof}\n- Attribution required {r.needsCredit}\n- Credit {r.attribution}\n- Recognition {r.result} {MatchState(r)}");
            }
            File.WriteAllText(file,text.ToString());
        }
        static string MatchState(Record r)=>string.IsNullOrEmpty(r.result)?"":!File.Exists(r.path) ||
            r.recognitionHash!=AssetDatabase.GetAssetDependencyHash(r.path).ToString()?"(outdated)":"";
        static void Field(VisualElement p,string name,string value,Action<string> change)
        {
            var f=new TextField(name){value=value??"",isDelayed=true};
            f.RegisterValueChangedCallback(e=>{change(e.newValue); instance.Store();}); p.Add(f);
        }
        internal static void Draw(SoundSmithStudio studio,VisualElement page)
        {
            if(!Enabled) return;
            studio.Heading("Audio rights","Optional local inventory. A match does not prove infringement. No match does not establish permission. Review your licenses independently.");
            var tools=Row(page);
            var results=Box(page,"records");
            string filter=""; int offset=0;
            void List()
            {
                results.Clear();
                var records=instance.records.Where(r=>r.path.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                Text(results,$"{records.Length} records    /    {records.Count(r=>r.Missing)} with missing evidence. Scan includes Assets, even unused files.");
                var pages=Row(results);
                if(offset>0) studio.Btn(pages,"Previous",()=>{offset-=20; List();});
                if(offset+20<records.Length) studio.Btn(pages,"Next",()=>{offset+=20; List();});
                foreach(var r in records.Skip(offset).Take(20))
                {
                    var shell=Box(results,"card");
                    var f=new Foldout {text=Path.GetFileName(r.path)+"    /    "+r.State,value=false};
                    shell.Add(f);
                    Text(f,r.path);
                    Field(f,"Owner",r.owner,x=>r.owner=x);
                    Field(f,"License",r.license,x=>r.license=x);
                    Field(f,"Evidence reference",r.proof,x=>r.proof=x);
                    Check(f,"Credit required",r.needsCredit,x=>{r.needsCredit=x;instance.Store();},"Include in the credits export.");
                    Field(f,"Credit line",r.attribution,x=>r.attribution=x);
                    studio.Btn(f,"Record review",()=>{r.reviewedHash=AssetDatabase.GetAssetDependencyHash(r.path).ToString(); instance.Store(); List();});
                    if(!string.IsNullOrEmpty(r.result)) Text(f,r.result+" "+MatchState(r));
                    if(Online) studio.Btn(f,"Recognize music…",()=>Recognize(r,studio,List));
                }
            }
            studio.Btn(tools,"Scan Assets",()=>{Scan();offset=0;List();},"Manual local scan only.",true);
            studio.Btn(tools,"Export review",()=>Export(false));
            studio.Btn(tools,"Export credits",()=>Export(true));
            if(Online) studio.Btn(tools,"Cancel lookup",Cancel);
            var query=new TextField("Filter paths");
            query.RegisterValueChangedCallback(e=>{filter=e.newValue;offset=0;List();});
            page.Insert(page.IndexOf(results),query);
            List();
        }

        [Serializable] sealed class Reply { public string status=""; public Song result=null; }
        [Serializable] sealed class Song { public string artist="",title=""; }
        static UnityWebRequest pending;
        static void Cancel()
        {
            var request=pending; pending=null;
            request?.Abort();
        }
        static void Recognize(Record r,SoundSmithStudio studio,Action refresh)
        {
            if(!Online || pending!=null) return;
            string key=Environment.GetEnvironmentVariable("AUDD_API_TOKEN");
            if(string.IsNullOrWhiteSpace(key)) {studio.Notice("Set AUDD_API_TOKEN in the editor process environment and restart Unity. Never commit your token.");return;}
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(r.path);
            if(!clip) return;
            string hash=AssetDatabase.GetAssetDependencyHash(r.path).ToString();
            float seconds=Mathf.Min(10,clip.length);
            if(!EditorUtility.DisplayDialog("Send one excerpt to AudD?",
                $"{r.path}\n\nUpload the first {seconds:0.##} seconds to api.audd.io for music recognition. One request may incur charges on your account. Only submit material you have permission to share. Results cannot establish licensing rights.","Send excerpt","Cancel")) return;
            if(!Online) return;
            var excerpt=AudioRender.Read(clip,0,clip.frequency*10);
            var form=new WWWForm();
            form.AddField("api_token",key);
            form.AddBinaryData("file",AudioRender.Wav(excerpt,clip.channels,clip.frequency),"excerpt.wav","audio/wav");
            var req=UnityWebRequest.Post("https://api.audd.io/",form);
            req.redirectLimit=0; req.timeout=25;
            studio.Notice("Checking selected excerpt…");
            pending=req;
            AssemblyReloadEvents.beforeAssemblyReload+=Cancel;
            req.SendWebRequest().completed+=_=>{
                try
                {
                    if(pending!=req || !Online) return;
                    if(req.result!=UnityWebRequest.Result.Success)
                    { if(studio) studio.Notice("Lookup failed. Check connectivity, quota and credentials. No retry was sent.");return; }
                    var reply=JsonUtility.FromJson<Reply>(req.downloadHandler.text);
                    if(reply==null || reply.status!="success") { if(studio) studio.Notice("AudD returned an error. Check account limits and credentials."); return; }
                    r.result=reply.result==null?"No catalog match":"Possible match — "+reply.result.artist+" / "+reply.result.title;
                    r.recognitionHash=hash; instance.Store();
                    if(studio) {studio.Notice(r.result);refresh();}
                }
                catch(Exception) { if(studio) studio.Notice("Response unreadable. Review remains unchanged."); }
                finally
                {
                    if(pending==req) pending=null;
                    AssemblyReloadEvents.beforeAssemblyReload-=Cancel;
                    req.Dispose();
                }
            };
        }
    }
}
