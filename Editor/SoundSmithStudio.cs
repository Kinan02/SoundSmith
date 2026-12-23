using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace Kinan.SoundSmith.Editor
{
    /// <summary>Dockable authoring and monitoring surface. No runtime UI dependency.</summary>
    public sealed partial class SoundSmithStudio : EditorWindow
    {
        const string Pref="Kinan.SoundSmith.";
        const string ConfigPath="Assets/SoundSmith/Resources/SoundSmith.asset";
        static string WelcomeKey => Pref+"Setup."+Hash128.Compute(Application.dataPath);
        static bool Option(string key,bool fallback=true) => EditorPrefs.GetBool(Pref+key,fallback);
        static bool Advanced => Option("Advanced",false);
        static bool Tips => Option("Tips");
        [SerializeField] string tab="Library";
        [SerializeField] Sound asset, cue;
        [SerializeField] int variation;
        [SerializeField] bool original;
        SoundSmithSettings config;
        VisualElement frame,nav;
        ScrollView page;
        Label status;
        string folder;
        float playhead;
        bool playing, welcome;
        Button save,discard;
        AudioClip Clip => cue && cue.clips!=null && variation<cue.clips.Length ? cue.clips[variation] : null;

        [MenuItem("Window/SoundSmith/SoundSmith Studio")]
        public static SoundSmithStudio Open()
        {
            var w=GetWindow<SoundSmithStudio>("SoundSmith Studio");
            w.minSize=new Vector2(460,380);
            return w;
        }
        [MenuItem("Assets/SoundSmith/Open in Studio",true)]
        static bool ValidAsset()=>Selection.activeObject is Sound || Selection.activeObject is AudioClip;
        [MenuItem("Assets/SoundSmith/Open in Studio")]
        static void FromAsset()
        {
            var w=Open();
            w.welcome=false;
            if(Selection.activeObject is Sound selected) w.SelectSound(selected);
            else w.NewSound((AudioClip)Selection.activeObject);
        }
        [InitializeOnLoadMethod]
        static void FirstTime()
        {
            if(Application.isBatchMode || EditorPrefs.HasKey(WelcomeKey)) return;
            EditorApplication.delayCall+=()=>{
                if(EditorApplication.isPlayingOrWillChangePlaymode || EditorPrefs.HasKey(WelcomeKey)) return;
                EditorPrefs.SetBool(WelcomeKey,true);
                var w=Open(); w.welcome=true; w.Build();
            };
        }

        void OnEnable()
        {
            foreach(var key in new[]{"Tips","Advanced","Cursor","Motion"})
            {
                string previous="Kinan.AudioKit."+key;
                if(!EditorPrefs.HasKey(Pref+key) && EditorPrefs.HasKey(previous))
                    EditorPrefs.SetBool(Pref+key,EditorPrefs.GetBool(previous));
            }
            Undo.undoRedoPerformed+=UndoRefresh;
            EditorApplication.projectChanged+=ProjectChanged;
            EditorApplication.playModeStateChanged+=Mode;
            SoundUses.Changed+=UsesChanged;
        }
        void UndoRefresh()
        {
            RestoreAfterUndo();
            if(playing && cue && Clip) Safe(Preview);
            else if(cue) playhead=cue.startSeconds;
            SyncPreview();
            RebuildInPlace();
        }
        void Mode(PlayModeStateChange state)
        {
            Stop();
            if(state==PlayModeStateChange.EnteredPlayMode || state==PlayModeStateChange.EnteredEditMode) Build();
        }
        void ProjectChanged()
        {
            if(!asset && cue) Begin(null);
            if(tab=="Library" && !welcome && page!=null && !playing) RebuildInPlace();
        }
        void OnDestroy() { ReleasePrevious(); if(cue && !EditorUtility.IsPersistent(cue)) DestroyImmediate(cue); }
        void OnDisable()
        {
            Undo.undoRedoPerformed-=UndoRefresh;
            EditorApplication.projectChanged-=ProjectChanged;
            EditorApplication.playModeStateChanged-=Mode;
            SoundUses.Changed-=UsesChanged;
            Stop();
            Audition.ClearCache();
            if(Application.isPlaying && asset) SoundSmithAudio.RefreshSound(asset);
            StudioPointer.Release();
            if(config && !AssetDatabase.Contains(config)) DestroyImmediate(config);
        }
        public void CreateGUI()
        {
            folder=Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this))).Replace('\\','/');
            rootVisualElement.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(folder+"/Studio.uss"));
            rootVisualElement.RegisterCallback<KeyDownEvent>(Keys);
            if(asset && !cue) Begin(asset);
            Build();
        }
        void Keys(KeyDownEvent e)
        {
            if(e.actionKey && e.keyCode==KeyCode.S && cue && hasUnsavedChanges)
            {
                Safe(SaveChanges); e.StopPropagation(); return;
            }
            if(e.keyCode==KeyCode.F1) { Go("Help"); e.StopPropagation(); return; }
            if(e.keyCode!=KeyCode.Space || tab!="Designer" || e.target is not VisualElement el) return;
            if(el is Button || el.GetFirstAncestorOfType<TextField>()!=null ||
                el.GetFirstAncestorOfType<FloatField>()!=null || el.GetFirstAncestorOfType<Toggle>()!=null) return;
            if(playing) Stop(); else Safe(Preview);
            e.StopPropagation();
        }
        void LoadConfig()
        {
            if(config) return;
            config=AssetDatabase.LoadAssetAtPath<SoundSmithSettings>(ConfigPath);
            if(!config) config=CreateInstance<SoundSmithSettings>();
        }
        void SaveConfig()
        {
            if(!AssetDatabase.Contains(config))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                AssetDatabase.Refresh();
                AssetDatabase.CreateAsset(config,ConfigPath);
            }
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
            Notice("Saved for the next initialization. Existing playback keeps its pool.");
        }
        void Config(Action apply)
        {
            Undo.RecordObject(config,"SoundSmith settings"); apply(); SaveConfig();
        }
        void Go(string next)
        {
            if(remaining>0 && next!="Designer") Stop();
            if(next!="Library" && next!="Designer") { Stop(); Audition.ClearCache(); }
            tab=next; welcome=false; Build();
        }
        void Build()
        {
            if(string.IsNullOrEmpty(folder)) return;
            LoadConfig();
            if((tab=="Multiplayer"&&!config.multiplayer)||(tab=="Rights"&&!Rights.Enabled)) tab="Overview";
            currentWave=null; startField=endField=null; cutLength=null; currentTime=null; currentStop=null; library=null;
            rootVisualElement.Clear();
            frame=Box(rootVisualElement,"kit");
            frame.name="studio";
            frame.AddToClassList("skin-"+Skin);
            frame.EnableInClassList("motion",Option("Motion"));
            frame.RegisterCallback<GeometryChangedEvent>(e=>frame.EnableInClassList("narrow",e.newRect.width<760));
            if(Option("Cursor")) StudioPointer.Apply(frame);
            var header=Row(frame); header.AddToClassList("top");
            var mark=Box(header,"mark");
            mark.generateVisualContent+=ctx=>{
                var p=ctx.painter2D; p.lineWidth=3; p.strokeColor=Dial.Gold; p.lineCap=LineCap.Round;
                for(int i=0;i<5;i++)
                {
                    float h=i==2?10:i==1?6:i==3?7:2;
                    p.BeginPath(); p.MoveTo(new Vector2(5+i*4,11-h*.78f)); p.LineTo(new Vector2(5+i*4,11)); p.Stroke();
                }
                p.fillColor=Dial.Gold;
                p.BeginPath();
                p.MoveTo(new Vector2(0,14)); p.LineTo(new Vector2(27,14));
                p.LineTo(new Vector2(20,19)); p.LineTo(new Vector2(18,19));
                p.LineTo(new Vector2(18,22)); p.LineTo(new Vector2(22,25));
                p.LineTo(new Vector2(7,25)); p.LineTo(new Vector2(11,22));
                p.LineTo(new Vector2(11,19)); p.LineTo(new Vector2(6,19)); p.ClosePath(); p.Fill();
            };
            Text(header,"SoundSmith","brand");
            Text(header,"STUDIO","wordmark");
            Space(header);
            if(!welcome)
            {
                Themes(header);
                Btn(header,Advanced?"Advanced":"Basic",()=>ToggleOption("Advanced",!Advanced),
                    "Switch between essential and advanced controls. Values are preserved.");
                Btn(header,"Settings",()=>Go("Settings"));
            }
            if(!welcome)
            {
                nav=Row(frame); nav.AddToClassList("tabs");
                Link("Library"); Link("Designer"); Link("Mixer");
                var more=new ToolbarMenu{text=tab=="Performance"||tab=="Monitor"||tab=="Diagnostics"||tab=="Help"||tab=="Overview"?tab:"More"};
                void Item(string item)=>more.menu.AppendAction(item,_=>Go(item));
                Item("Overview"); Item("Performance"); Item("Monitor"); Item("Diagnostics");
                if(config.multiplayer) Link("Multiplayer");
                if(Rights.Enabled) Link("Rights");
                Item("Settings"); Item("Help");
                nav.Add(more);
            }
            var body=Box(frame,"body");
            page=new ScrollView(); page.AddToClassList("page"); body.Add(page);
            var foot=Row(frame); foot.AddToClassList("footer");
            status=Text(foot,"Ready","status");
            Btn(foot,"F1 for help",()=>Go("Help")).AddToClassList("help");
            save=discard=null;
            if(!welcome && ((asset && tab=="Designer") || tab=="Library"))
            {
                discard=Btn(foot,"Discard",DiscardChanges,"Restore the saved settings. Undo restores discarded edits.");
                discard.name="discard"; discard.AddToClassList("discard");
                save=Btn(foot,"Save",SaveChanges,"Save this Sound (Ctrl/Cmd + S).",true);
                save.name="save";
            }
            RefreshDirty();
            if(welcome) { Welcome(); return; }
            switch(tab)
            {
                case "Designer": Designer(); break;
                case "Library": Library(); break;
                case "Mixer": Mixer(); break;
                case "Performance": Performance(); break;
                case "Monitor": Monitor(); break;
                case "Diagnostics": Diagnostics(); break;
                case "Settings": Settings(); break;
                case "Multiplayer": Multiplayer(); break;
                case "Rights": Rights.Draw(this,page); break;
                case "Help": Help(); break;
                default: Overview(); break;
            }
        }
        void Link(string name)
        {
            var b=Btn(nav,name=="Library"?"Sound Library":name=="Designer"?"Sound Designer":name,()=>Go(name));
            b.EnableInClassList("chosen",name==tab);
        }
        internal void Notice(string msg) { if(status!=null) { status.text=msg; status.tooltip=msg; } }
        internal void Safe(Action action)
        {
            try { action(); }
            catch(Exception e) { Notice(e.GetBaseException().Message); }
        }
        internal static VisualElement Box(VisualElement parent,string cls)
        {
            var e=new VisualElement(); e.AddToClassList(cls); parent.Add(e); return e;
        }
        internal static VisualElement Row(VisualElement parent) => Box(parent,"row");
        static void Space(VisualElement parent) => Box(parent,"space").style.flexGrow=1;
        internal static Label Text(VisualElement p,string text,string cls="muted")
        {
            var l=new Label(text); l.AddToClassList(cls); p.Add(l); return l;
        }
        internal static VisualElement Card(VisualElement p,string title,string hint="")
        {
            var box=Box(p,"card");
            Text(box,title,"card-title");
            if(hint!="") Text(box,hint);
            return box;
        }
        internal void Heading(string title,string hint) { Text(page,title,"title"); Text(page,hint); }
        internal Button Btn(VisualElement p,string text,Action action,string tip="",bool primary=false)
        {
            var b=new Button(()=>Safe(action)){text=text,tooltip=Tips?(tip==""?text:tip):""};
            if(primary) b.AddToClassList("primary");
            p.Add(b); return b;
        }
        internal static Toggle Check(VisualElement p,string title,bool initial,Action<bool> apply,string tip)
        {
            var t=new Toggle(title){value=initial,tooltip=Tips?tip:""};
            t.RegisterValueChangedCallback(e=>apply(e.newValue)); p.Add(t); return t;
        }
        static EnumField Choice(VisualElement p,string title,Enum value,Action<Enum> apply,string tip)
        {
            var field=new EnumField(title,value){tooltip=Tips?tip:""};
            field.RegisterValueChangedCallback(e=>apply(e.newValue)); p.Add(field); return field;
        }
        static ObjectField Asset<T>(VisualElement p,string label,T value,Action<T> change) where T:Object
        {
            var field=new ObjectField(label){value=value,objectType=typeof(T),allowSceneObjects=false,
                tooltip=Tips?"Drag a "+typeof(T).Name+" here or choose one with the circle.":""};
            field.RegisterValueChangedCallback(e=>change((T)e.newValue)); p.Add(field); return field;
        }
        void Overview()
        {
            Heading("Your audio workspace","Pick a clip, shape its sound and hear it in the game.");
            var create=Card(page,"01    Create your first sound","Select an AudioClip in the Project window or drag it into the library.");
            var line=Row(create);
            Btn(line,"Open library",()=>Go("Library"),primary:true); Btn(line,"New sound",()=>NewSound(Selection.activeObject as AudioClip));
            var mix=Card(page,"02    Set the budget","Choose a profile for each platform and check how many sounds can play together.");
            Btn(mix,"Configure performance",()=>Go("Performance"));
            var game=Card(page,"03    Play in your scene","Drag a Sound from the Project window onto an object in the Hierarchy. Set Play as to 2D for menus and music.");
            Btn(game,"Quick guide",()=>Go("Help"));
            if(AudioSettings.GetConfiguration().numRealVoices==0) Text(page,"Check Unity project audio settings before playback.");
        }
        void Welcome()
        {
            Heading("Welcome to SoundSmith","Start with a profile. You can change these choices later in Settings.");
            bool shared=AssetDatabase.Contains(config);
            var setup=Card(page,"Performance profiles",shared?"Your team already saved these. Changing them here changes them for everyone.":
                "Pick a starting budget for each platform or skip to keep these defaults.");
            QualityTier mobile=config.mobile,desktop=config.desktop;
            Choice(setup,"Mobile",mobile,e=>mobile=(QualityTier)e,"Used on Android and iOS. Mobile Balanced preallocates up to 24 voices.").name="welcome-mobile";
            Choice(setup,"Desktop",desktop,e=>desktop=(QualityTier)e,"Used on Windows, macOS and Linux. PC Balanced preallocates up to 48 voices.").name="welcome-desktop";
            bool network=config.multiplayer,rights=Rights.Enabled;
            var options=Card(page,"Optional features","You can create and ship a game with both features off.");
            Check(options,"Multiplayer",network,b=>network=b,"Enable transport-neutral sound events.");
            Check(options,"Audio rights checker",rights,b=>rights=b,"Enable manual local review. Online lookup stays separate.");
            bool tips=Tips,cursor=Option("Cursor"),motion=Option("Motion"),advanced=Advanced;
            var prefs=Card(page,"Editor experience");
            Check(prefs,"Contextual tooltips",tips,b=>tips=b,"Hover to learn.");
            Check(prefs,"SoundSmith cursor",cursor,b=>cursor=b,"Only inside Studio.");
            Check(prefs,"Interface animations",motion,b=>motion=b,"Smooth button transitions.");
            Check(prefs,"Advanced controls",advanced,b=>advanced=b,"Reveal more parameters.");
            var row=Row(page);
            Btn(row,"Skip",()=>Go("Overview"));
            Btn(row,"Get started",()=>{
                ApplyWelcome(mobile,desktop,network);
                Rights.Enabled=rights;
                EditorPrefs.SetBool(Pref+"Tips",tips); EditorPrefs.SetBool(Pref+"Advanced",advanced);
                EditorPrefs.SetBool(Pref+"Cursor",cursor); EditorPrefs.SetBool(Pref+"Motion",motion);
                SoundSmithToolbar.Refresh();
                Go("Overview");
            },primary:true);
        }
        // A teammate opening the project for the first time must not rewrite shared settings by accident.
        void ApplyWelcome(QualityTier mobile,QualityTier desktop,bool network)
        {
            if(AssetDatabase.Contains(config) && config.mobile==mobile && config.desktop==desktop && config.multiplayer==network) return;
            Config(()=>{config.mobile=mobile; config.desktop=desktop; config.multiplayer=network;});
        }
        void ToggleOption(string key,bool value)
        {
            EditorPrefs.SetBool(Pref+key,value); SoundSmithToolbar.Refresh(); Build();
        }
        internal enum Palette { Day, Dark, Burgundy, Lagoon }
        internal static Palette Skin => (Palette)Mathf.Clamp(EditorPrefs.GetInt(Pref+"Theme",1),0,3);
        void Themes(VisualElement parent)
        {
            var picker=new EnumField(Skin){tooltip=Tips?"Studio color theme on this computer":""};
            picker.AddToClassList("palette");
            picker.RegisterValueChangedCallback(e=>{
                EditorPrefs.SetInt(Pref+"Theme",(int)(Palette)e.newValue);
                SoundSmithToolbar.Refresh();
                StudioPointer.Release();
                RebuildInPlace();
            });
            parent.Add(picker);
        }
        void Settings()
        {
            Heading("Settings","Personal preferences stay on this computer. Project features are shared with your team.");
            var p=Card(page,"Editor experience");
            Themes(p);
            var search=new TextField("Find a setting"); p.Add(search);
            Check(p,"Contextual tooltips",Tips,b=>ToggleOption("Tips",b),"Hover over a control for guidance.");
            Check(p,"SoundSmith cursor",Option("Cursor"),b=>ToggleOption("Cursor",b),"Use an amber pointer inside SoundSmith Studio.");
            Check(p,"Interface animations",Option("Motion"),b=>ToggleOption("Motion",b),"Animate button color changes.");
            Check(p,"Advanced controls",Advanced,b=>ToggleOption("Advanced",b),"Show filters, room shaping and playback rules.");
            ToolbarSettings();
            var shared=Card(page,"Project features","Changes to runtime services take effect on the next initialization.");
            Check(shared,"Multiplayer",config.multiplayer,b=>{ Config(()=>config.multiplayer=b); Build(); },"Show network tools and enable event tracking.");
            Check(shared,"Audio rights checker",Rights.Enabled,b=>{Rights.Enabled=b; Build();},"Manual local review only. Existing records are preserved.");
            Check(shared,"Console warnings",config.warnings,b=>Config(()=>config.warnings=b),"Explain missing Sounds, clips and other setup mistakes in the editor and development builds.");
            if(Rights.Enabled) Check(shared,"Online recognition",Rights.Online,b=>Rights.Online=b,"Allow confirmation prompts for individual AudD lookups.");
            search.RegisterValueChangedCallback(e=>page.Query<Toggle>().ForEach(t=>t.style.display=
                (t.label??t.text??"").IndexOf(e.newValue,StringComparison.OrdinalIgnoreCase)>=0 ? DisplayStyle.Flex : DisplayStyle.None));
            Btn(page,"Performance profiles",()=>Go("Performance"));
            Btn(page,"Reopen welcome",()=>{welcome=true; Build();});
        }
        void Help()
        {
            Heading("Quick guide","F1 opens this page. Hover over controls for tips.");
            Card(page,"Put a sound on an object","Drag a Sound from the Project window onto an object in the Hierarchy, or press Attach in the Library. Choose in the Inspector when it plays, whether it is 3D or 2D and whether it uses a shared or its own voice.");
            Card(page,"Play a sound","Drag an AudioClip into Library. Assign the created sound to an Audio Emitter and press Play. A camera with one Audio Listener must be active. If silent, uncheck Disable Unity Audio in Project Settings.");
            Card(page,"Pitch movement","Enable Pitch movement in Playback. Choose One Way, Back and Forth or Random Glide. Try From 0.8, To 1.2 and one second per move. Press B Edited to listen.");
            Card(page,"Ambience and other loops","Loops start when the player comes into range, pause their place when the pool is busy and resume on their own. Monitor lists the ones that are waiting.");
            Card(page,"Troubleshooting","Open More → Monitor to see playback decisions. More → Diagnostics checks saved files or runs a muted burst in Play Mode.");
            Card(page,"Edit a sound","Drag a knob up or down. Hold Shift for precision, double-click to reset or type a value. Ctrl/Cmd + Z undoes changes. Space toggles preview in Designer.");
            Card(page,"Listen from anywhere","Click the waveform to seek. Drag the handles at both ends, or press Set Start and Set End, to play only a part. Save to use it in the game. Your recording is never changed.");
            Card(page,"Choose a mode","Dry skips EQ and reverb. Live uses a limited effect slot. Bake renders new WAVs into your Assets. Keep the originals for editing.");
            Btn(page,"Open illustrated manual",()=>{
                string path=folder;
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(folder+"/SoundSmithStudio.cs");
                if(package!=null) path=Path.Combine(package.resolvedPath,"Documentation~");
                else path=Path.GetFullPath(folder+"/../Documentation");
                EditorUtility.OpenWithDefaultApp(Path.Combine(path,"Guide.md"));
            });
        }
    }
}
