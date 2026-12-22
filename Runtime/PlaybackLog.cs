#if UNITY_EDITOR
using UnityEngine;

namespace Kinan.SoundSmith
{
    // Do not retain asset references or build strings on the playback path.
    internal static class PlaybackLog
    {
        internal struct Entry
        {
            internal EntityId sound;
            internal string result;
            internal int voice;
            internal double time;
        }
        static readonly Entry[] entries=new Entry[128];
        static int next;
        internal static int Count { get; private set; }
        internal static int Revision { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Clear() { next=Count=0; Revision++; }
        internal static Entry Latest(int offset) => entries[(next-1-offset)&127];
        internal static void Record(Sound s,string result,int id)
        {
            entries[next]=new Entry {sound=s?s.GetEntityId():default,result=result,voice=id+1,time=AudioSettings.dspTime};
            next=(next+1)&127;
            if(Count<128) Count++;
            Revision++;
        }
    }
}
#endif
