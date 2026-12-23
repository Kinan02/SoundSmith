using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Kinan.SoundSmith.Editor
{
    internal static class PreparedAudio
    {
        internal static float[] Samples(AudioClip clip)
        {
            if(!clip || clip.channels>2) throw new InvalidOperationException("Choose a mono or stereo recording for rendering.");
            if(clip.loadType==AudioClipLoadType.DecompressOnLoad) return AudioRender.Read(clip);
            using var input=Audition.DecodeImport(clip,AssetDatabase.GetAssetPath(clip));
            if((long)input.frames*input.channels>32000000) throw new InvalidOperationException("Use a shorter source (up to 32 million samples).");
            var data=new float[input.frames*input.channels];
            var block=new float[input.block*input.channels];
            for(int i=0;i<input.frames;i+=input.block)
            {
                input.Read(block,i);
                Array.Copy(block,0,data,i*input.channels,Math.Min(block.Length,data.Length-i*input.channels));
            }
            return data;
        }

        // Match average energy to the quietest non-silent take, without boosting noise or clipping.
        internal static float[] Balance(AudioClip[] clips)
        {
            var rms=new float[clips.Length];
            float target=float.MaxValue;
            for(int i=0;i<clips.Length;i++)
            {
                var samples=Samples(clips[i]);
                double sum=0;
                foreach(float sample in samples) sum+=sample*sample;
                rms[i]=(float)Math.Sqrt(sum/samples.Length);
                if(rms[i]>.0001f) target=Math.Min(target,rms[i]);
            }
            for(int i=0;i<rms.Length;i++) rms[i]=rms[i]>.0001f ? target/rms[i] : 1;
            return rms;
        }

        internal static float[] Mix(Sound sound,int index,out int channels)
        {
            var clip=sound.clips[index];
            var data=Samples(clip);
            int rate=clip.frequency;
            channels=clip.channels;
            if(sound.layers is {Length:>0})
            {
                int frames=clip.samples;
                foreach(var layer in sound.layers)
                {
                    if(layer==null || !layer.clip) throw new InvalidOperationException("Assign every layer or remove empty layers.");
                    double end=rate*((double)layer.delay+layer.clip.length/Mathf.Clamp(layer.pitch,.1f,3));
                    if(!double.IsFinite(end) || end>16000000 || layer.delay<0) throw new InvalidOperationException("Check layer length and delay.");
                    frames=Math.Max(frames,(int)Math.Ceiling(end));
                }
                if(frames>16000000) throw new InvalidOperationException("Layered mixes support up to 16 million stereo frames.");
                var mix=new float[frames*2];
                for(int f=0;f<clip.samples;f++)
                {
                    mix[f*2]=data[f*channels];
                    mix[f*2+1]=data[f*channels+channels-1];
                }
                foreach(var layer in sound.layers)
                {
                    float[] overlay=Samples(layer.clip);
                    int n=layer.clip.channels;
                    double step=layer.clip.frequency*(double)Mathf.Clamp(layer.pitch,.1f,3)/rate;
                    float left=layer.volume*Mathf.Clamp01(1-layer.pan), right=layer.volume*Mathf.Clamp01(1+layer.pan);
                    int start=Mathf.RoundToInt(layer.delay*rate);
                    for(int f=start;f<frames;f++)
                    {
                        double pos=(f-start)*step;
                        if(pos>=overlay.Length/n) break;
                        int k=(int)pos*n, j=Math.Min(k+n,overlay.Length-n);
                        float t=(float)(pos-(int)pos);
                        mix[f*2]+=Mathf.Lerp(overlay[k],overlay[j],t)*left;
                        mix[f*2+1]+=Mathf.Lerp(overlay[k+n-1],overlay[j+n-1],t)*right;
                    }
                }
                float peak=1;
                foreach(float sample in mix) peak=Math.Max(peak,Math.Abs(sample));
                if(peak>1) for(int i=0;i<mix.Length;i++) mix[i]/=peak;
                data=mix; channels=2;
            }
            if(sound.Region)
            {
                int a=Mathf.RoundToInt(sound.RegionStart*rate), b=Mathf.RoundToInt(sound.RegionEnd*rate);
                if(a<0 || b<=a || b>data.Length/channels || b>clip.samples)
                    throw new InvalidOperationException("Choose a loop range inside every source with Out after In.");
                var region=new float[(b-a)*channels];
                Array.Copy(data,a*channels,region,0,region.Length);
                data=region;
            }
            return data;
        }
        internal static string Stamp(Sound s)
        {
            var b=new StringBuilder("mix1");
            void Clip(AudioClip c)
            {
                string p=AssetDatabase.GetAssetPath(c);
                b.Append('|').Append(AssetDatabase.AssetPathToGUID(p)).Append(AssetDatabase.GetAssetDependencyHash(p));
            }
            foreach(var c in s.clips) { if(!c) return ""; Clip(c); }
            if(s.Region) b.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"|{0:R}|{1:R}",s.RegionStart,s.RegionEnd);
            foreach(var l in s.layers)
            {
                if(l==null || !l.clip) return "";
                Clip(l.clip);
                b.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"|{0:R}|{1:R}|{2:R}|{3:R}",l.delay,l.volume,l.pitch,l.pan);
            }
            return Hash128.Compute(b.ToString()).ToString();
        }
        internal static void Prepare(Sound s)
        {
            if(!s.NeedsMix) { s.prepared=Array.Empty<AudioClip>(); s.preparationVersion=""; return; }
            string stamp=Stamp(s);
            if(s.clips.Length==0 || stamp=="") throw new InvalidOperationException("Fill all clips and layers before saving.");
            if(s.preparationVersion==stamp && s.prepared.Length==s.clips.Length && Array.TrueForAll(s.prepared,c=>c)) return;
            var results=new AudioClip[s.clips.Length];
            const string root="Assets/SoundSmith/Mixes";
            Directory.CreateDirectory(root);
            AssetDatabase.Refresh();
            for(int i=0;i<results.Length;i++)
            {
                var data=Mix(s,i,out int channels);
                string path=AssetDatabase.GenerateUniqueAssetPath($"{root}/{stamp}-{i}.wav");
                results[i]=AudioRender.ImportWav(path,data,channels,s.clips[i].frequency,s.clips[i]);
            }
            s.prepared=results;
            s.preparationVersion=stamp;
        }
    }
}
