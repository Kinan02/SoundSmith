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
        const int UsesShown=6;
        VisualElement usesPanel;
        void AttachTo(Sound sound,GameObject target,bool child)
        {
            if(!sound) throw new InvalidOperationException("Save the Sound first.");
            if(!target) throw new InvalidOperationException("Select an object in the Hierarchy first.");
            var emitter=SoundAttach.Attach(sound,target,child);
            RefreshUses();
            Notice("Attached "+sound.name+" to "+target.name+(child?" as a child object":"")+"   /   Undo to remove");
            EditorGUIUtility.PingObject(emitter.gameObject);
        }
        void AttachToSelection(Sound sound) => AttachTo(sound,Selection.activeGameObject,true);

        void WhereItPlays()
        {
            var panel=Section("Where it plays","Who plays this Sound, and when. Read from your scenes, prefabs and button events.");
            Choice(panel,"Play as",cue.playAs,e=>Change(()=>cue.playAs=(PlayAs)e,true),
                "3D comes from the object and gets quieter with distance. 2D is equally loud everywhere, for music and menus. An emitter can override this.").name="play-as";
            usesPanel=Box(panel,"uses");
            DrawUses();
            var row=Row(panel);
            var target=new ObjectField("Attach to"){objectType=typeof(GameObject),allowSceneObjects=true,value=Selection.activeGameObject,
                tooltip=Tips?"Choose an object from the Hierarchy. You can also drag the Sound from the Project window onto it.":""};
            target.style.flexGrow=1;
            row.Add(target);
            Btn(row,"As a child",()=>AttachTo(asset,target.value as GameObject,true),"Create a child object with an Audio Emitter. Move it to where the sound comes from, such as the hood of a car.",true);
            Btn(row,"On the object",()=>AttachTo(asset,target.value as GameObject,false),"Add the Audio Emitter to the object itself. Use this for collisions and triggers.");
            var notes=new TextField("Notes"){value=cue.notes,multiline=true,isDelayed=true,
                tooltip=Tips?"For sounds played only from code, or anything your team should know. Example: Boss, when his health drops below 20%.":""};
            notes.name="notes";
            notes.RegisterValueChangedCallback(e=>Change(()=>cue.notes=e.newValue));
            panel.Add(notes);
        }
        void DrawUses()
        {
            usesPanel.Clear();
            var uses=SoundUses.Of(asset);
            if(uses.Count==0) { Text(usesPanel,"Nobody plays this yet. Attach it below, or play it from a script and leave a note."); return; }
            foreach(var use in uses.Take(UsesShown))
            {
                var line=Row(usesPanel);
                line.style.flexWrap=Wrap.NoWrap;
                var text=Text(line,use.who+"   in   "+use.place+"\n"+use.how,"use");
                text.style.flexGrow=1; text.style.flexShrink=1;
                Btn(line,"Show",()=>SoundUses.Show(use),use.target?"Select it":"Open the scene and select it");
            }
            if(uses.Count>UsesShown) Text(usesPanel,$"and {uses.Count-UsesShown} more");
        }
        // Several edits often arrive together. Redraw once, and never while a row is being used.
        void UsesChanged()
        {
            if(rootVisualElement==null || page==null) return;
            rootVisualElement.schedule.Execute(RefreshUses).StartingIn(300);
        }
        void RefreshUses()
        {
            if(welcome) return;
            if(tab=="Designer" && usesPanel?.panel!=null && asset) DrawUses();
            else if(tab=="Library" && !playing) library?.RefreshItems();
        }
    }
}
