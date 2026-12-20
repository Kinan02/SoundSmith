using System;
using System.IO;
using System.Text;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Kinan.AudioKit.Editor
{
    internal static class AudioRender
    {
        internal static float[] Read(AudioClip clip,int start=0,int limit=int.MaxValue)
        {
            if(!clip || clip.channels>2 || clip.loadType!=AudioClipLoadType.DecompressOnLoad)
                throw new InvalidOperationException("For editing, use a mono or stereo clip with Decompress On Load. Streaming clips still play in the game.");
            int frames=Math.Min(limit,clip.samples-start);
            if(frames<1 || (long)frames*clip.channels>32000000) throw new InvalidOperationException("Use a shorter source (up to 32 million samples).");
            var buffer=new float[frames*clip.channels];
            if(!clip.GetData(buffer,start)) throw new InvalidOperationException("Unable to read clip. Wait for the import to finish.");
            return buffer;
        }

        internal static float[] Render(AudioClip clip,Tone tone,bool loop,int seconds=0)
        {
            var samples=Read(clip,0,seconds>0 ? seconds*clip.frequency : int.MaxValue);
            int n=samples.Length;
            int tail=tone.mix>0 ? (int)((tone.decay+tone.preDelay*.001f+.15f)*clip.frequency)*clip.channels : 0;
            var processor=new ToneProcessor(clip.frequency);
            processor.Configure(tone);
            if(loop)
            {
                // Preroll the end of the repeated input, preserving the original loop length.
                int warm=Math.Max(tail,clip.frequency*clip.channels/5);
                warm-=warm%clip.channels;
                var before=new float[warm];
                for(int i=0;i<warm;i++) before[i]=samples[(i+n-warm%n)%n];
                processor.Process(before,clip.channels);
            }
            else Array.Resize(ref samples,n+tail);
            processor.Process(samples,clip.channels);
            return samples;
        }

        internal static byte[] Wav(float[] samples,int channels,int rate)
        {
            using var stream=new MemoryStream(44+samples.Length*2);
            using var writer=new BinaryWriter(stream);
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36+samples.Length*2);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16); writer.Write((short)1);
            writer.Write((short)channels); writer.Write(rate);
            writer.Write(rate*channels*2); writer.Write((short)(2*channels)); writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(samples.Length*2);
            foreach(float x in samples) writer.Write((short)Math.Round(Mathf.Clamp(x,-1,1)*32767));
            return stream.ToArray();
        }
        internal static string Stamp(AudioCue cue)
        {
            var b=new StringBuilder(JsonUtility.ToJson(cue.tone)).Append(cue.loop);
            foreach(var c in cue.clips)
            {
                if(!c) return "";
                var path=AssetDatabase.GetAssetPath(c);
                b.Append(AssetDatabase.AssetPathToGUID(path)).Append(AssetDatabase.GetAssetDependencyHash(path));
            }
            return Hash128.Compute(b.ToString()).ToString();
        }

        internal static void Bake(AudioCue cue)
        {
            if(cue.clips.Length==0 || string.IsNullOrEmpty(Stamp(cue)))
                throw new InvalidOperationException("Assign a source to every variation first.");
            string id=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(cue));
            if(string.IsNullOrEmpty(id)) throw new InvalidOperationException("Save this cue first.");
            const string root="Assets/KinanAudioKit/Baked";
            Directory.CreateDirectory(root);
            AssetDatabase.Refresh();
            var results=new AudioClip[cue.clips.Length];
            for(int i=0;i<results.Length;i++)
            {
                var clip=cue.clips[i];
                var path=AssetDatabase.GenerateUniqueAssetPath($"{root}/{id}-{i}.wav");
                var wave=Render(clip,cue.tone,cue.loop);
                File.WriteAllBytes(path,Wav(wave,clip.channels,clip.frequency));
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var importer=(AudioImporter)AssetImporter.GetAtPath(path);
                var sample=importer.defaultSampleSettings;
                sample.compressionFormat=AudioCompressionFormat.PCM;
                sample.loadType=AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings=sample;
                importer.SaveAndReimport();
                results[i]=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if(!results[i]) throw new InvalidOperationException("Unity could not import "+path);
            }
            Undo.RecordObject(cue,"Bake Audio");
            cue.baked=results; cue.bakeVersion=Stamp(cue); cue.processing=Processing.Baked;
            EditorUtility.SetDirty(cue); AssetDatabase.SaveAssetIfDirty(cue);
        }
    }

    // Isolate Unity's internal editor-only transport. No scenes or global project settings change.
    internal static class Audition
    {
        static readonly Type Util=typeof(EditorWindow).Assembly.GetType("UnityEditor.AudioUtil");
        static MethodInfo Method(string name) => Util?.GetMethod(name,BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
        static AudioClip temporary;
        static bool owned;
        internal static bool Playing => owned && Method("IsPreviewClipPlaying")?.Invoke(null,null) is true;
        internal static void Stop()
        {
            if(owned && Playing) Method("StopAllPreviewClips")?.Invoke(null,null);
            owned=false;
            if(temporary) UnityEngine.Object.DestroyImmediate(temporary);
            temporary=null;
        }
        internal static void Play(AudioCue cue,bool original,bool loop,int index=0)
        {
            Stop();
            if(!cue || cue.clips.Length<=index || !cue.clips[index]) throw new InvalidOperationException("Assign an audio clip first.");
            var play=Method("PlayPreviewClip");
            if(play==null) throw new NotSupportedException("Editor preview unavailable on this version. Use Play Mode to hear the cue.");
            var clip=cue.clips[index];
            if(!original)
            {
                bool baked=cue.processing==Processing.Baked && cue.baked.Length>index && cue.baked[index];
                if(baked) clip=cue.baked[index];
                var raw=baked || cue.processing==Processing.Dry ? AudioRender.Read(clip,0,clip.frequency*20) :
                    AudioRender.Render(clip,cue.tone,cue.loop,20);
                int frames=raw.Length/clip.channels;
                int length=Math.Max(1,(int)(frames/Mathf.Max(.1f,cue.pitch)));
                var output=new float[length*2];
                for(int n=0;n<length;n++)
                {
                    float t=n*cue.pitch;
                    int frame=Math.Min((int)t,frames-1);
                    for(int ch=0;ch<2;ch++)
                    {
                        int k=frame*clip.channels+ch%clip.channels;
                        float x=Mathf.Lerp(raw[k],raw[Math.Min(frame+1,frames-1)*clip.channels+ch%clip.channels],t-frame);
                        float pan=Mathf.Clamp01(1+cue.pan*(ch==0?-1:1));
                        output[n*2+ch]=x*cue.volume*pan;
                    }
                }
                temporary=AudioClip.Create("AudioKit Preview",length,2,clip.frequency,false);
                temporary.hideFlags=HideFlags.HideAndDontSave;
                if(!temporary.SetData(output,0)) throw new InvalidOperationException("Unable to prepare audio preview.");
                clip=temporary;
            }
            play.Invoke(null,new object[]{clip,0,loop});
            owned=true;
        }
    }
}
