using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace Kinan.SoundSmith
{
    // Explains setup mistakes that would otherwise only be heard as silence. Absent from release builds.
    internal static class PlaybackWarnings
    {
        const int Anonymous=5;
        static readonly HashSet<(EntityId,string)> seen=new HashSet<(EntityId,string)>();
        static readonly Dictionary<string,int> repeats=new Dictionary<string,int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Clear() { seen.Clear(); repeats.Clear(); }

        // Once per object and reason. Without an object each caller matters, so allow a few.
        [Conditional("UNITY_EDITOR"),Conditional("DEVELOPMENT_BUILD")]
        internal static void Once(Object context,string reason,string help)
        {
            if(context)
            {
                if(seen.Add((context.GetEntityId(),reason))) Debug.LogWarning("SoundSmith • "+context.name+" "+help,context);
                return;
            }
            repeats.TryGetValue(reason,out int count);
            if(count>=Anonymous) return;
            repeats[reason]=count+1;
            Debug.LogWarning("SoundSmith • "+help);
        }
    }
}
