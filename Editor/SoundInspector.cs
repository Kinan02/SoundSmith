using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kinan.SoundSmith.Editor
{
    /// <summary>Listen to a Sound and open it in Studio without leaving the Inspector.</summary>
    [CustomEditor(typeof(Sound)),CanEditMultipleObjects]
    internal sealed class SoundInspector : UnityEditor.Editor
    {
        [OnOpenAsset]
        static bool OpenInStudio(EntityId id,int line)
        {
            if(!(EditorUtility.EntityIdToObject(id) is Sound sound)) return false;
            Edit(sound);
            return true;
        }
        internal static void Edit(Sound sound)
        {
            var studio=SoundSmithStudio.Open();
            studio.Focus();
            studio.Safe(()=>studio.EditFromToolbar(sound));
        }
        internal static Button PlayButton(Func<Sound> target,bool label)
        {
            var button=new Button(()=>InlinePreview.Toggle(target())){name="sound-play"};
            void Refresh()
            {
                bool playing=InlinePreview.Playing(target());
                button.text=label ? playing?"■  Stop":"▶  Play" : playing?"■":"▶";
                button.tooltip=playing ? "Stop the preview" : "Play one take of the saved Sound";
                button.SetEnabled(target());
            }
            button.RegisterCallback<AttachToPanelEvent>(_=>{ InlinePreview.Changed+=Refresh; Refresh(); });
            button.RegisterCallback<DetachFromPanelEvent>(_=>{
                InlinePreview.Changed-=Refresh;
                if(InlinePreview.Playing(target())) InlinePreview.Stop();
            });
            button.schedule.Execute(()=>button.SetEnabled(target())).Every(250);
            Refresh();
            return button;
        }

        internal static string Summary(Sound s)
        {
            int clips=s.clips?.Length??0;
            string text=$"{clips} {(clips==1?"recording":"recordings")}   •   {s.bus}   •   {s.processing}";
            if(s.loop) text+=s.loopRegion?"   •   Loop region":"   •   Loop";
            if(s.layers!=null && s.layers.Length>0) text+=$"   •   {s.layers.Length} {(s.layers.Length==1?"layer":"layers")}";
            text+=s.playAs==PlayAs.TwoD || s.spatialBlend<=0 ? "   •   2D" : $"   •   3D, range {s.farDistance:0.#}";
            if(s.Cut) text+=$"   •   Cut to {s.startSeconds:0.##}–{s.endSeconds:0.##} s";
            return text;
        }
        public override VisualElement CreateInspectorGUI()
        {
            var root=new VisualElement();
            if(targets.Length>1)
            {
                InspectorElement.FillDefaultInspector(root,serializedObject,this);
                return root;
            }
            var sound=(Sound)target;
            var row=new VisualElement{style={flexDirection=FlexDirection.Row,marginTop=4,marginBottom=4}};
            var play=PlayButton(()=>target as Sound,true);
            play.style.width=90; play.style.height=26;
            var open=new Button(()=>Edit(sound)){text="Open in Studio",tooltip="Edit with live preview, undo and safe drafts"};
            open.style.flexGrow=1; open.style.height=26;
            row.Add(play); row.Add(open);
            root.Add(row);
            var summary=new Label{style={whiteSpace=WhiteSpace.Normal,marginLeft=4,marginBottom=4,opacity=.8f}};
            root.Add(summary);
            var issues=new VisualElement{name="sound-issues"};
            root.Add(issues);
            void Refresh()
            {
                if(!sound) return;
                summary.text=Summary(sound);
                issues.Clear();
                var found=new List<string>();
                AudioAudit.Inspect(sound,found);
                foreach(var issue in found)
                {
                    int cut=issue.IndexOf(" • ",StringComparison.Ordinal);
                    issues.Add(new HelpBox(cut<0?issue:issue.Substring(cut+3),HelpBoxMessageType.Warning));
                }
            }
            Refresh();
            root.TrackSerializedObjectValue(serializedObject,_=>Refresh());
            var values=new Foldout{text="All values",value=false,viewDataKey="SoundSmith.AllValues"};
            values.Add(new HelpBox("Studio renders layers and loop regions when you save. Edit those there.",HelpBoxMessageType.Info));
            InspectorElement.FillDefaultInspector(values,serializedObject,this);
            root.Add(values);
            return root;
        }
    }

    /// <summary>Adds play and edit buttons beside every Sound field in the Inspector.</summary>
    [CustomPropertyDrawer(typeof(Sound))]
    internal sealed class SoundDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var row=new VisualElement{style={flexDirection=FlexDirection.Row}};
            var field=new ObjectField(preferredLabel){objectType=typeof(Sound),allowSceneObjects=false};
            field.AddToClassList(ObjectField.alignedFieldUssClassName);
            field.style.flexGrow=1; field.style.flexShrink=1;
            field.BindProperty(property);
            row.Add(field);
            Sound Value() => field.value as Sound;
            var play=SoundInspector.PlayButton(Value,false);
            play.style.width=24; play.style.marginLeft=2; play.style.marginRight=0;
            row.Add(play);
            var edit=new Button(()=>{ if(Value()) SoundInspector.Edit(Value()); })
                {name="sound-edit",text="Edit",tooltip="Open this Sound in SoundSmith Studio"};
            edit.style.marginLeft=2; edit.style.marginRight=0;
            edit.SetEnabled(property.objectReferenceValue);
            field.RegisterValueChangedCallback(e=>edit.SetEnabled(e.newValue));
            row.Add(edit);
            return row;
        }
        // Used by custom inspectors that still draw with IMGUI.
        public override void OnGUI(Rect position,SerializedProperty property,GUIContent label)
        {
            const float play=24, edit=38, gap=2;
            var sound=property.objectReferenceValue as Sound;
            var field=new Rect(position.x,position.y,position.width-play-edit-gap*2,EditorGUIUtility.singleLineHeight);
            EditorGUI.ObjectField(field,property,typeof(Sound),label);
            using(new EditorGUI.DisabledScope(!sound))
            {
                if(GUI.Button(new Rect(field.xMax+gap,field.y,play,field.height),InlinePreview.Playing(sound)?"■":"▶",EditorStyles.miniButton))
                    InlinePreview.Toggle(sound);
                if(GUI.Button(new Rect(field.xMax+gap*2+play,field.y,edit,field.height),"Edit",EditorStyles.miniButton))
                    SoundInspector.Edit(sound);
            }
        }
    }

    [CustomEditor(typeof(AudioEmitter)),CanEditMultipleObjects]
    internal sealed class AudioEmitterInspector : UnityEditor.Editor
    {
        static readonly Color Near=new Color(1,.73f,.35f,.9f), Far=new Color(.33f,.84f,.77f,.75f);
        // Drawn while selected, so a level full of emitters stays readable.
        [DrawGizmo(GizmoType.InSelectionHierarchy)]
        static void Range(AudioEmitter emitter,GizmoType type)
        {
            if(!Spatial(emitter)) return;
            var at=emitter.transform.position;
            void Circles(float radius,Color color)
            {
                Handles.color=color;
                Handles.DrawWireDisc(at,Vector3.up,radius);
                Handles.DrawWireDisc(at,Vector3.right,radius);
                Handles.DrawWireDisc(at,Vector3.forward,radius);
            }
            Circles(emitter.sound.nearDistance,Near);
            Circles(emitter.sound.farDistance,Far);
        }
        static bool Spatial(AudioEmitter emitter) => emitter.sound && emitter.Is3D;
        // Physics modules can be disabled in a project, so look colliders up by name.
        static bool HasCollider(AudioEmitter emitter) =>
            emitter.GetComponents<Component>().Any(c=>c && (c.GetType().Name.Contains("Collider") || c.GetType().Name=="CharacterController"));
        internal static string Hint(AudioEmitter emitter)
        {
            if(!emitter.sound) return "Assign a Sound to hear this emitter.";
            if(!Spatial(emitter)) return "2D. Plays at the same level everywhere.";
            var s=emitter.sound;
            string past=s.rolloff==AudioRolloffMode.Linear && s.spatialBlend>=1 ? "silent past" : "range";
            return $"3D. Full volume within {s.nearDistance:0.#} m, {past} {s.farDistance:0.#} m. The circles in the Scene view show both.";
        }
        internal static string Problem(AudioEmitter emitter)
        {
            var when=emitter.StartsWhen;
            if((when==PlayWhen.Collision || when==PlayWhen.Trigger) && !HasCollider(emitter))
                return "Add a Collider to this object"+(when==PlayWhen.Trigger?" and turn on Is Trigger":"")+". One of the two objects also needs a Rigidbody.";
            if(emitter.voice==EmitterVoice.Shared && emitter.source)
                return "The AudioSource on this object is not used while the voice is Shared. You can remove it.";
            return "";
        }
        // The dropdowns also show choices saved by 0.3 as checkboxes, and replace them once you pick something.
        EnumField Choice(string label,string name,Func<AudioEmitter,Enum> read,Action<SerializedObject,int> write,string tip)
        {
            var field=new EnumField(label,read((AudioEmitter)target)){name=name,tooltip=tip};
            field.AddToClassList(EnumField.alignedFieldUssClassName);
            field.RegisterValueChangedCallback(e=>{
                serializedObject.Update();
                write(serializedObject,Convert.ToInt32(e.newValue));
                serializedObject.ApplyModifiedProperties();
            });
            void Refresh()
            {
                if(!target) return;
                var value=read((AudioEmitter)target);
                field.SetValueWithoutNotify(value);
                field.showMixedValue=targets.Any(t=>t && !Equals(read((AudioEmitter)t),value));
            }
            field.schedule.Execute(Refresh).Every(250);
            Refresh();
            return field;
        }
        static EmitterPlayAs ShownPlayAs(AudioEmitter e) => e.spatial ? e.playAs : EmitterPlayAs.TwoD;
        // An own voice should be there to see and to add filters to, not only appear while playing.
        internal static void GiveOwnSource(AudioEmitter emitter)
        {
            if(emitter.voice!=EmitterVoice.Own || emitter.source) return;
            var source=emitter.GetComponent<AudioSource>();
            if(!source)
            {
                source=Undo.AddComponent<AudioSource>(emitter.gameObject);
                source.playOnAwake=false;
            }
            Undo.RecordObject(emitter,"Use own voice");
            emitter.source=source;
            PrefabUtility.RecordPrefabInstancePropertyModifications(emitter);
        }
        public override VisualElement CreateInspectorGUI()
        {
            var root=new VisualElement();
            PropertyField Field(string property,string label=null)
            {
                var f=label==null?new PropertyField(serializedObject.FindProperty(property)):new PropertyField(serializedObject.FindProperty(property),label);
                root.Add(f);
                return f;
            }
            Field("sound");
            root.Add(Choice("Play as","emitter-play-as",e=>ShownPlayAs(e),(o,v)=>{
                o.FindProperty("spatial").boolValue=true; o.FindProperty("playAs").intValue=v;
            },"3D comes from this object and gets quieter with distance. 2D is equally loud everywhere."));
            root.Add(Choice("When to play","emitter-when",e=>e.StartsWhen,(o,v)=>{
                o.FindProperty("playOnEnable").boolValue=true; o.FindProperty("playWhen").intValue=v;
            },"Play can also be called from a script or a button event, whatever you choose here."));
            var tag=new DropdownField("Only for tag"){tooltip="React only to objects with this tag."};
            tag.AddToClassList(DropdownField.alignedFieldUssClassName);
            const string any="Any object";
            tag.choices=new[]{any}.Concat(UnityEditorInternal.InternalEditorUtility.tags).ToList();
            tag.RegisterValueChangedCallback(e=>{
                serializedObject.Update();
                serializedObject.FindProperty("onlyTag").stringValue=e.newValue==any?"":e.newValue;
                serializedObject.ApplyModifiedProperties();
            });
            root.Add(tag);
            var exit=Field("stopOnExit");
            Field("stopOnDisable"); Field("fadeOut");
            Field("voice").RegisterValueChangeCallback(_=>{
                foreach(var t in targets) if(t && !EditorUtility.IsPersistent(t)) GiveOwnSource((AudioEmitter)t);
            });
            var source=Field("source","Audio Source");
            var hint=new HelpBox("",HelpBoxMessageType.Info){name="emitter-hint"};
            var problem=new HelpBox("",HelpBoxMessageType.Warning){name="emitter-problem"};
            root.Add(hint); root.Add(problem);
            var row=new VisualElement{style={flexDirection=FlexDirection.Row,marginTop=4}};
            void Each(Action<AudioEmitter> action) { foreach(var t in targets) if(t) action((AudioEmitter)t); }
            row.Add(new Button(()=>Each(e=>e.Play())){text="Play in game",tooltip="Trigger this emitter as the game would"});
            row.Add(new Button(()=>Each(e=>e.Stop())){text="Stop",tooltip="Stop with the emitter's fade out"});
            root.Add(row);
            void Show(VisualElement e,bool visible) => e.style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
            void Refresh()
            {
                if(!target) return;
                var emitter=(AudioEmitter)target;
                bool contact=emitter.StartsWhen==PlayWhen.Collision || emitter.StartsWhen==PlayWhen.Trigger;
                Show(tag,contact); Show(exit,contact); Show(source,emitter.voice==EmitterVoice.Own);
                tag.SetValueWithoutNotify(string.IsNullOrEmpty(emitter.onlyTag)?any:emitter.onlyTag);
                Show(hint,targets.Length==1);
                hint.text=Hint(emitter);
                hint.messageType=emitter.sound?HelpBoxMessageType.Info:HelpBoxMessageType.Warning;
                problem.text=Problem(emitter);
                Show(problem,targets.Length==1 && problem.text!="");
                Show(row,Application.isPlaying && emitter.gameObject.scene.IsValid());
            }
            Refresh();
            root.schedule.Execute(Refresh).Every(250);
            return root;
        }
    }
}
