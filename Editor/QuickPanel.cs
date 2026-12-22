using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using static Kinan.SoundSmith.Editor.SoundSmithStudio;

namespace Kinan.SoundSmith.Editor
{
    internal static class RecentSounds
    {
        internal static string Key=>"Kinan.SoundSmith.Recent."+Hash128.Compute(Application.dataPath);
        internal static void Record(Sound sound)
        {
            if(Application.isBatchMode || !sound || !SoundSmithToolbar.Pref("ToolbarRecent")) return;
            string path=AssetDatabase.GetAssetPath(sound);
            if(string.IsNullOrEmpty(path)) return;
            string id=AssetDatabase.AssetPathToGUID(path);
            if(string.IsNullOrEmpty(id)) return;
            string[] old=EditorPrefs.GetString(Key,"").Split(',');
            var ids=new List<string>{id};
            foreach(var value in old)
                if(ids.Count<3 && value.Length==32 && !ids.Contains(value)) ids.Add(value);
            EditorPrefs.SetString(Key,string.Join(",",ids));
        }
        internal static IEnumerable<Sound> Load()
        {
            if(!SoundSmithToolbar.Pref("ToolbarRecent")) yield break;
            foreach(string id in EditorPrefs.GetString(Key,"").Split(','))
            {
                if(id.Length!=32) continue;
                string path=AssetDatabase.GUIDToAssetPath(id);
                if(string.IsNullOrEmpty(path)) continue;
                var sound=AssetDatabase.LoadAssetAtPath<Sound>(path);
                if(sound) yield return sound;
            }
        }
    }

    internal sealed class QuickPanel : PopupWindowContent
    {
        readonly Sound[] recent;
        readonly bool live;
        VisualElement root;
        Label status;
        Button current;
        IVisualElementScheduledItem pump;
        uint seed=SoundDesign.Scramble(unchecked((uint)DateTime.UtcNow.Ticks));

