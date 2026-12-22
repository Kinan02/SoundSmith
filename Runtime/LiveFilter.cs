using System.Threading;
using UnityEngine;
namespace Kinan.SoundSmith
{
    // Single writer on the main thread. The audio callback skips a torn snapshot.
    internal sealed class LiveFilter : MonoBehaviour
    {
        ToneProcessor processor;
        Tone pending;
        int version, generation, applied, current;
        volatile bool active;
        // Web builds never call OnAudioFilterRead. Sounds play dry there.
        internal static bool Supported =
#if UNITY_WEBGL && !UNITY_EDITOR
            false;
#else
            true;
#endif
        // Also called when the output sample rate changes. Publish again to resume processing.
        internal void Prepare(int rate)
        {
            active=false;
            processor=new ToneProcessor(rate);
        }
        internal void Publish(Tone settings, bool reset)
        {
            Interlocked.Increment(ref version);
            pending=settings;
            if(reset) generation++;
            Interlocked.Increment(ref version);
            active=true;
        }
        internal void Bypass() => active=false;
        void OnAudioFilterRead(float[] data,int channels)
        {
            if (!active) return;
            int v=Volatile.Read(ref version);
            if(v!=applied)
            {
                if((v&1)!=0) return;
                var snapshot=pending;
                int gen=generation;
                Thread.MemoryBarrier();
                if(v!=Volatile.Read(ref version)) return;
                processor.Configure(snapshot,gen!=current);
                current=gen;
                applied=v;
            }
            processor.Process(data,channels);
        }
    }
}
