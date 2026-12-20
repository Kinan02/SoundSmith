using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kinan.AudioKit.Editor
{
    public sealed partial class AudioStudio
    {
        void SelectCue(AudioCue sound)
        {
            Stop(); cue=sound; variation=0; original=false; Go("Designer");
        }
        void NewCue(AudioClip clip)
        {
            const string root="Assets/KinanAudioKit/Cues";
            Directory.CreateDirectory(root);
            AssetDatabase.Refresh();
            string path=AssetDatabase.GenerateUniqueAssetPath(root+"/"+(clip?clip.name:"New Sound")+".asset");
            var sound=CreateInstance<AudioCue>();
            if(clip) sound.clips=new[]{clip};
            AssetDatabase.CreateAsset(sound,path);
            EditorGUIUtility.PingObject(sound);
            SelectCue(sound);
        }
        void Library()
        {
            Heading("Sound library","Drop a clip below to create a cue. Your assets stay under Assets/KinanAudioKit.");
            var drop=Card(page,"Add a sound");
            Asset<AudioClip>(drop,"Drop audio here",null,c=>{if(c) NewCue(c);});
            Btn(drop,"New empty cue",()=>NewCue(null));
            var search=new TextField("Search cues");
            page.Add(search);
            var results=Box(page,"results");
            var sounds=AssetDatabase.FindAssets("t:AudioCue",new[]{"Assets"}).Select(id=>AssetDatabase.LoadAssetAtPath<AudioCue>(AssetDatabase.GUIDToAssetPath(id))).Where(s=>s).OrderBy(s=>s.name).ToArray();
            void List(string query)
            {
                results.Clear();
                foreach(var s in sounds)
                {
                    if(s.name.IndexOf(query,StringComparison.OrdinalIgnoreCase)<0) continue;
                    var row=Row(results);
                    Btn(row,s.name,()=>SelectCue(s),AssetDatabase.GetAssetPath(s)).style.flexGrow=1;
                    Text(row,s.bus+"   /   "+s.processing+"   ·   "+s.clips.Length+" clips","pill");
                }
                if(results.childCount==0) Text(results,"No cues here yet. Create one above or try another search.");
            }
            List(""); search.RegisterValueChangedCallback(e=>List(e.newValue));
        }
        void Stop()
        {
            auditionAt=0; playing=false; audition.Stop(); Audition.Stop();
        }
        void Preview()
        {
            Stop();
            Safe(()=>{
                if(!Clip) throw new InvalidOperationException("Add a source clip first.");
                if(Application.isPlaying && !original)
                {
                    audition=Audio.Play(cue); playing=audition.IsValid;
                    Notice(playing ? "Playing through the game pool." : "Request rejected. Check playback rules and available sources.");
                }
                else
                {
                    Audition.Play(cue,original,repeat,variation);
                    playing=true;
                    Notice(original ? "A   /   Source recording" : "B   /   Processed preview  ·  first 20 seconds");
                }
            });
        }
        void Update()
        {
            if(!playing) return;
            if(auditionAt>0 && EditorApplication.timeSinceStartup>=auditionAt) Preview();
            else if(auditionAt==0 && !audition.IsValid && !Audition.Playing)
            {
                playing=false;
                if(Application.isPlaying && repeat && !original && cue && cue.cooldown<=0) Preview();
            }
        }
        void Change(Action change,bool rebuild=false)
        {
            Undo.RecordObject(cue,"Edit sound");
            change(); EditorUtility.SetDirty(cue);
            if(Application.isPlaying) Audio.RefreshCue(cue);
            if(playing && !original && !Application.isPlaying) auditionAt=EditorApplication.timeSinceStartup+.16;
            if(rebuild) RebuildInPlace();
            Notice(cue.processing==Processing.Baked ? "Changes to tone or source require a new bake." : "Edited   /   Ctrl or Cmd + Z to undo");
        }
        void RebuildInPlace()
        {
            var offset=page.scrollOffset;
            Build();
            page.schedule.Execute(()=>page.scrollOffset=offset).StartingIn(40);
        }
        VisualElement Section(string title,string hint,bool open=true)
        {
            var card=Box(page,"card");
            var f=new Foldout{text=title,value=open,viewDataKey="kit"+title};
            card.Add(f); Text(f,hint); return f;
        }
        void Knob(VisualElement row,string label,float val,float min,float max,float reset,Action<float> apply,string tip,bool teal=false)
        {
            var d=new Dial(label,val,min,max,reset,v=>Change(()=>apply(v)),teal?Dial.Mint:Dial.Gold);
            d.tooltip=Tips?$"{tip}\nDefault {reset:0.##}  •  Double-click to reset  •  Shift for precision":"";
            row.Add(d);
        }
        void Designer()
        {
            Heading(cue?cue.name:"Sound designer","Shape a cue, audition it and compare with the source.");
            if(!cue)
            {
                Asset<AudioCue>(page,"Select a cue",null,SelectCue);
                Btn(page,"Open library",()=>Go("Library"),primary:true); return;
            }
            var preview=Box(page,"card");
            var row=Row(preview);
            Btn(row,"Play",Preview,"Space to audition. Game previews respect the voice pool.",true);
            Btn(row,"Stop",Stop);
            Btn(row,original?"A   Original":"B   Processed",()=>{original=!original; Build(); Preview();},"Compare the source recording and current settings.");
            Check(row,"Repeat",repeat,b=>{repeat=b; if(playing) Preview();},"Repeat the editor preview.");
            Space(row); Btn(row,"Save",()=>{AssetDatabase.SaveAssetIfDirty(cue); Notice("Saved "+cue.name);});
            preview.Add(new Waveform(Clip));
            if(Clip) Text(preview,$"{Clip.name}    /    {Clip.length:0.00} s    /    {Clip.frequency/1000f:0.#} kHz    /    {Clip.channels} ch");
            if(cue.clips.Length>1)
            {
                var choice=new PopupField<string>("Preview variation",cue.clips.Select((c,i)=>(i+1)+"   "+(c?c.name:"Empty")).ToList(),variation);
                choice.RegisterValueChangedCallback(e=>{variation=choice.index; RebuildInPlace();}); preview.Add(choice);
            }
            var src=Section("Source clips","Each trigger picks one clip at random. Use similar levels across variations.",!Clip);
            for(int i=0;i<cue.clips.Length;i++)
            {
                int k=i; var line=Row(src);
                Asset(line,"Variation "+(i+1),cue.clips[i],clip=>Change(()=>cue.clips[k]=clip,true)).style.flexGrow=1;
                Btn(line,"Remove",()=>Change(()=>{cue.clips=cue.clips.Where((_,j)=>j!=k).ToArray(); variation=0;},true));
            }
            Asset<AudioClip>(src,"Add variation",null,c=>{if(c) Change(()=>cue.clips=cue.clips.Append(c).ToArray(),true);});
            var play=Section("Playback","Drag vertically or type a value. Shift-drag for precision.");
            var knobs=Row(play);
            Knob(knobs,"Volume",cue.volume,0,1,.8f,v=>cue.volume=v,"Base loudness. Leave headroom for overlapping sounds.");
            Knob(knobs,"Pitch",cue.pitch,.1f,3,1,v=>cue.pitch=v,"Playback speed. 2 raises pitch by one octave.");
            Knob(knobs,"Pan",cue.pan,-1,1,0,v=>cue.pan=v,"Stereo balance from left to right.");
            Knob(knobs,"Pitch ±",cue.pitchVariation,0,1,0,v=>cue.pitchVariation=v,"Random change per play. Try 0.06 for footsteps.");
            if(Advanced)
            {
                var more=Row(play);
                Knob(more,"Volume ±",cue.volumeVariation,0,1,0,v=>cue.volumeVariation=v,"Random volume range per play.");
                Knob(more,"Pan ±",cue.panVariation,0,1,0,v=>cue.panVariation=v,"Random stereo position per play.");
                Knob(more,"Fade in (s)",cue.fadeIn,0,5,0,v=>cue.fadeIn=v,"Seconds to reach full volume.");
            }
            Choice(play,"Bus",cue.bus,e=>Change(()=>cue.bus=(AudioBus)e),"Mix this cue with other sounds of the same kind.");
            Check(play,"Loop",cue.loop,b=>Change(()=>cue.loop=b,true),"Repeat until stopped.");
            var fx=Section("Tone & room","Live uses an effect slot. Bake renders new WAVs. Dry skips processing.");
            Choice(fx,"Processing",cue.processing,e=>Change(()=>cue.processing=(Processing)e,true),"Use Live to hear EQ and reverb as you edit.");
            var buttons=Row(fx);
            Btn(buttons,"Bake WAV",()=>{ Stop(); AudioRender.Bake(cue); RebuildInPlace(); Notice("Baked into Assets/KinanAudioKit/Baked"); },"Creates new files for all variations. Sources are preserved.",true);
            Btn(buttons,"Save preset",SavePreset);
            Btn(buttons,"Reset tone",()=>Change(()=>cue.tone=Tone.Default,true));
            Asset<TonePreset>(fx,"Load preset",null,p=>{if(p) Change(()=>cue.tone=p.tone,true);});
            if(cue.processing==Processing.Baked && (cue.baked.Length==0 || cue.bakeVersion!=AudioRender.Stamp(cue)))
                Text(fx,"Bake missing or outdated. Render again to include the latest edits.");
            if(cue.processing!=Processing.Live)
                Btn(fx,"Enable live editing",()=>Change(()=>cue.processing=Processing.Live,true));
            var eq=Row(fx);
            var t=cue.tone;
            Knob(eq,"Bass dB",t.bass,-12,12,0,v=>cue.tone.bass=v,"Low frequencies around 105 Hz. Try +3 for weight.",true);
            Knob(eq,"Mid dB",t.mid,-12,12,0,v=>cue.tone.mid=v,"Boost or soften the middle band.",true);
            Knob(eq,"Treble dB",t.treble,-12,12,0,v=>cue.tone.treble=v,"Brightness near 8 kHz.",true);
            if(Advanced)
            {
                var filter=Row(fx);
                Knob(filter,"Mid Hz",t.midFrequency,80,6000,1000,v=>cue.tone.midFrequency=v,"Center frequency of the mid band.",true);
                Knob(filter,"Q",t.resonance,.2f,4,.707f,v=>cue.tone.resonance=v,"Higher values narrow the middle band.",true);
                Knob(filter,"Low cut",t.highPass,20,20000,20,v=>cue.tone.highPass=v,"Remove frequencies below this Hz value.",true);
                Knob(filter,"High cut",t.lowPass,20,20000,20000,v=>cue.tone.lowPass=v,"Remove frequencies above this Hz value.",true);
            }
            var reverb=Section("Reverb","Try Size 0.7 and Mix 0.25 for a hall. Mix 0 bypasses the room.");
            var room=Row(reverb);
            Knob(room,"Size",t.size,0,1,.5f,v=>cue.tone.size=v,"Spacing between echoes. Higher values suggest larger rooms.");
            Knob(room,"Mix",t.mix,0,1,0,v=>cue.tone.mix=v,"Balance dry and reflected sound. Reverb adds DSP cost.");
            Knob(room,"Decay (s)",t.decay,.1f,8,1.5f,v=>cue.tone.decay=v,"How long reflections take to fade.");
            if(Advanced)
            {
                var echoes=Row(reverb);
                Knob(echoes,"Pre-delay",t.preDelay,0,120,12,v=>cue.tone.preDelay=v,"Milliseconds before the first reflection.");
                Knob(echoes,"Diffusion",t.diffusion,0,1,.65f,v=>cue.tone.diffusion=v,"Spread energy across delay lines.");
                Knob(echoes,"Density",t.density,0,1,.8f,v=>cue.tone.density=v,"Tighter spacing for denser reflections.");
                echoes=Row(reverb);
                Knob(echoes,"Reflections",t.reflections,0,1,.28f,v=>cue.tone.reflections=v,"Early reflection level.");
                Knob(echoes,"Damping",t.damping,0,1,.5f,v=>cue.tone.damping=v,"Soften high frequencies in the tail.");
                Knob(echoes,"Damp Hz",t.dampingFrequency,500,18000,6000,v=>cue.tone.dampingFrequency=v,"Damping frequency.");
            }
            var spatial=Section("Spatial audio","Applies to positional playback. Distance is in world units.",false);
            var dist=Row(spatial);
            Knob(dist,"3D blend",cue.spatialBlend,0,1,1,v=>cue.spatialBlend=v,"0 is flat stereo. 1 uses full spatial attenuation.");
            Knob(dist,"Range",cue.farDistance,.1f,500,35,v=>cue.farDistance=v,"Beyond this range new requests can be rejected.");
            if(Advanced)
            {
                Knob(dist,"Near",cue.nearDistance,.01f,50,1,v=>cue.nearDistance=v,"Full volume inside this distance.");
                Knob(dist,"Doppler",cue.doppler,0,5,0,v=>cue.doppler=v,"Moving source pitch shift.");
                Knob(dist,"Spread",cue.spread,0,360,0,v=>cue.spread=v,"Stereo spread angle.");
                var limits=Section("Playback rules","Lower priority numbers protect important sounds from stealing.",false);
                Int(limits,"Priority",cue.priority,0,256,v=>Change(()=>cue.priority=v));
                Int(limits,"Max instances",cue.maxInstances,1,64,v=>Change(()=>cue.maxInstances=v));
                var seconds=new FloatField("Cooldown (s)"){value=cue.cooldown};
                seconds.RegisterValueChangedCallback(e=>Change(()=>cue.cooldown=Mathf.Max(0,e.newValue)));
                limits.Add(seconds);
            }
        }
        void SavePreset()
        {
            var path=EditorUtility.SaveFilePanelInProject("Save tone preset","New Tone","asset","Choose a location in Assets.");
            if(string.IsNullOrEmpty(path)) return;
            var preset=CreateInstance<TonePreset>(); preset.tone=cue.tone;
            AssetDatabase.CreateAsset(preset,AssetDatabase.GenerateUniqueAssetPath(path));
        }
    }
}
