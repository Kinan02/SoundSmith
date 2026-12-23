using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Kinan.SoundSmith.Editor
{
    /// <summary>Puts a Sound on a GameObject: from Studio, the GameObject menu or by dragging it into the Hierarchy or Scene.</summary>
    internal static class SoundAttach
    {
        [InitializeOnLoadMethod]
        static void Register()
        {
            DragAndDrop.AddDropHandlerV2(DropInHierarchy);
            DragAndDrop.AddDropHandlerV2(DropInScene);
        }
        /// <summary>Adds an emitter to a new child, or to the object itself. A null target creates a root object.</summary>
        internal static AudioEmitter Attach(Sound sound,GameObject target,bool child,Vector3? position=null)
        {
            if(target && EditorUtility.IsPersistent(target))
                throw new InvalidOperationException("Open the prefab first, or choose an object from the Hierarchy.");
            Undo.IncrementCurrentGroup();
            string label="Attach "+(sound?sound.name:"Audio Emitter");
            GameObject host=target;
            if(child || !target)
            {
                var parent=target?target.transform:null;
                host=new GameObject(GameObjectUtility.GetUniqueNameForSibling(parent,sound?sound.name:"Audio Emitter"));
                if(parent) { host.transform.SetParent(parent,false); host.layer=target.layer; }
                else StageUtility.PlaceGameObjectInCurrentStage(host);
                if(position.HasValue) host.transform.position=position.Value;
                Undo.RegisterCreatedObjectUndo(host,label);
            }
            var emitter=Undo.AddComponent<AudioEmitter>(host);
            Undo.RecordObject(emitter,label);
            emitter.sound=sound;
            PrefabUtility.RecordPrefabInstancePropertyModifications(emitter);
            Undo.SetCurrentGroupName(label);
            Selection.activeGameObject=host;
            return emitter;
        }
        [MenuItem("GameObject/Audio/SoundSmith Emitter",false,10)]
        static void Create(MenuCommand command) => Attach(Selection.activeObject as Sound,command.context as GameObject,true);

        static Sound[] Dragged() => DragAndDrop.objectReferences.OfType<Sound>().ToArray();
        internal static DragAndDropVisualMode DropInHierarchy(EntityId over,HierarchyDropFlags mode,Transform forced,bool perform)
        {
            var sounds=Dragged();
            if(sounds.Length==0) return DragAndDropVisualMode.None;
            if(!perform) return DragAndDropVisualMode.Copy;
            var target=forced?forced.gameObject:EditorUtility.EntityIdToObject(over) as GameObject;
            // Dropping between two rows means "next to this object", not "inside it".
            if(!forced && target && (mode&HierarchyDropFlags.DropUpon)==0)
                target=target.transform.parent?target.transform.parent.gameObject:null;
            foreach(var sound in sounds) Attach(sound,target,true);
            return DragAndDropVisualMode.Copy;
        }
        internal static DragAndDropVisualMode DropInScene(Object upon,Vector3 world,Vector2 view,Transform forced,bool perform)
        {
            var sounds=Dragged();
            if(sounds.Length==0) return DragAndDropVisualMode.None;
            if(perform) foreach(var sound in sounds) Attach(sound,forced?forced.gameObject:upon as GameObject,true,world);
            return DragAndDropVisualMode.Copy;
        }
    }
}
