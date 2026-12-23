using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kinan.SoundSmith.Editor
{
    public sealed partial class SoundSmithStudio
    {
        void SelectSound(Sound sound)
        {
            if(!SelectForEdit(sound)) return;
            Go("Designer");
        }
        void NewSound(AudioClip clip)
        {
            if(!ResolveChanges()) return;
            var sound=CreateSoundAsset(clip);
            EditorGUIUtility.PingObject(sound);
            SelectSound(sound);
        }
        internal static Sound CreateSoundAsset(AudioClip clip)
        {
            const string root="Assets/SoundSmith/Sounds";
            if(!AssetDatabase.IsValidFolder(root))
            {
                Directory.CreateDirectory(root);
                AssetDatabase.Refresh();
            }
            string path=AssetDatabase.GenerateUniqueAssetPath(root+"/"+(clip?clip.name:"New Sound")+".asset");
            var sound=CreateInstance<Sound>();
            if(clip) sound.clips=new[]{clip};
            AssetDatabase.CreateAsset(sound,path);
            if(!AssetDatabase.Contains(sound)) throw new IOException("Could not save Sound at "+path);
            return sound;
        }
        // A sound is a standalone .asset. Never trash an imported source or a subasset's container.
        internal static bool TrashSound(Sound sound,Func<string,bool> confirm,Action beforeTrash)
        {
            string path=AssetDatabase.GetAssetPath(sound);
            if(!sound || !path.StartsWith("Assets/",StringComparison.Ordinal) ||
               !path.EndsWith(".asset",StringComparison.OrdinalIgnoreCase) || !AssetDatabase.IsMainAsset(sound)
               || AssetDatabase.LoadAllAssetsAtPath(path).Length!=1)
                throw new InvalidOperationException("Only a standalone sound in this project's Assets can be deleted.");
            if(!confirm(path)) return false;
            beforeTrash?.Invoke();
            if(!AssetDatabase.MoveAssetToTrash(path))
                throw new IOException("Unity could not move this sound to the trash. Check file permissions: "+path);
            return true;
        }

        void DeleteButton(VisualElement parent,Sound sound)
        {
            var button=Btn(parent,"Delete Sound",()=>{
                bool current=sound==asset;
                string name=sound.name;
                if(!TrashSound(sound,path=>EditorUtility.DisplayDialog("Delete "+name+"?",
                    "Move this sound to the trash?\n\n"+path+
                    "\n\nOriginal recordings and baked WAVs will stay. References to this sound in scenes, prefabs and catalogs will be missing.",
                    "Delete Sound","Cancel"),()=>{ if(current) Stop(); })) return;
                if(current) { Begin(null); Audition.ClearCache(); }
                Go("Library");
                Notice("Moved "+name+" to the trash. Audio clips were kept.");
            },"Remove only this sound asset. The original and baked clips stay in the project.");
            button.AddToClassList("danger");
        }
        void Stop()
        {
            remaining=0;
            playing=false;
            Audition.Stop();
            playhead=cue?cue.startSeconds:0;
            RefreshTransport();
        }
        void PreviewSide(bool source)
        {
            remaining=0;
            original=source;
            page.Q<Button>("preview-original")?.EnableInClassList("primary",source);
            page.Q<Button>("preview-edited")?.EnableInClassList("primary",!source);
            Preview();
        }
        void Preview()
        {
            playing=false;
            Audition.Stop();
            if(!Clip) throw new InvalidOperationException("Add a source clip first.");
            if(remaining==0) SoundDesign.Next(ref previewSeed);
            Audition.Play(cue,original,variation,playhead,previewSeed,remaining>0);
            playing=true;
            RefreshTransport();
            Notice(original?"Original recording":"Edited preview  /  "+cue.processing);
        }
        void Update()
        {
            if(!playing) return;
            try
            {
                Audition.Pump();
                playhead=Audition.Position;
                if(Audition.Finished || !Audition.Playing)
                {
                    if(remaining>1 && Audition.Finished) { remaining--; NextTake(); }
                    else Stop();
                    return;
                }
                RefreshTransport();
            }
            catch(Exception e) { Stop(); Notice(e.Message); }
        }
        void SyncPreview()
        {
            if(!cue) return;
            if(Application.isPlaying && asset) SoundSmithAudio.RefreshSound(asset,cue);
            if(!playing) return;
            if(!Clip) Stop();
            else Audition.Configure(cue,original);
        }
        void Change(Action change,bool rebuild=false)
        {
            var clip=Clip;
            var mode=cue.processing;
            Undo.RecordObject(cue,"Edit sound");
            change();
            if(clip!=Clip) { Stop(); Audition.ClearCache(); }
            else if(mode!=cue.processing && playing && !original) Safe(Preview);
            SyncPreview();
            if(rebuild) RebuildInPlace();
            RefreshDirty();
        }
        void ChangeTone(Action edit)
        {
            bool activate=cue.processing!=Processing.Live;
            Change(()=>{ cue.processing=Processing.Live; edit(); },false);
            if(activate)
            {
                page.Q<EnumField>("processing")?.SetValueWithoutNotify(Processing.Live);
                Notice("Live preview enabled. Save to use Live or bake the updated tone.");
            }
        }
        void RebuildInPlace()
        {
            if(page==null) return;
            var offset=page.scrollOffset;
            Build();
            var view=page;
            view.schedule.Execute(()=>view.scrollOffset=offset).StartingIn(40);
        }
        VisualElement Section(string title,string hint,bool open=true)
        {
            var card=Box(page,"card");
            var f=new Foldout{text=title,value=open,viewDataKey="kit"+title};
            card.Add(f); Text(f,hint); return f;
        }
        void Knob(VisualElement row,string label,float val,float min,float max,float reset,Action<float> apply,string tip,bool teal=false)
        {
            var d=new Dial(label,val,min,max,reset,v=>{
                if(teal) ChangeTone(()=>apply(v));
                else Change(()=>apply(v));
            },teal?Dial.Mint:Dial.Gold);
            d.tooltip=Tips?$"{tip}\nDefault {reset:0.##}  •  Double-click to reset  •  Shift for precision":"";
            row.Add(d);
        }
        void Designer()
        {
            Heading(cue?cue.name:"Sound Designer","Compare the original and edited sound. Click the waveform to jump to a time.");
            if(!cue)
            {
                Asset<Sound>(page,"Select a sound",null,SelectSound);
                Btn(page,"Open library",()=>Go("Library"),primary:true); return;
            }
            var preview=Box(page,"card");
            var row=Row(preview);
            Btn(row,"A   Original",()=>PreviewSide(true),"Play the selected recording without edits.",original).name="preview-original";
            Btn(row,"B   Edited",()=>PreviewSide(false),"Play with the sound settings. Choose Live for EQ and reverb.",!original).name="preview-edited";
            Btn(row,"Stop",Stop,"Stop playback. Space replays the last side you chose.");
            Btn(row,"Try 5 plays",()=>{ Stop(); remaining=5; NextTake(); },
                "Hear five new variation and pitch rolls. Each clip plays once, even if Loop is on.");
            LoopControl(row,asset);
            Space(row); DeleteButton(row,asset);
            Transport(preview,asset,Clip,true);
            if(Clip) Text(preview,$"{Clip.name}    /    {Clip.length:0.00} s    /    {Clip.frequency/1000f:0.#} kHz    /    {Clip.channels} ch");
            if(cue.clips.Length>1)
            {
                var choice=new PopupField<string>("Preview variation",cue.clips.Select((c,i)=>(i+1)+"   "+(c?c.name:"Empty")).ToList(),variation);
                choice.RegisterValueChangedCallback(e=>{Stop(); variation=choice.index; playhead=cue.startSeconds; RebuildInPlace();}); preview.Add(choice);
            }
            WhereItPlays();
            var src=Section("Source clips","Each trigger picks one clip at random. Use similar levels across variations.",!Clip);
            for(int i=0;i<cue.clips.Length;i++)
            {
                int k=i; var line=Row(src);
                Asset(line,"Variation "+(i+1),cue.clips[i],clip=>ChangeMix(()=>{cue.clips[k]=clip;cue.trim=Array.Empty<float>();})).style.flexGrow=1;
                Btn(line,"Remove",()=>ChangeMix(()=>{
                    cue.clips=cue.clips.Where((_,j)=>j!=k).ToArray();
                    cue.weights=cue.weights.Where((_,j)=>j!=k).ToArray();
                    cue.trim=Array.Empty<float>(); variation=0;
                }));
                if(cue.clips.Length>1) WeightControl(src,k);
            }
            Asset<AudioClip>(src,"Add variation",null,c=>{if(c) ChangeMix(()=>{cue.clips=cue.clips.Append(c).ToArray();cue.trim=Array.Empty<float>();});});
            VariationOptions(src);
            var play=Section("Playback","Drag vertically or type a value. Shift-drag for precision.");
            var knobs=Row(play);
            Knob(knobs,"Volume",cue.volume,0,1,.8f,v=>cue.volume=v,"Base loudness. Leave headroom for overlapping sounds.");
            if(!cue.pitchMovement) Knob(knobs,"Pitch",cue.pitch,.1f,3,1,v=>cue.pitch=v,"Playback speed. 2 raises pitch by one octave.");
            PitchToggle(knobs);
            Knob(knobs,"Pan",cue.pan,-1,1,0,v=>cue.pan=v,"Stereo balance from left to right.");
            Knob(knobs,"Pitch ±",cue.pitchVariation,0,1,0,v=>cue.pitchVariation=v,"Random change per play. Try 0.06 for footsteps.");
            if(cue.pitchMovement) PitchControls(play);
            if(Advanced)
            {
                var more=Row(play);
                Knob(more,"Volume ±",cue.volumeVariation,0,1,0,v=>cue.volumeVariation=v,"Random volume range per play.");
                Knob(more,"Pan ±",cue.panVariation,0,1,0,v=>cue.panVariation=v,"Random stereo position per play.");
            }
            Choice(play,"Bus",cue.bus,e=>Change(()=>cue.bus=(AudioBus)e),"Mix this sound with other sounds of the same kind.");

            EnvelopeAndLoop();
            Layers();
            var fx=Section("Tone & room","Live uses an effect slot. Bake renders new WAVs. Dry skips processing.");
            Choice(fx,"Processing",cue.processing,e=>{if((Processing)e==Processing.Baked && (cue.baked.Length==0 || cue.baked.Length!=cue.clips.Length || cue.baked.Any(c=>!c) || cue.bakeVersion!=AudioRender.Stamp(cue))) { RebuildInPlace(); Notice("Use Bake WAV first to render the current mix."); } else Change(()=>cue.processing=(Processing)e,true); },"Tone edits switch to Live. Bake again to freeze the result.").name="processing";
            PresetBrowser(fx);
            var buttons=Row(fx);
            Btn(buttons,"Bake WAV",Bake,"Save pending changes before baking new WAVs. Sources are preserved.",true);
            Btn(buttons,"Save preset",SavePreset);
            Btn(buttons,"Reset tone",()=>Change(()=>{cue.tone=Tone.Default;cue.processing=Processing.Live;},true));
            Asset<TonePreset>(fx,"Load preset",null,p=>{if(p) Change(()=>{cue.tone=p.tone;cue.processing=Processing.Live;},true);});
            if(cue.processing==Processing.Baked && (cue.baked.Length==0 || cue.baked.Length!=cue.clips.Length || cue.baked.Any(c=>!c) || cue.bakeVersion!=AudioRender.Stamp(cue)))
                Text(fx,"Bake missing or outdated. Render again to include the latest edits.");
            Text(fx,"Editing tone or reverb activates Live. Bake again to update processed files.");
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
            Knob(room,"Size",t.size,0,1,.5f,v=>cue.tone.size=v,"Spacing between echoes. Higher values suggest larger rooms.",true);
            Knob(room,"Mix",t.mix,0,1,0,v=>cue.tone.mix=v,"Balance dry and reflected sound. Reverb adds DSP cost.",true);
            Knob(room,"Decay (s)",t.decay,.1f,8,1.5f,v=>cue.tone.decay=v,"How long reflections take to fade.",true);
            if(Advanced)
            {
                var echoes=Row(reverb);
                Knob(echoes,"Pre-delay",t.preDelay,0,120,12,v=>cue.tone.preDelay=v,"Milliseconds before the first reflection.",true);
                Knob(echoes,"Diffusion",t.diffusion,0,1,.65f,v=>cue.tone.diffusion=v,"Spread energy across delay lines.",true);
                Knob(echoes,"Density",t.density,0,1,.8f,v=>cue.tone.density=v,"Tighter spacing for denser reflections.",true);
                echoes=Row(reverb);
                Knob(echoes,"Reflections",t.reflections,0,1,.28f,v=>cue.tone.reflections=v,"Early reflection level.",true);
                Knob(echoes,"Damping",t.damping,0,1,.5f,v=>cue.tone.damping=v,"Soften high frequencies in the tail.",true);
                Knob(echoes,"Damp Hz",t.dampingFrequency,500,18000,6000,v=>cue.tone.dampingFrequency=v,"Damping frequency.",true);
            }
            var spatial=Section("Spatial audio",cue.playAs==PlayAs.TwoD?"This Sound is 2D. These values apply when an emitter overrides it with 3D.":"Applies to positional playback. Distance is in world units.",false);
            var dist=Row(spatial);
            Knob(dist,"3D blend",cue.spatialBlend,0,1,1,v=>cue.spatialBlend=v,"0 is flat stereo. 1 uses full spatial attenuation.");
            Knob(dist,"Range",cue.farDistance,.1f,500,35,v=>cue.farDistance=v,"One-shots beyond this range are skipped. Loops wait until the listener comes closer.");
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
