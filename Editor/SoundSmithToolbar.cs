using System;
using UnityEditor;
using UnityEditor.Toolbars;
using UnityEngine;
using UnityEngine.UIElements;
using static Kinan.SoundSmith.Editor.SoundSmithStudio;

namespace Kinan.SoundSmith.Editor
{
    internal static class SoundSmithToolbar
    {
        internal const string Id="SoundSmith/Quick Panel";
        const string Prefix="Kinan.SoundSmith.";
        internal enum ShineMode { OnHover, Occasionally }
        internal static bool Pref(string key,bool fallback=true)=>EditorPrefs.GetBool(Prefix+key,fallback);
        internal static Palette Theme=>Pref("ToolbarMatch")?Skin:
            (Palette)Mathf.Clamp(EditorPrefs.GetInt(Prefix+"ToolbarTheme",1),0,3);
        internal static int Duration=>Mathf.Clamp(EditorPrefs.GetInt(Prefix+"ToolbarDuration",500),250,1500);
        internal static ShineMode Behavior=>(ShineMode)EditorPrefs.GetInt(Prefix+"ToolbarBehavior",0);
        internal static StyleSheet Sheet=>AssetDatabase.LoadAssetAtPath<StyleSheet>(
            AssetDatabase.GUIDToAssetPath("7e81e579d00d5904684b12590938c3d6"));
        static readonly Texture2D[] icons=new Texture2D[4];
        static readonly Color32[] accents={
            new Color32(52,79,190,255),new Color32(255,187,89,255),
            new Color32(255,193,132,255),new Color32(87,231,206,255)
        };
        static SoundSmithToolbar()
        {
            AssemblyReloadEvents.beforeAssemblyReload+=()=>{
                foreach(var icon in icons) if(icon) UnityEngine.Object.DestroyImmediate(icon);
            };
        }
        // Render the same five bars and anvil as Studio at 2x toolbar resolution.
        internal static Texture2D Logo(Palette skin)
        {
            int k=(int)skin;
            if(icons[k]) return icons[k];
            const int size=36;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false)
                {name="SoundSmith "+skin,hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                int hits=0;
                for(int j=0;j<4;j++) for(int i=0;i<4;i++)
                {
                    float a=(x+(i+.5f)*.25f)*28/size,b=(y+(j+.5f)*.25f)*28/size;
                    bool fill=b>=14 && b<19 && a>=b-14 && a<=27-(b-14)*1.4f ||
                              b>=19 && b<25 && Mathf.Abs(a-14.5f)<=3.5f+Mathf.Max(0,b-22)*1.33f;
                    for(int n=0;n<5 && !fill;n++)
                    {
                        float dx=a-5-4*n,dy=b-Mathf.Clamp(b,2+Math.Abs(n-2)*3,11);
                        fill=dx*dx+dy*dy<=2;
                    }
                    if(fill) hits++;
                }
                var color=accents[k]; color.a=(byte)(hits*255/16);
                pixels[(size-y-1)*size+x]=color;
            }
            tex.SetPixels32(pixels); tex.Apply(false,true);
            return icons[k]=tex;
        }