        internal QuickPanel() : this(EditorApplication.isPlaying) {}
        internal QuickPanel(bool playing)
        {
            live=playing;
            recent=live ? Array.Empty<Sound>() : RecentSounds.Load().ToArray();
        }
        public override Vector2 GetWindowSize()=>new Vector2(338,live?242:198+Math.Max(1,recent.Length)*38);
        public override void OnOpen()=>EditorApplication.playModeStateChanged+=Mode;
        void Mode(PlayModeStateChange _){ if(editorWindow) editorWindow.Close(); }
        public override void OnClose()
        {
            EditorApplication.playModeStateChanged-=Mode;
            StopPreview();
        }
        void StopPreview()
        {
            pump?.Pause();
            if(current==null) return;
            current.text="▶";
            current=null;
            Audition.ClearCache();
        }
        void Navigate(Action<SoundSmithStudio> go)
        {
            StopPreview();
            if(editorWindow) editorWindow.Close();
            SoundSmithToolbar.AfterEvent(()=>{
                var studio=SoundSmithStudio.Open();
                studio.Focus();
                studio.Safe(()=>go(studio));
            });
        }
        Button ActionButton(VisualElement parent,string label,Action action,string tip)
        {
            var b=new Button(action){text=label,tooltip=SoundSmithToolbar.Pref("Tips")?tip:""};
            parent.Add(b);
            return b;
        }
        void Preview(Sound sound,Button control)
        {
            bool stopping=control==current;
            StopPreview();
            if(stopping || !sound) {status.text="Preview stopped"; return;}
            try
            {
                SoundSmithStudio.EndStudioPreview();
                int index=SoundDesign.Pick(sound,SoundDesign.Next(ref seed),null);
                if(index<0) {status.text="Add a clip with positive weight first.";return;}
                current=control;
                current.text="■";
                Audition.Play(sound,false,index,sound.startSeconds,seed,true);
                status.text="Playing   /   "+sound.name;
                pump.Resume();
            }
            catch(Exception e) { StopPreview(); status.text=e.GetBaseException().Message; }
        }
        void Pump()
        {
            try
            {
                Audition.Pump();
                if(Audition.Playing && !Audition.Finished) return;
                StopPreview(); status.text="Ready";
            }
            catch(Exception e) {StopPreview();status.text=e.GetBaseException().Message;}
        }
        public override VisualElement CreateGUI()
        {
            root=new VisualElement{name="ss-quick"};
            var sheet=SoundSmithToolbar.Sheet;
            if(sheet) root.styleSheets.Add(sheet);
            root.style.minHeight=GetWindowSize().y-2;
            root.AddToClassList("kit");
            root.AddToClassList("skin-"+SoundSmithToolbar.Theme);
            root.EnableInClassList("motion",SoundSmithToolbar.Pref("Motion"));
            root.RegisterCallback<KeyDownEvent>(e=>{
                if(e.keyCode!=KeyCode.Escape) return;
                e.StopPropagation();
                if(editorWindow) editorWindow.Close();
            },TrickleDown.TrickleDown);
            var heading=Row(root);
            Text(heading,live?"Audio monitor":recent.Length>0?"Recent sounds":"SoundSmith","card-title").style.flexGrow=1;
            Text(heading,live?"PLAY MODE":"EDIT MODE","pill");
            var body=Box(root,"ss-list");
            if(live) Live(body); else Edit(body);
            var links=Row(root);
            void Link(string title,string tab)=>ActionButton(links,title,()=>Navigate(w=>w.NavigateTo(tab)),"Open "+title+" in Studio").style.flexGrow=1;
            if(live) Link("Monitor","Monitor"); else Link("Sound Library","Library");
            Link("Mixer","Mixer"); Link("Settings","Settings");
            if(!live) ActionButton(root,"+  Create New Sound",()=>Navigate(w=>w.CreateFromToolbar()),"Create an empty Sound in the Designer.");
            ActionButton(root,"Open Studio   ↗",()=>Navigate(w=>{}),"Focus the full SoundSmith Studio window.").AddToClassList("primary");
            status=Text(root,live?"Session totals   /   Open Monitor for details":"Drop MP3 or WAV on the toolbar button.","ss-caption");
            return root;
        }
        void Edit(VisualElement body)
        {
            pump=body.schedule.Execute(Pump).Every(20);
            pump.Pause();
            if(recent.Length==0)
            {
                Text(body,SoundSmithToolbar.Pref("ToolbarRecent")?"Open a Sound to see it here.":"Recent sounds are hidden in Settings.","muted");
                return;
            }
            foreach(var sound in recent)
            {
                var line=Row(body);
                Button play=null;
                play=ActionButton(line,"▶",()=>Preview(sound,play),"Play or stop one edited take from the saved Sound.");
                play.AddToClassList("ss-listen");
                var name=ActionButton(line,sound.name,()=>Navigate(w=>w.EditFromToolbar(sound)),AssetDatabase.GetAssetPath(sound));
                name.AddToClassList("ss-name");
                var clip=sound.clips?.FirstOrDefault(c=>c);
                play.SetEnabled(clip);
                Text(line,clip?$"{clip.length:0.#} s":"Empty","muted");
            }
        }
        static void Live(VisualElement body)
        {
            var top=Row(body);
            var active=Text(top,"","card-title"); active.style.flexGrow=1;
            var peak=Text(top,"","pill");
            var meter=Box(body,"meter");
            var fill=Box(meter,"ss-fill");
            var fx=Text(body,"");
            var issues=Text(body,"");
            void UpdateStats()
            {
                var budget=SoundSmithAudio.Capacity;
                active.text=SoundSmithAudio.Initialized?$"{SoundSmithAudio.Active} / {budget.sources} voices":"Waiting for playback";
                peak.text=$"Peak {SoundSmithAudio.Peak}";
                fill.style.width=Length.Percent(100f*SoundSmithAudio.Active/Math.Max(1,budget.sources));
                fx.text=$"Live FX   {SoundSmithAudio.LiveEffects} / {budget.effects}";
                issues.text=$"Dropped   {SoundSmithAudio.Dropped}         Stolen   {SoundSmithAudio.Stolen}         Waiting   {SoundSmithAudio.Waiting}";
            }
            UpdateStats();
            body.schedule.Execute(UpdateStats).Every(250);
        }
    }

    public sealed partial class SoundSmithStudio
    {
        internal void NavigateTo(string destination)=>Go(destination);
        internal void EditFromToolbar(Sound sound) { if(sound) SelectSound(sound); }
        internal void CreateFromToolbar()=>NewSound(null);
        internal static void EndStudioPreview()
        {
            foreach(var w in Resources.FindObjectsOfTypeAll<SoundSmithStudio>())
                if(w.playing) w.Stop();
        }
    }
}
