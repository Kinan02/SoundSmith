using System;
using UnityEditor;
using UnityEngine;

namespace Kinan.SoundSmith.Editor
{
    /// <summary>One shared Edit Mode preview for the Inspector. Studio and the Quick Panel take over when they play.</summary>
    [InitializeOnLoad]
    internal static class InlinePreview
    {
        static Sound current;
        static int session;
        static uint seed;
        internal static event Action Changed;

        static InlinePreview()
        {
            seed=SoundDesign.Scramble(unchecked((uint)DateTime.UtcNow.Ticks));
            AssemblyReloadEvents.beforeAssemblyReload+=Stop;
            EditorApplication.playModeStateChanged+=_=>Stop();
        }
        internal static bool Playing(Sound sound) => sound && current==sound;
        internal static void Toggle(Sound sound)
        {
            bool stopping=Playing(sound);
            Stop();
            if(stopping || !sound) return;
            int index=SoundDesign.Pick(sound,SoundDesign.Next(ref seed),null);
            if(index<0)
            {
                Debug.LogWarning("SoundSmith • "+sound.name+" has no recording to play. Open it in SoundSmith Studio and add one.",sound);
                return;
            }
            SoundSmithStudio.EndStudioPreview();
            try { Audition.Play(sound,false,index,sound.startSeconds,seed,true); }
            catch(Exception e)
            {
                Debug.LogWarning("SoundSmith • Cannot preview "+sound.name+". "+e.GetBaseException().Message,sound);
                return;
            }
            current=sound;
            session=Audition.Session;
            EditorApplication.update+=Pump;
            Changed?.Invoke();
        }
        internal static void Stop()
        {
            if(current is null) return;
            current=null;
            EditorApplication.update-=Pump;
            // Leave the transport alone when another window has already started its own preview.
            if(session==Audition.Session) Audition.ClearCache();
            Changed?.Invoke();
        }
        static void Pump()
        {
            if(!current || session!=Audition.Session) { Stop(); return; }
            try
            {
                Audition.Pump();
                if(Audition.Finished || !Audition.Playing) Stop();
            }
            catch(Exception e) { Stop(); Debug.LogWarning("SoundSmith • "+e.GetBaseException().Message); }
        }
    }
}