        [MainToolbarElement(Id,defaultDockPosition=MainToolbarDockPosition.Middle,defaultDockIndex=1)]
        internal static MainToolbarElement Create()
        {
            string tip=Pref("Tips")?"SoundSmith Quick Panel • Right-click for Studio • Drop MP3 or WAV to create Sounds":"";
            var content=new MainToolbarContent(Pref("ToolbarName")?"SoundSmith":"",Logo(Theme),tip);
            var menu=new MainToolbarDropdown(content,rect=>UnityEditor.PopupWindow.Show(rect,new QuickPanel())){
                displayed=Pref("Toolbar"),
                populateContextMenu=m=>m.AppendAction("Open SoundSmith Studio",_=>SoundSmithStudio.Open())
            };
            // Unity builds the actual dropdown after this factory returns. Rebind once per
            // rebuild (including layout switches) without touching Unity's other controls.
            if(menu.displayed && !Application.isBatchMode)
            {
                EditorApplication.update-=Attach;
                EditorApplication.update+=Attach;
            }
            return menu;
        }
        static string InstalledKey=>Prefix+"ToolbarInstalled."+Hash128.Compute(Application.dataPath);
        [InitializeOnLoadMethod]
        static void Install()
        {
            if(Application.isBatchMode) return;
            int attempts=0;
            void Ready()
            {
                var overlay=FindOverlay();
                if(overlay==null)
                {
                    if(++attempts>=120) EditorApplication.update-=Ready;
                    return;
                }
                EditorApplication.update-=Ready;
                // New custom overlays start hidden in Unity 6.3. Show once, then respect
                // the developer's toolbar layout and any manual visibility changes.
                if(!EditorPrefs.HasKey(InstalledKey))
                {
                    overlay.displayed=Pref("Toolbar");
                    EditorPrefs.SetBool(InstalledKey,true);
                }
                if(!Pref("Toolbar")) overlay.displayed=false;
                if(overlay.displayed) Attach();
            }
            EditorApplication.update+=Ready;
        }
        static UnityEditor.Overlays.Overlay FindOverlay()
        {
            foreach(var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if(window.GetType().Name=="MainToolbarWindow" && window.TryGetOverlay(Id,out var overlay))
                    return overlay;
            return null;
        }
        internal static void SetVisible(bool visible)
        {
            if(Application.isBatchMode) return;
            var overlay=FindOverlay();
            if(overlay!=null) overlay.displayed=visible;
            Refresh();
        }
        internal static bool Visible=>!Application.isBatchMode && FindOverlay() is { } o ? o.displayed : Pref("Toolbar");
        static void Attach()
        {
            EditorApplication.update-=Attach;
            var button=FindOverlay()?.rootVisualElement.Q<EditorToolbarDropdown>();
            if(button!=null) Decorate(button);
        }
        internal static void AfterEvent(Action action)
        {
            void Run()
            {
                EditorApplication.update-=Run;
                action();
            }
            EditorApplication.update+=Run;
        }
        internal static void Refresh()
        {
            if(!Application.isBatchMode) MainToolbar.Refresh(Id);
        }
        internal static void Decorate(EditorToolbarDropdown button)
        {
            if(button.ClassListContains("ss-launch")) return;
            var sheet=Sheet;
            if(sheet) button.styleSheets.Add(sheet);
            button.name="ss-launch";
            button.AddToClassList("kit");
            button.AddToClassList("skin-"+Theme);
            button.AddToClassList("ss-launch");
            button.EnableInClassList("motion",Pref("Motion"));
            button.RegisterCallback<ContextClickEvent>(e=>{
                e.StopImmediatePropagation();
                AfterEvent(()=>SoundSmithStudio.Open());
            },TrickleDown.TrickleDown);
            ToolbarDrop.Bind(button);
            if(Pref("ToolbarShine") && Pref("Motion"))
            {
                var sheen=new Shine(accents[(int)Theme],Duration);
                button.Add(sheen);
                button.RegisterCallback<PointerEnterEvent>(_=>sheen.Sweep());
                button.RegisterCallback<FocusInEvent>(_=>sheen.Sweep());
                if(Behavior==ShineMode.Occasionally)
                    button.schedule.Execute(()=>{if(button.visible && button.worldBound.width>0) sheen.Sweep();}).Every(14000).StartingIn(14000);
            }
            if(Pref("ToolbarWarnings"))
            {
                var dot=new VisualElement {name="ss-warning",pickingMode=PickingMode.Ignore};
                dot.AddToClassList("ss-warning");
                button.Add(dot);
                string baseTip=button.tooltip;
                int dropped=-1;
                void CheckDrops()
                {
                    int count=EditorApplication.isPlaying ? SoundSmithAudio.Dropped : 0;
                    if(dropped==count) return;
                    dropped=count;
                    dot.style.display=count>0?DisplayStyle.Flex:DisplayStyle.None;
                    if(Pref("Tips")) button.tooltip=count>0?$"{count} dropped requests • Open Monitor for details":baseTip;
                }
                var task=button.schedule.Execute(CheckDrops).Every(500);
                void Sync(PlayModeStateChange state)
                {
                    if(state==PlayModeStateChange.EnteredPlayMode) task.Resume();
                    else task.Pause();
                    CheckDrops();
                }
                button.RegisterCallback<DetachFromPanelEvent>(_=>EditorApplication.playModeStateChanged-=Sync);
                button.RegisterCallback<AttachToPanelEvent>(_=>{
                    EditorApplication.playModeStateChanged+=Sync;
                    Sync(EditorApplication.isPlaying?PlayModeStateChange.EnteredPlayMode:PlayModeStateChange.EnteredEditMode);
                });
                if(button.panel!=null) EditorApplication.playModeStateChanged+=Sync;
                Sync(EditorApplication.isPlaying?PlayModeStateChange.EnteredPlayMode:PlayModeStateChange.EnteredEditMode);
            }
        }

        // Two feathered strips use UI Toolkit's existing shader. No idle repaint loop.
        sealed class Shine : VisualElement
        {
            readonly IVisualElementScheduledItem tick;
            readonly Color tint;
            readonly float seconds;
            double start;
            float progress=1;
            internal Shine(Color color,int duration)
            {
                tint=Color.Lerp(color,Color.white,.58f);
                seconds=duration*.001f;
                pickingMode=PickingMode.Ignore;
                AddToClassList("ss-shine");
                generateVisualContent+=Draw;
                tick=schedule.Execute(()=>{
                    progress=(float)((EditorApplication.timeSinceStartup-start)/seconds);
                    if(progress>=1) tick.Pause();
                    MarkDirtyRepaint();
                }).Every(16);
                tick.Pause();
            }
            internal void Sweep()
            {
                start=EditorApplication.timeSinceStartup;
                progress=0; tick.Resume();
            }
            void Draw(MeshGenerationContext ctx)
            {
                if(progress>=1) return;
                float x=Mathf.Lerp(-32,layout.width+32,progress);
                var mesh=ctx.Allocate(6,12);
                for(int i=0;i<3;i++)
                {
                    Color c=tint; c.a=i==1 ? .34f : 0;
                    float a=x+(i-1)*21;
                    mesh.SetNextVertex(new Vertex{position=new Vector3(a+6,0,Vertex.nearZ),tint=c});
                    mesh.SetNextVertex(new Vertex{position=new Vector3(a-6,layout.height,Vertex.nearZ),tint=c});
                }
                for(ushort i=0;i<4;i+=2)
                {
                    mesh.SetNextIndex(i);mesh.SetNextIndex((ushort)(i+2));mesh.SetNextIndex((ushort)(i+1));
                    mesh.SetNextIndex((ushort)(i+2));mesh.SetNextIndex((ushort)(i+3));mesh.SetNextIndex((ushort)(i+1));
                }
            }
        }
    }

