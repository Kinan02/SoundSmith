using System;
using UnityEngine;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Kinan.SoundSmith.Editor")]
[assembly: InternalsVisibleTo("Kinan.SoundSmith.Editor.Tests")]
[assembly: InternalsVisibleTo("Kinan.SoundSmith.Tests")]

namespace Kinan.SoundSmith
{
    /// <summary>One Way holds its target. The two other paths continue across loops.</summary>
    public enum PitchPath { OneWay, BackAndForth, RandomGlide }

    /// <summary>A fixed overlay. Studio renders layers on save to keep a single voice per trigger.</summary>
    [Serializable]
    public sealed class SoundLayer
    {
        public AudioClip clip;
        [Min(0)] public float delay;
        [Range(.1f,3)] public float pitch=1;
        [Range(0,1)] public float volume=.5f;
        [Range(-1,1)] public float pan;
    }

    // Value type shared by the PCM preview and pooled sources. No per-frame memory or global RNG.
    internal readonly struct PitchMotion
    {
        readonly float from,to;
        readonly double time;
        readonly PitchPath path;
        readonly uint seed;
        internal bool Moving => time>0 && from!=to;
        internal PitchMotion(Sound s,uint seed,float variation=0)
        {
            this.seed=seed;
            time=s.pitchMovement ? Math.Max(.05,s.secondsPerMove) : 0;
            path=s.pitchPath;
            from=Mathf.Clamp((s.pitchMovement?s.pitchFrom:s.pitch)+variation,.1f,3);
            to=Mathf.Clamp(s.pitchTo+variation,.1f,3);
        }
        // A constant rate, set from code.
        internal PitchMotion(float rate)
        {
            from=to=Mathf.Clamp(rate,.1f,3);
            time=0; path=PitchPath.OneWay; seed=0;
        }
        // Random paths repeat after 256 moves, bounding seek work even for very late events.
        float Point(int n)
        {
            if(path==PitchPath.OneWay) return n==0 ? from : to;
            if(path==PitchPath.BackAndForth) return (n&1)==0 ? from : to;
            if((n&255)==0) return from;
            uint h=unchecked(seed+0x9e3779b9u*(uint)(n&255));
            h=unchecked((h^(h>>16))*0x7feb352du);
            h=unchecked((h^(h>>15))*0x846ca68bu);
            return from+(to-from)*((h^(h>>16))>>8)/16777216f;
        }
        internal float At(double elapsed)
        {
            if(!Moving || elapsed<=0) return from;
            if(path==PitchPath.OneWay && elapsed>=time) return to;
            double phase=(elapsed/time)%256;
            int n=(int)phase;
            float a=Point(n);
            return a+(Point(n+1)-a)*(float)(phase-n);
        }
        // Integral of the piecewise-linear rate, in source seconds.
        internal double Travel(double elapsed)
        {
            if(elapsed<=0) return 0;
            if(!Moving) return from*elapsed;
            if(path==PitchPath.OneWay && elapsed>=time) return (from+to)*.5*time+to*(elapsed-time);
            int cycle=path==PitchPath.RandomGlide ? 256 : 2;
            double steps=elapsed/time, periods=Math.Floor(steps/cycle);
            double remain=steps%cycle, distance=0;
            int whole=(int)remain;
            for(int i=0;i<(periods>0?cycle:whole);i++)
                distance+=(periods+(i<whole?1:0))*(Point(i)+Point(i+1))*.5;
            return time*(distance+(remain-whole)*(Point(whole)+At(elapsed))*.5);
        }
    }

    internal static class SoundDesign
    {
        internal static uint Next(ref uint state)
        {
            state^=state<<13; state^=state>>17; state^=state<<5;
            return state;
        }
        // Spread neighboring values across the whole range. Never returns zero, which would stall Next.
        internal static uint Scramble(uint h)
        {
            unchecked
            {
                h+=0x9e3779b9u;
                h=(h^(h>>16))*0x85ebca6bu;
                h=(h^(h>>13))*0xc2b2ae35u;
                h^=h>>16;
            }
            return h==0 ? 1 : h;
        }
        internal static float Range(ref uint seed,float amount) => ((Next(ref seed)>>8)*(2f/16777216)-1)*amount;
        internal static int Pick(Sound s,uint roll,AudioClip previous)
        {
            var clips=s.clips;
            if(clips==null || clips.Length==0) return -1;
            int first=(int)(roll%(uint)clips.Length);
            if(!previous && (s.weights==null || s.weights.Length==0) && clips[first]) return first;
            float total=0;
            int fallback=-1;
            for(int i=0;i<clips.Length;i++)
            {
                if(!clips[i] || s.Weight(i)<=0) continue;
                if(clips[i]==previous) { fallback=i; continue; }
                total+=s.Weight(i);
            }
            if(total<=0) return fallback;
            float target=total*((roll>>8)/16777216f);
            for(int i=0;i<clips.Length;i++)
            {
                if(!clips[i] || clips[i]==previous || s.Weight(i)<=0) continue;
                fallback=i;
                target-=s.Weight(i);
                if(target<0) return i;
            }
            return fallback;
        }
        internal static float Fade(AnimationCurve curve,float progress,bool fadeOut)
        {
            float t=Mathf.Clamp01(progress);
            return curve==null || curve.length<2 ? (fadeOut?1-t:t) : Mathf.Clamp01(curve.Evaluate(t));
        }
    }
}
