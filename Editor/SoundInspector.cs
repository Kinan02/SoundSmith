using System.Collections.Generic;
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
        internal static Button PlayButton(System.Func<Sound> target,bool label)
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
            if(s.spatialBlend>0) text+=$"   •   Range {s.farDistance:0.#}";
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
                    int cut=issue.IndexOf(" • ",System.StringComparison.Ordinal);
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
        static bool Spatial(AudioEmitter emitter) => emitter.spatial && emitter.sound && emitter.sound.spatialBlend>0;
        internal static string Hint(AudioEmitter emitter)
        {
            if(!emitter.sound) return "Assign a Sound to hear this emitter.";
            if(!Spatial(emitter)) return "Plays at the same level everywhere.";
            var s=emitter.sound;
            string past=s.rolloff==AudioRolloffMode.Linear && s.spatialBlend>=1 ? "silent past" : "range";
            return $"Full volume within {s.nearDistance:0.#} units, {past} {s.farDistance:0.#}. The circles in the Scene view show both.";
        }
        public override VisualElement CreateInspectorGUI()
        {
            var root=new VisualElement();
            InspectorElement.FillDefaultInspector(root,serializedObject,this);
            var hint=new HelpBox("",HelpBoxMessageType.Info){name="emitter-hint"};
            root.Add(hint);
            var row=new VisualElement{style={flexDirection=FlexDirection.Row,marginTop=4}};
            void Each(System.Action<AudioEmitter> action) { foreach(var t in targets) if(t) action((AudioEmitter)t); }
            row.Add(new Button(()=>Each(e=>e.Play())){text="Play in game",tooltip="Trigger this emitter through the voice pool"});
            row.Add(new Button(()=>Each(e=>e.Stop())){text="Stop",tooltip="Stop with the emitter's fade out"});
            root.Add(row);
            void Refresh()
            {
                if(!target) return;
                var emitter=(AudioEmitter)target;
                hint.style.display=targets.Length==1?DisplayStyle.Flex:DisplayStyle.None;
                hint.text=Hint(emitter);
                hint.messageType=emitter.sound?HelpBoxMessageType.Info:HelpBoxMessageType.Warning;
                row.style.display=Application.isPlaying && emitter.gameObject.scene.IsValid()?DisplayStyle.Flex:DisplayStyle.None;
            }
            Refresh();
            root.schedule.Execute(Refresh).Every(500);
            return root;
        }
    }
}