    public sealed partial class SoundSmithStudio
    {
        void ToolbarSettings()
        {
            var card=Card(page,"Unity toolbar","Open the Quick Panel beside Play. Right-click for Studio or drop MP3 and WAV files to create Sounds.");
            void Toggle(string label,string id,string tip,bool rebuild=false)
            {
                Check(card,label,Option(id),on=>{
                    EditorPrefs.SetBool(Pref+id,on);
                    SoundSmithToolbar.Refresh();
                    if(rebuild) RebuildInPlace();
                },tip);
            }
            Check(card,"Show toolbar button",SoundSmithToolbar.Visible,on=>{
                EditorPrefs.SetBool(Pref+"Toolbar",on);
                SoundSmithToolbar.SetVisible(on);
                RebuildInPlace();
            },"Hide the button without removing Studio from the Window menu.");
            if(!SoundSmithToolbar.Visible) return;
            Toggle("Show SoundSmith name","ToolbarName","Turn off for the compact logo-only button.");
            Toggle("Match Studio theme","ToolbarMatch","Use Studio colors for the button and panel.",true);
            if(!Option("ToolbarMatch"))
                Choice(card,"Toolbar theme",SoundSmithToolbar.Theme,v=>{
                    EditorPrefs.SetInt(Pref+"ToolbarTheme",(int)(Palette)v); SoundSmithToolbar.Refresh();
                },"Independent palette for the toolbar and panel.");
            Toggle("Show recent sounds","ToolbarRecent","Show the three most recently opened Sounds in this project.");
            Toggle("Performance warnings","ToolbarWarnings","Show a dot if the pool has dropped a playback request.");
            Toggle("Shine animation","ToolbarShine","Requires Interface animations. Hover triggers a short sweep.",true);
            if(Option("ToolbarShine"))
            {
                Choice(card,"Shine behavior",SoundSmithToolbar.Behavior,v=>{
                    EditorPrefs.SetInt(Pref+"ToolbarBehavior",(int)(SoundSmithToolbar.ShineMode)v);
                    SoundSmithToolbar.Refresh();
                },"Occasionally also sweeps the button every 14 seconds.");
                var duration=new SliderInt("Duration (ms)",250,1500){value=SoundSmithToolbar.Duration,showInputField=true,
                    tooltip=Tips?"Shorter times move faster. Default 500 ms.":""};
                card.Add(duration);
                var update=duration.schedule.Execute(SoundSmithToolbar.Refresh);
                update.Pause();
                duration.RegisterValueChangedCallback(e=>{
                    EditorPrefs.SetInt(Pref+"ToolbarDuration",e.newValue);
                    update.ExecuteLater(160);
                });
                if(!Option("Motion")) Text(card,"Enable Interface animations to see the shine.");
            }
        }
    }
}
