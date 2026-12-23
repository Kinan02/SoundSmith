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
        [SerializeField] string baseline, query="";
        Waveform currentWave;
        Label currentTime, cutLength;
        FloatField startField, endField;
        Button currentStop;
        int lastTick=-1;
        ListView library;
        Sound previousAsset, previousDraft;
        string previousBaseline;

        // Keep the most recent discarded draft alive across a switch so a single
        // Undo can bring that sound back without writing either asset.
        void ReleasePrevious()
        {
            if(previousDraft) DestroyImmediate(previousDraft);
            previousAsset=previousDraft=null;
            previousBaseline=null;
        }
        void RestoreAfterUndo()
        {
            if(previousDraft && previousAsset && previousBaseline!=Snapshot(previousDraft) &&
                !hasUnsavedChanges)
            {
                Stop(); Audition.ClearCache();
                if(cue && !EditorUtility.IsPersistent(cue)) DestroyImmediate(cue);
                asset=previousAsset; cue=previousDraft; baseline=previousBaseline;
                previousDraft=previousAsset=null;
                variation=0; original=false; playhead=cue.startSeconds;
                tab="Designer";
            }
        }

        // A private draft keeps Unity's project-wide saves from committing a preview.
        static string Snapshot(Sound sound)=>EditorJsonUtility.ToJson(sound);
        void Begin(Sound next)
        {
            Stop();
            Audition.ClearCache();
            if(cue && cue!=previousDraft && !EditorUtility.IsPersistent(cue)) DestroyImmediate(cue);
            asset=next;
            variation=0;
            original=false;
            cue=null;
            baseline=null;
            if(asset)
            {
                RecentSounds.Record(asset);
                cue=Instantiate(asset);
                cue.name=asset.name;
                cue.hideFlags=HideFlags.HideAndDontSave;
                baseline=Snapshot(cue);
                playhead=cue.startSeconds;
            }
            RefreshDirty();
        }
        void RefreshDirty()
        {
            hasUnsavedChanges=asset && cue && baseline!=Snapshot(cue);
            saveChangesMessage=hasUnsavedChanges?"Save changes to "+asset.name+"?":"";
            save?.SetEnabled(hasUnsavedChanges);
            discard?.SetEnabled(hasUnsavedChanges);
            Notice(hasUnsavedChanges?"Unsaved changes  /  "+asset.name:"Ready");
        }
        bool ResolveChanges()
        {
            if(!hasUnsavedChanges) return true;
            int choice=EditorUtility.DisplayDialogComplex("Unsaved changes",saveChangesMessage,"Save","Cancel","Discard");
            if(choice==1) return false;
            if(choice==0) SaveChanges();
            else
            {
                DiscardChanges();
                ReleasePrevious();
                previousDraft=cue; previousAsset=asset; previousBaseline=baseline;
            }
            return !hasUnsavedChanges;
        }
        bool SelectForEdit(Sound next)
        {
            if(next==asset && cue) return true;
            if(!ResolveChanges()) return false;
            Begin(next);
            return true;
        }
        public override void SaveChanges()
        {
            if(!asset || !cue) throw new InvalidOperationException("The selected Sound no longer exists.");
            if(!float.IsFinite(cue.startSeconds) || cue.startSeconds<0 ||
                cue.startSeconds>0 && cue.clips.Any(c=>c && c.length<=cue.startSeconds))
                throw new InvalidOperationException("Set Start before the end of every variation.");
            if(cue.Cut && cue.endSeconds<=cue.startSeconds) throw new InvalidOperationException("The end has to come after the start.");
            string path=AssetDatabase.GetAssetPath(asset);
            if(!AssetDatabase.IsOpenForEdit(asset) || !File.Exists(path) || new FileInfo(path).IsReadOnly)
                throw new IOException("Sound is read-only. Check file permissions before saving.");
            if(cue.processing==Processing.Baked && (cue.baked.Length!=cue.clips.Length || cue.baked.Any(c=>!c) || cue.bakeVersion!=AudioRender.Stamp(cue)))
                throw new InvalidOperationException("Baked sound is outdated. Choose Live or Dry before saving and bake again.");
            if(cue.clips.Length>0 && cue.clips.Any(c=>c) && !Enumerable.Range(0,cue.clips.Length).Any(i=>cue.clips[i] && cue.Weight(i)>0))
                throw new InvalidOperationException("Set at least one assigned variation to a positive weight.");
            PreparedAudio.Prepare(cue);
            string before=Snapshot(asset);
            try
            {
                EditorUtility.CopySerializedManagedFieldsOnly(cue,asset);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                if(EditorUtility.IsDirty(asset)) throw new IOException("Unity could not save "+path);
            }
            catch
            {
                EditorJsonUtility.FromJsonOverwrite(before,asset);
                throw;
            }
            baseline=Snapshot(cue);
            RecentSounds.Record(asset);
            if(!playing) { playhead=cue.startSeconds; RefreshTransport(); }
            base.SaveChanges();
            RefreshDirty();
            Notice("Saved  /  "+asset.name);
        }
        public override void DiscardChanges()
        {
            if(asset && cue)
            {
                Undo.IncrementCurrentGroup();
                Undo.RegisterCompleteObjectUndo(cue,"Discard Sound edits");
                EditorUtility.CopySerializedManagedFieldsOnly(asset,cue);
                variation=0;
                baseline=Snapshot(cue);
                Undo.IncrementCurrentGroup();
                if(playing && Clip) Safe(Preview); else Stop();
                SyncPreview();
            }
            base.DiscardChanges();
            RebuildInPlace();
            Notice("Discarded changes  /  Undo to restore");
        }
        void Bake()
        {
            if(hasUnsavedChanges)
            {
                if(!EditorUtility.DisplayDialog("Save before baking?","Save the current settings for "+asset.name+" before creating WAV files?","Save & Bake","Cancel")) return;
                SaveChanges();
            }
            Stop(); Audition.ClearCache();
            try { AudioRender.Bake(asset); }
            catch(Exception e) { Notice("Settings saved. Bake failed: "+e.Message); return; }
            Begin(asset); RebuildInPlace();
            Notice("Baked into Assets/SoundSmith/Baked");
        }

        void Library()
        {
            Heading("Sound Library","Click a waveform to listen. Open a sound to edit its tone and playback.");
            var tools=Row(page);
            var drop=Asset<AudioClip>(tools,"Drop audio here",null,c=>{if(c) Safe(()=>NewSound(c));});
            drop.tooltip="Drop an audio clip or choose a recording to create a Sound.";
            drop.style.flexGrow=1;
            Btn(tools,"+  New Sound",()=>NewSound(null),"Create an empty Sound.",true);
            var search=new TextField("Search sounds"){value=query};
            page.Add(search);
            // The full name, because a game may have a Sound type of its own and Unity would look for that one.
            var sounds=AssetDatabase.FindAssets("t:"+typeof(Sound).FullName,new[]{"Assets"})
                .Select(id=>AssetDatabase.LoadAssetAtPath<Sound>(AssetDatabase.GUIDToAssetPath(id)))
                .Where(s=>s).OrderBy(s=>s.name).ToArray();
            var empty=Text(page,"");
            library=new ListView{selectionType=SelectionType.None,virtualizationMethod=CollectionVirtualizationMethod.DynamicHeight,
                fixedItemHeight=196,makeItem=()=>new VisualElement()};
            library.style.flexGrow=1;
            library.style.minHeight=180;
            library.AddToClassList("library");
            page.Add(library);
            page.AddToClassList("library-page");
            page.contentContainer.style.flexGrow=1;
            page.contentContainer.style.flexBasis=0;
            library.bindItem=(row,i)=>{
                row.Clear();
                var sound=(Sound)library.itemsSource[i];
                if(!sound) return;
                bool selected=sound==asset && cue;
                var active=selected?cue:sound;
                var clip=selected?Clip:active.clips?.FirstOrDefault();
                var card=Box(row,"card");
                card.EnableInClassList("selected",selected);
                var strip=Row(card);
                var name=Btn(strip,sound.name,()=>SelectSound(sound),"Edit "+AssetDatabase.GetAssetPath(sound));
                name.AddToClassList("sound-name");
                Btn(strip,"Play",()=>WithSound(sound,()=>{ original=false; playhead=cue.startSeconds; Preview(); }),"Play the edited sound.",true).SetEnabled(clip);
                var stop=Btn(strip,"Stop",Stop);
                stop.SetEnabled(selected && playing);
                if(selected) currentStop=stop;
                LoopControl(strip,sound);
                DeleteButton(strip,sound);
                var uses=SoundUses.Of(sound);
                var where=Row(card);
                Text(where,uses.Count==0?"Nobody plays this yet":"Played by  "+uses[0].who+"  •  "+uses[0].how+(uses.Count>1?$"  •  and {uses.Count-1} more":"")).name="played-by";
                Space(where);
                Btn(where,"Attach",()=>AttachToSelection(sound),"Add this Sound to the object selected in the Hierarchy. You can also drag the Sound from the Project window onto an object.");
                if(clip) Transport(card,sound,clip,false);
                else Text(card,"No audio assigned. Open the sound to add a clip.");
            };
            void List(string text)
            {
                query=text??"";
                library.itemsSource=sounds.Where(s=>s && s.name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                empty.text=library.itemsSource.Count==0?"No matches. Add a recording above or change your search.":library.itemsSource.Count+" sounds";
            }
            List(query);
            search.RegisterValueChangedCallback(e=>List(e.newValue));
        }
        void WithSound(Sound sound,Action action)
        {
            bool switched=sound!=asset;
            if(!SelectForEdit(sound)) { library?.RefreshItems(); return; }
            try { action(); }
            finally
            {
                if(switched && tab=="Library") { RefreshDirty(); library?.RefreshItems(); }
                RefreshTransport();
            }
        }
        void LoopControl(VisualElement row,Sound sound)
        {
            var toggle=new Toggle{text="Loop",value=sound==asset?cue.loop:sound.loop,
                tooltip=Tips?"Repeat the sound or its selected loop region. Save to apply in game.":""};
            toggle.AddToClassList("loop");
            toggle.RegisterValueChangedCallback(e=>{
                bool next=e.newValue;
                toggle.SetValueWithoutNotify(e.previousValue);
                Safe(()=>WithSound(sound,()=>{
                    ChangeMix(()=>cue.loop=next,tab=="Designer");
                    toggle.SetValueWithoutNotify(next);
                }));
            });
            row.Add(toggle);
        }
        void Transport(VisualElement parent,Sound sound,AudioClip clip,bool designer)
        {
            if(!clip) return;
            bool selected=sound==asset;
            float seconds=selected?playhead:sound.startSeconds;
            var waveform=new Waveform(clip,seconds,selected?cue.startSeconds:sound.startSeconds,time=>
                Safe(()=>WithSound(sound,()=>{playhead=time;if(!designer)original=false;Preview();})));
            var shown=selected?cue:sound;
            if(shown.loop && shown.loopRegion) waveform.Region(shown.loopStart,shown.loopEnd);
            bool cuts=!(shown.loop && shown.loopRegion);
            waveform.Cut(shown.startSeconds,cuts?shown.endSeconds:0,designer && cuts?(a,b)=>Safe(()=>SetCut(a,b)):null);
            parent.Add(waveform);
            var line=Row(parent);
            var clock=Text(line,Clock(seconds,clip),"pill");
            Space(line);
            if(selected) { currentWave=waveform; currentTime=clock; lastTick=-1; }
            if(designer)
            {
                FloatField Edge(string label,float value,Action<float> apply,string tip)
                {
                    var field=new FloatField(label){value=value,isDelayed=true,tooltip=Tips?tip:"",formatString="0.00"};
                    field.AddToClassList("edge");
                    field.RegisterValueChangedCallback(e=>Safe(()=>{
                        try { apply(float.IsFinite(e.newValue)?Mathf.Max(0,e.newValue):0); }
                        finally { RefreshCut(); }
                    }));
                    line.Add(field);
                    return field;
                }
                startField=Edge("Start (s)",0,v=>SetCut(v,cue.endSeconds),"The game starts here. Drag the left handle or type a time.");
                Btn(line,"Set Start",()=>SetStart(playhead),"Use the current position when played in game. Save to commit.");
                endField=Edge("End (s)",0,v=>SetCut(cue.startSeconds,v),"The game stops here. Drag the right handle or type a time. 0 plays to the end.");
                Btn(line,"Set End",()=>SetCut(cue.startSeconds,playhead),"Stop at the current position when played in game. Save to commit.");
                Btn(line,"Reset",()=>SetCut(0,0),"Play the whole recording again.");
                endField.SetEnabled(cuts);
                cutLength=Text(parent,"");
                RefreshCut();
            }
            else Text(line,sound.bus+"   /   "+Path.GetExtension(AssetDatabase.GetAssetPath(clip)).TrimStart('.').ToUpperInvariant(),"muted");
        }
        static string Clock(float seconds,AudioClip clip)=>Waveform.Time(seconds)+"  /  "+Waveform.Time(clip.length);
        void SetStart(float time) => SetCut(time,cue.endSeconds);
        // Both points live in the Sound. The recording itself is never changed.
        internal void SetCut(float start,float end)
        {
            var lengths=cue.clips.Where(c=>c).Select(c=>c.length).ToArray();
            if(start<0 || lengths.Any(l=>start>=l)) throw new InvalidOperationException("Choose a start within every variation.");
            if(lengths.Length>0 && end>=lengths.Max()) end=0;
            if(end>0 && end<start+.01f) throw new InvalidOperationException("The end has to come after the start.");
            void Edit() { cue.startSeconds=start; cue.endSeconds=end; }
            // Loops and bakes hold a rendered copy of the selected part, so the preview has to be rendered again.
            if((cue.Cut || end>0) && (cue.loop || cue.processing==Processing.Baked)) ChangeMix(Edit,false); else Change(Edit);
            if(!playing) playhead=start;
            RefreshCut();
            RefreshTransport();
        }
        void RefreshCut()
        {
            if(!cue || startField==null) return;
            startField.SetValueWithoutNotify(cue.startSeconds);
            endField.SetValueWithoutNotify(cue.endSeconds);
            currentWave?.Cut(cue.startSeconds,cue.loop && cue.loopRegion?0:cue.endSeconds,cue.loop && cue.loopRegion?null:(a,b)=>Safe(()=>SetCut(a,b)));
            float length=Clip?Clip.length:0, stop=cue.Cut?Mathf.Min(length,cue.endSeconds):length;
            cutLength.text=cue.loop && cue.loopRegion ? "The loop region below decides which part repeats." :
                cue.Cut ? $"Plays {stop-cue.startSeconds:0.00} s of {length:0.00} s. "+(cue.loop?"Save renders this part as a loop without a gap.":"The recording itself is unchanged.") :
                "Drag the handles at both ends of the waveform to play only a part of the recording.";
        }
        void RefreshTransport()
        {
            if(!cue || !Clip || currentWave==null || currentWave.panel==null) return;
            currentWave.Move(playhead,cue.startSeconds);
            currentStop?.SetEnabled(playing);
            int tick=(int)(playhead*10);
            if(lastTick!=tick)
            {
                lastTick=tick;
                currentTime.text=Clock(playhead,Clip);
            }
        }
    }
}
