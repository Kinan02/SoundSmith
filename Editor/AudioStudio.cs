using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace Kinan.AudioKit.Editor
{
    /// <summary>Dockable authoring and monitoring surface. No runtime UI dependency.</summary>
    public sealed partial class AudioStudio : EditorWindow
    {
        const string Pref="Kinan.AudioKit.";
        const string ConfigPath="Assets/KinanAudioKit/Resources/KinanAudioKit.asset";
        static string WelcomeKey => Pref+"Setup."+Hash128.Compute(Application.dataPath);
        static bool Option(string key,bool fallback=true) => EditorPrefs.GetBool(Pref+key,fallback);
        static bool Advanced => Option("Advanced",false);
        static bool Tips => Option("Tips");
        [SerializeField] string tab="Overview";
        [SerializeField] AudioCue cue;
        [SerializeField] int variation;
        [SerializeField] bool original, repeat;
        AudioKitSettings config;
        VisualElement frame,nav;
        ScrollView page;
        Label status;
        string folder;
        double auditionAt;
        bool playing, welcome;
        VoiceHandle audition;
        AudioClip Clip => cue && cue.clips!=null && variation<cue.clips.Length ? cue.clips[variation] : null;

        [MenuItem("Window/Kinan AudioKit/Audio Studio")]
        public static AudioStudio Open()
        {
            var w=GetWindow<AudioStudio>("Audio Studio");
            w.minSize=new Vector2(460,380);
            return w;
        }
        [MenuItem("Assets/Kinan AudioKit/Open in Studio",true)]
        static bool ValidAsset()=>Selection.activeObject is AudioCue || Selection.activeObject is AudioClip;
        [MenuItem("Assets/Kinan AudioKit/Open in Studio")]
        static void FromAsset()
        {
            var w=Open();
            w.welcome=false;
            if(Selection.activeObject is AudioCue selected) w.SelectCue(selected);
            else w.NewCue((AudioClip)Selection.activeObject);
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
            Undo.undoRedoPerformed+=UndoRefresh;
            EditorApplication.playModeStateChanged+=Mode;
        }
        void UndoRefresh() { if(cue) Audio.RefreshCue(cue); Build(); }
        void Mode(PlayModeStateChange state)
        {
            Stop();
            if(state==PlayModeStateChange.EnteredPlayMode || state==PlayModeStateChange.EnteredEditMode) Build();
        }
        void OnDisable()
        {
            Undo.undoRedoPerformed-=UndoRefresh;
            EditorApplication.playModeStateChanged-=Mode;
            Stop();
            StudioPointer.Release();
            if(config && !AssetDatabase.Contains(config)) DestroyImmediate(config);
        }
        public void CreateGUI()
        {
            folder=Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this))).Replace('\\','/');
            rootVisualElement.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(folder+"/Studio.uss"));
            rootVisualElement.RegisterCallback<KeyDownEvent>(Keys);
            Build();
        }
        void Keys(KeyDownEvent e)
        {
            if(e.keyCode==KeyCode.F1) { Go("Help"); e.StopPropagation(); return; }
            if(e.keyCode!=KeyCode.Space || tab!="Designer" || e.target is not VisualElement el) return;
            if(el is Button || el.GetFirstAncestorOfType<TextField>()!=null ||
                el.GetFirstAncestorOfType<FloatField>()!=null || el.GetFirstAncestorOfType<Toggle>()!=null) return;
            if(playing) Stop(); else Preview();
            e.StopPropagation();
        }
        void LoadConfig()
        {
            if(config) return;
            config=AssetDatabase.LoadAssetAtPath<AudioKitSettings>(ConfigPath);
            if(!config) config=CreateInstance<AudioKitSettings>();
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
            Undo.RecordObject(config,"AudioKit settings"); apply(); SaveConfig();
        }
        void Go(string next)
        {
            if(tab!=next) Stop();
            tab=next; welcome=false; Build();
        }
        void Build()
        {
            if(string.IsNullOrEmpty(folder)) return;
            LoadConfig();
            if((tab=="Multiplayer"&&!config.multiplayer)||(tab=="Rights"&&!Rights.Enabled)) tab="Overview";
            rootVisualElement.Clear();
            frame=Box(rootVisualElement,"kit");
            frame.name="studio";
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
                    p.BeginPath(); p.MoveTo(new Vector2(3+i*5,13-h)); p.LineTo(new Vector2(3+i*5,13+h)); p.Stroke();
                }
            };
            Text(header,"KINAN","brand");
            Text(header,"AUDIOKIT   /   STUDIO","muted");
            Space(header);
            if(!welcome)
            {
                Btn(header,Advanced?"Advanced":"Basic",()=>ToggleOption("Advanced",!Advanced),
                    "Switch between essential and advanced controls. Values are preserved.");
                Btn(header,"Settings",()=>Go("Settings"));
            }
            var body=Box(frame,"body");
            if(!welcome)
            {
                nav=new ScrollView(); nav.AddToClassList("nav"); body.Add(nav);
                Text(nav,"WORKSPACE","section");
                Link("Overview"); Link("Library"); Link("Designer"); Link("Mixer");
                Text(nav,"SYSTEM","section");
                Link("Performance"); Link("Monitor");
                if(config.multiplayer) Link("Multiplayer");
                if(Rights.Enabled) Link("Rights");
                Text(nav,"LEARN","section");
                Link("Help");
            }
            page=new ScrollView(); page.AddToClassList("page"); body.Add(page);
            status=Text(frame,"Ready    /    F1 for help","status");
            if(welcome) { Welcome(); return; }
            switch(tab)
            {
                case "Designer": Designer(); break;
                case "Library": Library(); break;
                case "Mixer": Mixer(); break;
                case "Performance": Performance(); break;
                case "Monitor": Monitor(); break;
                case "Settings": Settings(); break;
                case "Multiplayer": Multiplayer(); break;
                case "Rights": Rights.Draw(this,page); break;
                case "Help": Help(); break;
                default: Overview(); break;
            }
        }
        void Link(string name)
        {
            var b=Btn(nav,name,()=>Go(name));
            b.EnableInClassList("chosen",name==tab);
        }
        internal void Notice(string msg) { if(status!=null) status.text=msg; }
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
            Btn(line,"Open library",()=>Go("Library"),primary:true); Btn(line,"New cue",()=>NewCue(Selection.activeObject as AudioClip));
            var mix=Card(page,"02    Set the budget","Choose a profile for each platform and check how many sounds can play together.");
            Btn(mix,"Configure performance",()=>Go("Performance"));
            var game=Card(page,"03    Play in your scene","Add Audio Emitter to a GameObject and assign your cue. Turn off Spatial for menus.");
            Btn(game,"Quick guide",()=>Go("Help"));
            if(AudioSettings.GetConfiguration().numRealVoices==0) Text(page,"Check Unity project audio settings before playback.");
        }
        void Welcome()
        {
            Heading("Welcome to Kinan AudioKit","Start with a profile. You can change these choices later in Settings.");
            var setup=Card(page,"Performance profile","Apply a starting budget to both platforms or skip to keep platform defaults.");
            QualityTier tier=config.mobile;
            Choice(setup,"Profile",tier,e=>tier=(QualityTier)e,"Mobile Balanced preallocates up to 24 voices.");
            bool network=config.multiplayer,rights=Rights.Enabled;
            var options=Card(page,"Optional features","You can create and ship a game with both features off.");
            Check(options,"Multiplayer",network,b=>network=b,"Enable transport-neutral sound events.");
            Check(options,"Audio rights checker",rights,b=>rights=b,"Enable manual local review. Online lookup stays separate.");
            bool tips=Tips,cursor=Option("Cursor"),motion=Option("Motion"),advanced=Advanced;
            var prefs=Card(page,"Editor experience");
            Check(prefs,"Contextual tooltips",tips,b=>tips=b,"Hover to learn.");
            Check(prefs,"AudioKit cursor",cursor,b=>cursor=b,"Only inside Studio.");
            Check(prefs,"Interface animations",motion,b=>motion=b,"Smooth button transitions.");
            Check(prefs,"Advanced controls",advanced,b=>advanced=b,"Reveal more parameters.");
            var row=Row(page);
            Btn(row,"Skip",()=>Go("Overview"));
            Btn(row,"Get started",()=>{
                Config(()=>{config.mobile=config.desktop=tier; config.multiplayer=network;});
                Rights.Enabled=rights;
                EditorPrefs.SetBool(Pref+"Tips",tips); EditorPrefs.SetBool(Pref+"Advanced",advanced);
                EditorPrefs.SetBool(Pref+"Cursor",cursor); EditorPrefs.SetBool(Pref+"Motion",motion);
                Go("Overview");
            },primary:true);
        }
        void ToggleOption(string key,bool value)
        {
            EditorPrefs.SetBool(Pref+key,value); Build();
        }
        void Settings()
        {
            Heading("Settings","Personal preferences stay on this computer. Project features are shared with your team.");
            var p=Card(page,"Editor experience");
            var search=new TextField("Find a setting"); p.Add(search);
            Check(p,"Contextual tooltips",Tips,b=>ToggleOption("Tips",b),"Hover over a control for guidance.");
            Check(p,"AudioKit cursor",Option("Cursor"),b=>ToggleOption("Cursor",b),"Use an amber pointer inside Audio Studio.");
            Check(p,"Interface animations",Option("Motion"),b=>ToggleOption("Motion",b),"Animate button color changes.");
            Check(p,"Advanced controls",Advanced,b=>ToggleOption("Advanced",b),"Show filters, room shaping and playback rules.");
            var shared=Card(page,"Project features","Changes to runtime services take effect on the next initialization.");
            Check(shared,"Multiplayer",config.multiplayer,b=>{ Config(()=>config.multiplayer=b); Build(); },"Show network tools and enable event tracking.");
            Check(shared,"Audio rights checker",Rights.Enabled,b=>{Rights.Enabled=b; Build();},"Manual local review only. Existing records are preserved.");
            if(Rights.Enabled) Check(shared,"Online recognition",Rights.Online,b=>Rights.Online=b,"Allow confirmation prompts for individual AudD lookups.");
            search.RegisterValueChangedCallback(e=>page.Query<Toggle>().ForEach(t=>t.style.display=
                t.label.IndexOf(e.newValue,StringComparison.OrdinalIgnoreCase)>=0 ? DisplayStyle.Flex : DisplayStyle.None));
            Btn(page,"Performance profiles",()=>Go("Performance"));
            Btn(page,"Reopen welcome",()=>{welcome=true; Build();});
        }
        void Help()
        {
            Heading("Quick guide","F1 opens this page. Hover over controls for tips.");
            Card(page,"Play a sound","Drag an AudioClip into Library. Assign the created cue to an Audio Emitter and press Play. A camera with one Audio Listener must be active. If silent, uncheck Disable Unity Audio in Project Settings.");
            Card(page,"Edit a cue","Drag a knob up or down. Hold Shift for precision, double-click to reset or type a value. Ctrl/Cmd + Z undoes changes. Space toggles preview in Designer.");
            Card(page,"Choose a mode","Dry skips EQ and reverb. Live uses a limited effect slot. Bake renders new WAVs into your Assets. Keep the originals for editing.");
            Btn(page,"Open illustrated manual",()=>{
                string path=folder;
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(folder+"/AudioStudio.cs");
                if(package!=null) path=Path.Combine(package.resolvedPath,"Documentation~");
                else path=Path.GetFullPath(folder+"/../Documentation");
                EditorUtility.OpenWithDefaultApp(Path.Combine(path,"Guide.md"));
            });
        }
    }
}
