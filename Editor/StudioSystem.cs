using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UIElements;

namespace Kinan.SoundSmith.Editor
{
    public sealed partial class SoundSmithStudio
    {
        static void Int(VisualElement parent,string label,int initial,int min,int max,Action<int> change)
        {
            var control=new SliderInt(label,min,max){value=initial,showInputField=true,tooltip=Tips?label+"   /   "+min+" to "+max:""};
            control.RegisterValueChangedCallback(e=>change(e.newValue)); parent.Add(control);
        }
        static void Meter(VisualElement parent,int total,int gameplay,int music=0,int ui=0)
        {
            var row=Row(parent); row.AddToClassList("meter");
            void Part(int n,Color c)
            {
                if(n<=0 || total<=0) return;
                var e=Box(row,"part");
                e.style.width=Length.Percent(100f*n/total);
                e.style.backgroundColor=c;
            }
            Part(gameplay,Dial.Gold); Part(music,Dial.Mint); Part(ui,new Color32(164,151,255,255));
        }
        void Performance()
        {
            Heading("Performance","Budgets apply at startup. Reinitialize only at a loading screen to resize.");
            var profile=Card(page,"Platform defaults","Choose Custom to use your own allocation. This editor previews the current machine's limit.");
            Choice(profile,"Mobile",config.mobile,e=>{Config(()=>config.mobile=(QualityTier)e); Build();},"Android and iOS default.");
            Choice(profile,"Desktop",config.desktop,e=>{Config(()=>config.desktop=(QualityTier)e); Build();},"Standalone player default.");
            int real=AudioSettings.GetConfiguration().numRealVoices;
            var custom=config.custom;
            int headroom=config.headroom;
            var boxes=Box(page,"budgets");
            void Refresh()
            {
                boxes.Clear();
                for(int i=0;i<2;i++)
                {
                    bool mobile=i==0;
                    var tier=mobile?config.mobile:config.desktop;
                    var requested=tier==QualityTier.Custom?custom:VoiceBudget.Preset(tier);
                    var b=requested.Limit(real,headroom);
                    var card=Card(boxes,(mobile?"Mobile":"Desktop")+"    /    "+b.sources+" sources",
                        $"Gameplay {b.Gameplay}      Music {b.music}      UI {b.ui}      Live FX up to {b.effects}");
                    Meter(card,b.sources,b.Gameplay,b.music,b.ui);
                    Text(card,$"Unity real voices {real}   ·   Headroom {headroom}   ·   Requested {requested.sources}");
                    if(b.sources!=requested.sources) Text(card,"Limited by the device budget. SoundSmith leaves Unity's global settings unchanged.");
                }
            }
            Refresh();
            var edit=Card(page,"Custom budget","Live FX use existing sources. Music and UI reserve room for important sounds.");
            Int(edit,"Total sources",custom.sources,1,256,x=>{custom.sources=x; Refresh();});
            Int(edit,"Music reserve",custom.music,0,16,x=>{custom.music=x; Refresh();});
            Int(edit,"UI reserve",custom.ui,0,16,x=>{custom.ui=x; Refresh();});
            Int(edit,"Live FX",custom.effects,0,64,x=>{custom.effects=x; Refresh();});
            Int(edit,"Headroom",headroom,0,64,x=>{headroom=x; Refresh();});
            var row=Row(edit);
            Btn(row,"Save budget",()=>{Config(()=>{config.custom=custom.Limit(256); config.headroom=headroom;}); Build();},primary:true);
            Btn(row,"Use for both platforms",()=>{Config(()=>{config.custom=custom.Limit(256);config.mobile=config.desktop=QualityTier.Custom;config.headroom=headroom;}); Build();});
            var rules=Card(page,"Overload behavior");
            Check(rules,"Voice stealing",config.steal,x=>Config(()=>config.steal=x),"Replace a lower priority voice or the oldest one-shot of equal priority. Loops resume when a voice is free.");
            Check(rules,"Distance culling",config.cullDistant,x=>Config(()=>config.cullDistant=x),"Skip one-shots beyond their range. Loops wait there and start when the listener arrives.");
            Check(rules,"Dry fallback",config.dryFallback,x=>Config(()=>config.dryFallback=x),"Use ordinary playback if no live effect voice is available.");
        }
        void Mixer()
        {
            Heading("Mixer","Set default levels or adjust the running pool without changing individual sounds.");
            var panel=Card(page,"Volume","Master scales every group. Zero mutes the group.");
            var strip=Row(panel);
            void Channel(AudioBus bus,float value,Action<float> apply)
            {
                var d=new Dial(bus.ToString(),Application.isPlaying?SoundSmithAudio.GetVolume(bus):value,0,1,1,x=>{
                    if(Application.isPlaying) SoundSmithAudio.SetVolume(bus,x);
                    else { Undo.RecordObject(config,"Mixer volume"); apply(x); EditorUtility.SetDirty(config); }
                },bus==AudioBus.Master?Dial.Gold:Dial.Mint);
                d.tooltip=Tips?"Double-click for unity gain. Play Mode adjustments are temporary.":"";
                strip.Add(d);
            }
            Channel(AudioBus.Master,config.master,x=>config.master=x);
            Channel(AudioBus.Gameplay,config.gameplay,x=>config.gameplay=x);
            Channel(AudioBus.UI,config.ui,x=>config.ui=x);
            Channel(AudioBus.Music,config.music,x=>config.music=x);
            Channel(AudioBus.Ambience,config.ambience,x=>config.ambience=x);
            if(!Application.isPlaying) Btn(panel,"Save default levels",SaveConfig,primary:true);
            if(Advanced)
            {
                var routing=Card(page,"Unity mixer routing","Optional. Leave empty to use normal output.");
                Asset<AudioMixerGroup>(routing,"Gameplay",config.gameplayOutput,x=>Config(()=>config.gameplayOutput=x));
                Asset<AudioMixerGroup>(routing,"Music",config.musicOutput,x=>Config(()=>config.musicOutput=x));
                Asset<AudioMixerGroup>(routing,"UI",config.uiOutput,x=>Config(()=>config.uiOutput=x));
                Asset<AudioMixerGroup>(routing,"Ambience",config.ambienceOutput,x=>Config(()=>config.ambienceOutput=x));
            }
        }
        void Monitor()
        {
            Heading("Audio monitor","Live counters from this session. Open the Unity Audio Profiler for CPU and memory.");
            var card=Card(page,"Pool utilization");
            var stats=Text(card,"Waiting for playback…","card-title");
            var meter=Box(card,"bars");
            var detail=Text(card,"");
            var hint=Text(card,"");
            Btn(card,"Open diagnostics",()=>Go("Diagnostics"),"Scan the library or run a stress test.");
            InspectorPanel();
            var names=Text(Card(page,"Active sounds"),"");
            var waiting=Text(Card(page,"Waiting loops","Out of range or queued for a voice. They resume on their own."),"");
            page.schedule.Execute(()=>{
                if(!SoundSmithAudio.Initialized) {stats.text="Enter Play Mode and play a sound to begin."; detail.text=hint.text=names.text=waiting.text=""; meter.Clear();return;}
                var b=SoundSmithAudio.Capacity;
                stats.text=$"{SoundSmithAudio.Active} / {b.sources} active       {SoundSmithAudio.LiveEffects} / {b.effects} live FX       Peak {SoundSmithAudio.Peak}";
                meter.Clear(); Meter(meter,b.sources,SoundSmithAudio.Active);
                detail.text=$"Stolen {SoundSmithAudio.Stolen}     Dropped {SoundSmithAudio.Dropped}     Culled {SoundSmithAudio.Culled}     Throttled {SoundSmithAudio.Throttled}     Waiting loops {SoundSmithAudio.Waiting}     Own voices {SoundSmithAudio.OwnVoices}";
                hint.text=SoundSmithAudio.Dropped>0?"Requests were dropped. Check reservations, available FX and priorities.":
                    SoundSmithAudio.Stolen>0?"Voices were stolen. Protect important sounds with lower priority numbers.":
                    SoundSmithAudio.Throttled>0?"Check cooldowns and instance limits before increasing capacity.":
                    SoundSmithAudio.LiveEffects>0 && SoundSmithAudio.LiveEffects==b.effects?"All live FX slots are busy. Bake frequently used effects.":
                    SoundSmithAudio.Peak<b.sources/3?"If peak stays low during heavy gameplay, try a smaller profile.":"Within the configured budget.";
                var text=new System.Text.StringBuilder();
                for(int i=0;i<b.sources;i++) { var name=SoundSmithAudio.VoiceName(i); if(name!=null) text.AppendLine((i+1)+"     "+name); }
                names.text=text.ToString();
                text.Clear();
                for(int i=0;i<Math.Min(SoundSmithAudio.Waiting,24);i++) text.AppendLine(SoundSmithAudio.WaitingName(i));
                if(SoundSmithAudio.Waiting>24) text.AppendLine($"and {SoundSmithAudio.Waiting-24} more");
                waiting.text=text.Length==0?"None":text.ToString();
            }).Every(250);
        }
        void Multiplayer()
        {
            Heading("Multiplayer","Define stable sound IDs once and use the same catalog on each client.");
            var c=Card(page,"Event catalog","Assign a unique positive ID to each sound. Never reuse an ID for a different sound.");
            Btn(c,"Create catalog",()=>{
                string path=EditorUtility.SaveFilePanelInProject("New catalog","Sound Catalog","asset","Choose a location.");
                if(path=="") return;
                var asset=CreateInstance<SoundCatalog>();
                AssetDatabase.CreateAsset(asset,AssetDatabase.GenerateUniqueAssetPath(path)); Selection.activeObject=asset;
            },primary:true);
            Card(page,"Send with your game transport","Include a unique event ID, shared variation seed and synchronized start time. Call SoundSmithAudio.PlayEvent on each intended recipient. Predicted and confirmed events must share one event ID.");
            Card(page,"Timing","Late one-shots skip elapsed samples. Loops wrap at clip length. Each client owns its own pool and listener. Dedicated servers skip playback.");
        }
    }
}
