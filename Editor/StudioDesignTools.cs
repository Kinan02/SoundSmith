using System;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kinan.SoundSmith.Editor
{
    public sealed partial class SoundSmithStudio
    {
        uint previewSeed=SoundDesign.Scramble(unchecked((uint)DateTime.UtcNow.Ticks));
        int remaining;
        void NextTake()
        {
            int pick=SoundDesign.Pick(cue,SoundDesign.Next(ref previewSeed),cue.avoidRepeats && remaining<5 ? Clip : null);
            if(pick<0) { Stop(); throw new InvalidOperationException("Assign a recording with a positive weight."); }
            variation=pick;
            original=false;
            playhead=cue.startSeconds;
            RebuildInPlace();
            Preview();
            Notice($"Play {6-remaining} of 5   /   {Clip.name}");
        }
        void ChangeMix(Action edit,bool rebuild=true)
        {
            bool resume=playing && !original;
            rebuild|=cue.processing==Processing.Baked && tab=="Designer";
            float seconds=playhead;
            if(resume) Stop();
            Change(()=>{
                edit();
                if(cue.processing==Processing.Baked) cue.processing=Processing.Live;
            },rebuild);
            if(resume && Clip) { playhead=seconds; Safe(Preview); }
        }
        static void Number(VisualElement parent,string label,float value,float min,float max,Action<float> apply,string tip)
        {
            var field=new FloatField(label){value=value,isDelayed=true,tooltip=Tips?tip:""};
            field.RegisterValueChangedCallback(e=>{
                float v=float.IsFinite(e.newValue)?Mathf.Clamp(e.newValue,min,max):e.previousValue;
                field.SetValueWithoutNotify(v);
                apply(v);
            });
            parent.Add(field);
        }
        void WeightControl(VisualElement parent,int i)
        {
            Number(parent,"Weight",cue.Weight(i),0,10000,w=>Change(()=>{
                var weights=Enumerable.Range(0,cue.clips.Length).Select(cue.Weight).ToArray();
                weights[i]=w;
                cue.weights=weights;
            }),"A weight of 2 plays twice as often as 1. Zero skips the take.");
            if(cue.Trim(i)<1) Text(parent,$"Level trim   {20*Mathf.Log10(cue.Trim(i)):0.0} dB");
        }
        void VariationOptions(VisualElement parent)
        {
            if(cue.clips.Length<2) return;
            Check(parent,"Avoid repeats",cue.avoidRepeats,on=>Change(()=>cue.avoidRepeats=on),
                "Skip the last recording if another is available. Network events use their shared seed instead.");
            var buttons=Row(parent);
            Btn(buttons,"Balance loudness",()=>{
                var trim=PreparedAudio.Balance(cue.clips);
                Change(()=>cue.trim=trim,true);
            },"Match average RMS level to the quietest audible take. Original recordings stay unchanged.");
            Btn(buttons,"Reset levels",()=>Change(()=>cue.trim=Array.Empty<float>(),true));
        }
        void PitchToggle(VisualElement row)
        {
            var toggle=new Toggle{text="Pitch movement",name="pitch-motion",value=cue.pitchMovement,
                tooltip=Tips?"Change pitch while this sound plays. Pitch ± adds one offset per play.":""};
            toggle.RegisterValueChangedCallback(e=>Change(()=>cue.pitchMovement=e.newValue,true));
            row.Add(toggle);
        }
        void PitchControls(VisualElement parent)
        {
            Choice(parent,"Movement",cue.pitchPath,e=>Change(()=>cue.pitchPath=(PitchPath)e,true),
                "One Way holds its target. Back and Forth reverses. Random Glide picks a fresh target each move.");
            var row=Row(parent);
            Knob(row,"From",cue.pitchFrom,.1f,3,.8f,x=>cue.pitchFrom=x,"Starting speed. 1 is the original pitch.");
            Knob(row,"To",cue.pitchTo,.1f,3,1.2f,x=>cue.pitchTo=x,"Set below From for a falling pitch.");
            Knob(row,"Seconds / move",cue.secondsPerMove,.05f,30,1,x=>cue.secondsPerMove=x,"Less time makes the sweep faster.");
            Text(parent,cue.pitchPath switch {
                PitchPath.OneWay=>"Moves once, then holds the final pitch. Replay to start again.",
                PitchPath.RandomGlide=>"Glides to a new random pitch within the range on each move.",
                _=>"One second per move gives a two-second round trip. Turn Loop on for a continuous sweep."
            });
            Text(parent,"Pitch changes playback speed. Pitch ± shifts both values once per play. Listen with B Edited.");
        }
        void EnvelopeAndLoop()
        {
            var panel=Section("Fades & loop region","Click a curve to edit its shape. Zero seconds disables that fade.",cue.Region);
            Number(panel,"Fade in (s)",cue.fadeIn,0,600,v=>Change(()=>cue.fadeIn=v),"Seconds after playback starts.");
            void Curve(string label,AnimationCurve curve,Action<AnimationCurve> set)
            {
                var field=new CurveField(label){value=curve,ranges=new Rect(0,0,1,1)};
                field.RegisterValueChangedCallback(e=>Change(()=>set(e.newValue)));
                panel.Add(field);
            }
            Curve("Fade in shape",cue.fadeInCurve,c=>cue.fadeInCurve=c);
            Number(panel,"Fade out (s)",cue.fadeOut,0,600,v=>Change(()=>cue.fadeOut=v),"Source seconds before the end of a non-looping clip.");
            Curve("Fade out shape",cue.fadeOutCurve,c=>cue.fadeOutCurve=c);
            if(!cue.loop) { Text(panel,"Enable Loop above to choose a region."); return; }
            Check(panel,"Loop region",cue.loopRegion,on=>ChangeMix(()=>{
                cue.loopRegion=on;
                if(on && cue.loopEnd<=cue.loopStart) cue.loopEnd=cue.clips.Where(c=>c).Select(c=>c.length).DefaultIfEmpty(1).Min();
            }),"Loop only this range. Save renders it as a new WAV without changing the source.");
            if(!cue.Region) return;
            Text(panel,"Only the selected range plays. Set Start works inside the range. Choose matching edges to avoid clicks.");
            Number(panel,"In (s)",cue.loopStart,0,86400,v=>ChangeMix(()=>cue.loopStart=v),"Start of the repeated section.");
            Number(panel,"Out (s)",cue.loopEnd,0,86400,v=>ChangeMix(()=>cue.loopEnd=v),"End of the repeated section.");
            var row=Row(panel);
            Btn(row,"In at playhead",()=>{float t=playhead;ChangeMix(()=>cue.loopStart=t);});
            Btn(row,"Out at playhead",()=>{float t=playhead;ChangeMix(()=>cue.loopEnd=t);});
        }
        void Layers()
        {
            var panel=Section("Layers","Overlay recordings on every variation. Save renders the mix as one WAV per variation for single-voice playback.",cue.layers.Length>0);
            if(cue.NeedsMix && (cue.preparationVersion!=PreparedAudio.Stamp(cue) || cue.prepared.Length!=cue.clips.Length || cue.prepared.Any(c=>!c)))
                Btn(panel,"Rebuild mix",()=>{
                    if(cue.processing==Processing.Baked) Change(()=>cue.processing=Processing.Live);
                    SaveChanges(); RebuildInPlace();
                },"Save the current draft and regenerate missing or outdated WAVs.");
            for(int i=0;i<cue.layers.Length;i++)
            {
                int k=i;
                var layer=cue.layers[i];
                var row=Row(panel);
                Asset(row,"Layer "+(k+1),layer.clip,c=>ChangeMix(()=>layer.clip=c)).style.flexGrow=1;
                Btn(row,"Remove layer",()=>ChangeMix(()=>cue.layers=cue.layers.Where((_,j)=>j!=k).ToArray()));
                Number(panel,"Delay (s)",layer.delay,0,600,v=>ChangeMix(()=>layer.delay=v,false),"Offset from the beginning of the recording.");
                Number(panel,"Volume",layer.volume,0,1,v=>ChangeMix(()=>layer.volume=v,false),"Gain before the master sound volume.");
                Number(panel,"Pitch",layer.pitch,.1f,3,v=>ChangeMix(()=>layer.pitch=v,false),"Speed of this layer before overall pitch movement.");
                Number(panel,"Pan",layer.pan,-1,1,v=>ChangeMix(()=>layer.pan=v,false),"Left to right, from -1 to 1.");
            }
            Asset<AudioClip>(panel,"Add layer",null,c=>{if(c) ChangeMix(()=>cue.layers=cue.layers.Append(new SoundLayer{clip=c}).ToArray());});
        }
        void PresetBrowser(VisualElement panel)
        {
            var row=Row(panel);
            void Preset(string label,Func<Tone,Tone> apply)
            {
                Btn(row,label,()=>Change(()=>{cue.tone=apply(Tone.Default);cue.processing=Processing.Live;},true),"Try "+label+" in Live mode. Undo to restore your previous tone.");
            }
            Preset("Underwater",t=>{t.lowPass=720;t.bass=4;t.mix=.18f;t.damping=.9f;return t;});
            Preset("Cave",t=>{t.size=.92f;t.decay=3.8f;t.mix=.42f;t.preDelay=55;return t;});
            Preset("Radio",t=>{t.highPass=180;t.lowPass=5500;t.mid=4;t.midFrequency=1650;return t;});
            Preset("Telephone",t=>{t.highPass=400;t.lowPass=3200;t.mid=6;return t;});
            Preset("Distant explosion",t=>{t.bass=5;t.lowPass=1700;t.decay=2.2f;t.mix=.25f;return t;});
        }
    }
}
