using System;
using System.IO;
using System.Text;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Kinan.SoundSmith.Editor
{
    internal static class AudioRender
    {
        internal static float[] Read(AudioClip clip,int start=0,int limit=int.MaxValue)
        {
            if(!clip) throw new InvalidOperationException("Assign a source clip first.");
            if(clip.channels>2) throw new InvalidOperationException("This operation needs mono or stereo. Edited preview can still play a stereo downmix.");
            if(clip.loadType!=AudioClipLoadType.DecompressOnLoad)
                throw new InvalidOperationException("This operation needs Decompress On Load. Edited preview works without changing your import settings.");
            return ReadPcm(clip,start,limit);
        }

        internal static float[] ReadPcm(AudioClip clip,int start,int limit)
        {
            if(clip.loadState==AudioDataLoadState.Unloaded) clip.LoadAudioData();
            if(clip.loadState!=AudioDataLoadState.Loaded)
                throw new InvalidOperationException("Clip data is not ready. Wait for Unity to finish loading the recording.");
            int frames=Math.Min(limit,clip.samples-start);
            if(frames<1 || (long)frames*clip.channels>32000000) throw new InvalidOperationException("Use a shorter source (up to 32 million samples).");
            var buffer=new float[frames*clip.channels];
            if(!clip.GetData(buffer,start)) throw new InvalidOperationException("Unable to read clip. Wait for the import to finish.");
            return buffer;
        }

        internal static float[] Render(AudioClip clip,Tone tone,bool loop,int seconds=0)
        {
            var samples=Read(clip,0,seconds>0 ? seconds*clip.frequency : int.MaxValue);
            return Process(samples,clip.frequency,clip.channels,tone,loop);
        }

        internal static float[] Process(float[] samples,int rate,int channels,Tone tone,bool loop)
        {
            int n=samples.Length;
            int tail=tone.mix>0 ? (int)((tone.decay+tone.preDelay*.001f+.15f)*rate)*channels : 0;
            var processor=new ToneProcessor(rate);
            processor.Configure(tone);
            if(loop)
            {
                // Preroll the end of the repeated input, preserving the original loop length.
                int warm=Math.Max(tail,rate*channels/5);
                warm-=warm%channels;
                var before=new float[warm];
                for(int i=0;i<warm;i++) before[i]=samples[(i+n-warm%n)%n];
                processor.Process(before,channels);
            }
            else Array.Resize(ref samples,n+tail);
            processor.Process(samples,channels);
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
        internal static string Stamp(Sound cue)
        {
            var b=new StringBuilder(JsonUtility.ToJson(cue.tone)).Append(cue.loop);
            if(cue.NeedsMix) b.Append(PreparedAudio.Stamp(cue));
            if(cue.Cut && !cue.loop) b.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,"|cut|{0:R}|{1:R}",cue.startSeconds,cue.endSeconds);
            foreach(var c in cue.clips)
            {
                if(!c) return "";
                var path=AssetDatabase.GetAssetPath(c);
                b.Append(AssetDatabase.AssetPathToGUID(path)).Append(AssetDatabase.GetAssetDependencyHash(path));
            }
            return Hash128.Compute(b.ToString()).ToString();
        }

        internal const float LongRender=10;
        // Short renders stay uncompressed. Long ones load like the recording they came from, so a
        // streamed song does not turn into tens of megabytes of memory when it gets a loop region.
        internal static AudioClip ImportWav(string path,float[] wave,int channels,int rate,AudioClip source=null)
        {
            File.WriteAllBytes(path,Wav(wave,channels,rate));
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);
            if((float)wave.Length/channels/rate<LongRender || !CopyImport(source,importer))
            {
                var sample=importer.defaultSampleSettings;
                sample.compressionFormat=AudioCompressionFormat.PCM;
                sample.loadType=AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings=sample;
            }
            importer.SaveAndReimport();
            var result=AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if(!result) throw new InvalidOperationException("Unity could not import "+path);
            return result;
        }

        // Keep only the selected part, with a very short fade so the new end does not click.
        internal static float[] Slice(float[] samples,int channels,int rate,float start,float end)
        {
            int total=samples.Length/channels, a=Mathf.Clamp(Mathf.RoundToInt(start*rate),0,total-1);
            int b=Mathf.Clamp(Mathf.RoundToInt(end*rate),a+1,total);
            var part=new float[(b-a)*channels];
            Array.Copy(samples,a*channels,part,0,part.Length);
            int fade=b<total?Math.Min(b-a,(int)(rate*VoicePool.CutFade)):0;
            for(int f=0;f<fade;f++)
                for(int c=0;c<channels;c++) part[part.Length-(f+1)*channels+c]*=(float)f/fade;
            return part;
        }
        static bool CopyImport(AudioClip source,AudioImporter to)
        {
            if(!source || !(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(source)) is AudioImporter from)) return false;
            AudioImporterSampleSettings Adapt(AudioImporterSampleSettings s)
            {
                // MP3 pads its ends, which leaves a gap in loops. The rendered rate already matches the source.
                if(s.compressionFormat==AudioCompressionFormat.MP3) s.compressionFormat=AudioCompressionFormat.Vorbis;
                s.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
                return s;
            }
            to.defaultSampleSettings=Adapt(from.defaultSampleSettings);
            to.loadInBackground=from.loadInBackground;
            foreach(var platform in new[]{BuildTargetGroup.Standalone,BuildTargetGroup.Android,BuildTargetGroup.iOS,BuildTargetGroup.WebGL})
                if(from.ContainsSampleSettingsOverride(platform))
                    to.SetOverrideSampleSettings(platform,Adapt(from.GetOverrideSampleSettings(platform)));
            return true;
        }

        internal static void Bake(Sound cue)
        {
            if(cue.clips.Length==0 || string.IsNullOrEmpty(Stamp(cue)))
                throw new InvalidOperationException("Assign a source to every variation first.");
            string id=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(cue));
            if(string.IsNullOrEmpty(id)) throw new InvalidOperationException("Save this sound first.");
            const string root="Assets/SoundSmith/Baked";
            Directory.CreateDirectory(root);
            AssetDatabase.Refresh();
            var results=new AudioClip[cue.clips.Length];
            for(int i=0;i<results.Length;i++)
            {
                var clip=cue.clips[i];
                var path=AssetDatabase.GenerateUniqueAssetPath($"{root}/{id}-{i}.wav");
                var samples=PreparedAudio.Mix(cue,i,out int channels);
                if(cue.Cut && !cue.loop) samples=Slice(samples,channels,clip.frequency,cue.startSeconds,cue.endSeconds);
                var wave=Process(samples,clip.frequency,channels,cue.tone,cue.loop);
                results[i]=ImportWav(path,wave,channels,clip.frequency,clip);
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
        internal static PreviewSource DecodeImport(AudioClip source,string path)
        {
            if(!(AssetImporter.GetAtPath(path) is AudioImporter))
                throw new InvalidOperationException("This clip has no imported audio file. Select an audio asset from the Project window.");
            string input=path;
            if(path.StartsWith("Packages/",StringComparison.Ordinal))
            {
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
                if(package!=null) input=Path.Combine(package.resolvedPath,path.Substring(package.assetPath.Length+1));
            }
            // Unity cannot return PCM for streaming or compressed-in-memory clips.
            // Import an independent file without its .meta, then remove it even on failure.
            string temp="Assets/SoundSmithPreview-"+Guid.NewGuid().ToString("N")+Path.GetExtension(input);
            try
            {
                File.Copy(input,temp,false);
                AssetDatabase.ImportAsset(temp,ImportAssetOptions.ForceSynchronousImport);
                var importer=AssetImporter.GetAtPath(temp) as AudioImporter;
                if(!importer) throw new InvalidOperationException("Unity could not decode a preview of "+source.name);
                var options=importer.defaultSampleSettings;
                options.loadType=AudioClipLoadType.DecompressOnLoad;
                options.compressionFormat=AudioCompressionFormat.PCM;
                options.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate;
                options.sampleRateOverride=(uint)source.frequency;
                importer.defaultSampleSettings=options;
                importer.forceToMono=source.channels==1;
                importer.loadInBackground=false;
                importer.SaveAndReimport();
                var decoded=AssetDatabase.LoadAssetAtPath<AudioClip>(temp);
                if(!decoded || decoded.loadType!=AudioClipLoadType.DecompressOnLoad)
                    throw new InvalidOperationException("Unable to decode preview. Check project-wide audio import overrides.");
                return new PreviewSource(decoded,true);
            }
            finally
            {
                if(!AssetDatabase.DeleteAsset(temp) && File.Exists(temp))
                    Debug.LogWarning("SoundSmith could not remove its temporary preview: "+temp);
            }
        }

        // Use Unity's existing importer waveform without loading an entire streamed track.
        internal static float[] ImportPeaks(AudioClip clip)
        {
            string path=AssetDatabase.GetAssetPath(clip);
            if(string.IsNullOrEmpty(path) || !(AssetImporter.GetAtPath(path) is AudioImporter importer)) return null;
            try { return Method("GetMinMaxData")?.Invoke(null,new object[]{importer}) as float[]; }
            catch(TargetInvocationException) { return null; }
        }

        static PreviewSource cache;
        static AudioClip cachedClip,temporary,mix;
        static float origin;
        static Hash128 stamp;
        static PreviewStream stream;
        static readonly Func<bool> IsPlaying=Method("IsPreviewClipPlaying")?.CreateDelegate(typeof(Func<bool>)) as Func<bool>;
        internal static bool Playing => temporary && stream!=null && IsPlaying?.Invoke() is true;
        static readonly Func<float> Clock=Method("GetPreviewClipPosition")?.CreateDelegate(typeof(Func<float>)) as Func<float>;
        static readonly float[] positions=new float[Slots];
        const int Slots=96;
        static int block,last;
        static long written,played,finish;
        static float[] buffer;
        static readonly float[] rates=new float[Slots];
        internal static float Position {get; private set;}
        /// <summary>Changes with every preview, so a caller can tell whether another one took over.</summary>
        internal static int Session {get; private set;}
        internal static bool Finished => stream==null || played>=finish;
        internal static void ClearCache()
        {
            Stop();
            cache?.Dispose();
            cache=null;
            cachedClip=null;
        }
        internal static PreviewSource Source(AudioClip clip)
        {
            var path=AssetDatabase.GetAssetPath(clip);
            var hash=string.IsNullOrEmpty(path)?default:AssetDatabase.GetAssetDependencyHash(path);
            if(cache!=null && cachedClip==clip && hash==stamp) return cache;
            ClearCache();
            cache=clip.loadType==AudioClipLoadType.DecompressOnLoad && clip.loadState!=AudioDataLoadState.Loading
                ? new PreviewSource(clip,false) : DecodeImport(clip,path);
            stamp=hash;
            cachedClip=clip;
            return cache;
        }
        internal static void Stop()
        {
            if(Playing) Method("StopAllPreviewClips")?.Invoke(null,null);
            stream=null;
            if(mix) UnityEngine.Object.DestroyImmediate(mix);
            mix=null;
            if(temporary) UnityEngine.Object.DestroyImmediate(temporary);
            temporary=null;
        }
        // Unity pre-rolls streaming PCM callbacks repeatedly before audible playback.
        // Instead, feed a short circular clip just ahead of the actual editor clock.
        internal static void Pump()
        {
            if(stream==null || !temporary) return;
            int now=(int)Math.Round(Clock()*temporary.frequency)%temporary.samples;
            played+=(now-last+temporary.samples)%temporary.samples;
            last=now;
            Fill();
            float t=(float)(played%block)/block;
            int i=(int)(played/block%Slots);
            Position=origin+stream.Advance(positions[i],rates[i]*block*t);
        }
        static void Fill()
        {
            while(written<played+block*8)
            {
                stream.Prefetch();
                int slot=(int)(written/block%Slots);
                positions[slot]=stream.Position;
                stream.Read(buffer);
                rates[slot]=stream.Step;
                if(!temporary.SetData(buffer,(int)(written%temporary.samples)))
                    throw new IOException("Unable to update the preview buffer.");
                written+=block;
                if(stream.finished && finish==long.MaxValue) finish=written;
            }
        }
        internal static void Configure(Sound sound,bool original) => stream?.Configure(sound,original);
        internal static void Play(Sound sound,bool original,int index,float seconds,uint seed=1,bool single=false)
        {
            Stop();
            Session++;
            var clip=sound.clips[index];
            var play=Method("PlayPreviewClip") ?? throw new NotSupportedException("Editor audio preview unavailable.");
            try
            {
                bool part=!original && (sound.Region || sound.CutBake(index));
                origin=part ? sound.Region ? sound.RegionStart : sound.startSeconds : 0;
                if(part && (seconds<origin || seconds>=(sound.Region ? sound.RegionEnd : sound.endSeconds))) seconds=origin;
                if(!original && !part && sound.Cut && seconds>=sound.endSeconds) seconds=sound.startSeconds;
                PreviewSource source;
                if(!original && sound.processing==Processing.Baked && sound.baked!=null &&
                    index<sound.baked.Length && sound.baked[index]) source=Source(sound.baked[index]);
                else if(!original && sound.NeedsMix)
                {
                    if(sound.preparationVersion==PreparedAudio.Stamp(sound) && index<sound.prepared.Length && sound.prepared[index])
                        source=Source(sound.prepared[index]);
                    else
                    {
                        var data=PreparedAudio.Mix(sound,index,out int channels);
                        mix=AudioClip.Create("SoundSmith draft",data.Length/channels,channels,clip.frequency,false);
                        mix.hideFlags=HideFlags.HideAndDontSave;
                        mix.SetData(data,0);
                        source=new PreviewSource(mix,false);
                    }
                }
                else source=Source(clip);
                stream=new PreviewStream(source,sound,original,seconds-origin,index,seed,single);
                if(Clock==null) throw new NotSupportedException("Editor preview clock unavailable.");
                block=Math.Max(128,source.rate/50);
                buffer=new float[block*2];
                Position=origin+stream.Position;
                written=played=last=0;
                finish=long.MaxValue;
                temporary=AudioClip.Create("SoundSmith monitor",block*Slots,2,source.rate,false);
                temporary.hideFlags=HideFlags.HideAndDontSave;
                Fill();
                play.Invoke(null,new object[]{temporary,0,true});
            }
            catch { Stop(); throw; }
        }
    }

    // Only the main thread touches Unity assets or files. For compressed imports
    // spool PCM once, allowing the temporary Unity import to be removed immediately.
    internal sealed class PreviewSource : IDisposable
    {
        internal readonly int rate,frames,channels,block;
        readonly AudioClip direct;
        readonly FileStream disk;
        readonly byte[] bytes;
        public PreviewSource(AudioClip clip,bool spool)
        {
            rate=clip.frequency; frames=clip.samples; channels=clip.channels;
            if(rate<=0 || frames<1 || channels<1) throw new InvalidOperationException("The selected recording has no audio data.");
            if(clip.loadState==AudioDataLoadState.Unloaded) clip.LoadAudioData();
            if(clip.loadState!=AudioDataLoadState.Loaded) throw new InvalidOperationException("Audio is still loading. Try again after import.");
            block=Math.Min(frames,32768);
            if(!spool) { direct=clip; return; }
            var buffer=new float[block*channels];
            bytes=new byte[buffer.Length*4];
            disk=new FileStream(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),FileMode.CreateNew,
                FileAccess.ReadWrite,FileShare.None,65536,FileOptions.DeleteOnClose);
            try
            {
                for(int pos=0;pos<frames;pos+=block)
                {
                    if(!clip.GetData(buffer,pos)) throw new IOException("Unable to decode recording.");
                    Buffer.BlockCopy(buffer,0,bytes,0,bytes.Length);
                    disk.Write(bytes,0,bytes.Length);
                }
            }
            catch { Dispose(); throw; }
        }
        internal void Read(float[] buffer,int pos)
        {
            if(disk==null)
            {
                if(!direct || !direct.GetData(buffer,pos)) throw new IOException("The audio source changed. Restart preview.");
                return;
            }
            disk.Position=(long)pos*channels*4;
            int n=0;
            while(n<bytes.Length)
            {
                int read=disk.Read(bytes,n,bytes.Length-n);
                if(read==0) throw new EndOfStreamException();
                n+=read;
            }
            Buffer.BlockCopy(bytes,0,buffer,0,bytes.Length);
        }
        public void Dispose()=>disk?.Dispose();
    }

    internal sealed class PreviewStream
    {
        sealed class Settings
        {
            internal bool loop,live;
            internal Tone tone;
            internal float gain,pan,fade,fadeOut;
            // The frame where a one-shot ends. The whole source unless it is cut.
            internal int limit;
            internal AnimationCurve attack,release;
            internal PitchMotion motion;
        }
        sealed class Page
        {
            internal int index=-1;
            internal float[] data;
        }
        readonly Page[] pages=new Page[4];
        readonly PreviewSource source;
        readonly ToneProcessor fx;

        bool bypass;
        Settings pending;
        Settings current;
        double cursor,elapsed,tail;
        float position;
        internal bool finished;
        internal float Position => position;
        internal float Step { get; private set; }
        readonly int index;
        readonly uint seed;
        readonly bool single;
        internal float Advance(float seconds,float delta)
        {
            float end=(float)(pending.loop?source.frames:pending.limit)/source.rate;
            return pending.loop?(seconds+delta)%end:Math.Min(end,seconds+delta);
        }
        internal PreviewStream(PreviewSource input,Sound sound,bool original,float start,int index=0,uint seed=1,bool single=false)
        {
            source=input; this.index=index; this.seed=seed; this.single=single;
            cursor=Math.Clamp((double)start*input.rate,0,input.frames-1);
            position=(float)(cursor/input.rate);
            fx=new ToneProcessor(input.rate);
            for(int i=0;i<pages.Length;i++) pages[i]=new Page{data=new float[input.channels*input.block]};
            Configure(sound,original);
            Prefetch();
        }
        internal void Configure(Sound sound,bool original)
        {
            uint rng=seed;
            float offset=SoundDesign.Range(ref rng,sound.pitchVariation);
            var motion=new PitchMotion(sound,rng,offset);
            float gain=Mathf.Clamp01(sound.volume+SoundDesign.Range(ref rng,sound.volumeVariation));
            float pan=Mathf.Clamp(sound.pan+SoundDesign.Range(ref rng,sound.panVariation),-1,1);
            pending=new Settings{loop=sound.loop && !single,live=!original && sound.processing==Processing.Live,
                tone=sound.tone,gain=original?1:gain*sound.Trim(index),pan=original?0:pan,
                motion=motion,fade=original?0:sound.fadeIn,fadeOut=original || sound.loop?0:sound.fadeOut,
                attack=sound.fadeInCurve,release=sound.fadeOutCurve,
                limit=original || !sound.Cut || sound.Region || sound.CutBake(index) ? source.frames :
                    Math.Clamp((int)Math.Round((double)sound.endSeconds*source.rate),1,source.frames)};
            bypass=original;
            Step=(original?1:motion.At(elapsed))/source.rate;
        }
        internal void Prefetch()
        {
            int start=Math.Min((int)cursor,source.frames-1)/source.block;
            int count=(source.frames-1)/source.block+1;
            for(int i=0;i<Math.Min(count,4);i++)
            {
                int index=(start+i)%count;
                Page replace=null;
                foreach(var p in pages)
                {
                    if(p.index==index) { replace=null; break; }
                    if(p.index<0 || (p.index-start+count)%count>=4) replace=p;
                }
                if(replace==null) continue;
                source.Read(replace.data,index*source.block);
                replace.index=index;
            }
        }
        bool Frame(int frame,out float l,out float r)
        {
            int index=frame/source.block, n=source.channels;
            foreach(var p in pages)
            {
                if(p.index!=index) continue;
                int k=(frame%source.block)*n;
                l=p.data[k]; r=n==1?l:p.data[k+1];
                for(int j=2;j<n;j++) if((j&1)==0) l+=p.data[k+j]; else r+=p.data[k+j];
                if(n>2){l/=(n+1)/2;r/=n/2;}
                return true;
            }
            var page=pages[index%pages.Length];
            source.Read(page.data,index*source.block);
            page.index=index;
            return Frame(frame,out l,out r);
        }
        // Render into a reusable interleaved stereo block.
        internal void Read(float[] data)
        {
            var s=pending;
            if(current!=s)
            {
                if(s.live) fx.Configure(s.tone,current==null || !current.live);
                current=s;
            }
            Array.Clear(data,0,data.Length);
            if(finished) return;
            double begin=elapsed, traveled=0;
            for(int k=0;k<data.Length;k+=2)
            {
                int stop=s.loop?source.frames:s.limit;
                if(cursor>=stop)
                {
                    if(s.loop) cursor%=source.frames;
                    else
                    {
                        tail+=(data.Length-k)*.5/source.rate;
                        finished=tail>(s.live && s.tone.mix>0?s.tone.decay+s.tone.preDelay*.001+.15:0);
                        break;
                    }
                }
                int i=(int)cursor, j=i+1<source.frames?i+1:s.loop?0:i;
                if(!Frame(i,out float l,out float r) || !Frame(j,out float l2,out float r2)) break;
                float t=(float)(cursor-i);
                data[k]=l+(l2-l)*t; data[k+1]=r+(r2-r)*t;
                if(s.fadeOut>0 && !s.loop)
                {
                    float endGain=SoundDesign.Fade(s.release,1-(float)((stop-cursor)/source.rate)/s.fadeOut,true);
                    data[k]*=endGain; data[k+1]*=endGain;
                }
                else if(!s.loop && stop<source.frames)
                {
                    float endGain=(float)Math.Min(1,(stop-cursor)/(source.rate*VoicePool.CutFade));
                    data[k]*=endGain; data[k+1]*=endGain;
                }
                float speed=bypass ? 1 : s.motion.At(elapsed);
                cursor+=speed;
                traveled+=speed;
                elapsed+=1d/source.rate;
            }
            Step=data.Length==0?0:(float)(traveled*2/data.Length/source.rate);
            position=(float)((s.loop?cursor%source.frames:Math.Min(cursor,s.limit))/source.rate);
            if(s.live) fx.Process(data,2);
            float left=Math.Min(1,1-s.pan),right=Math.Min(1,1+s.pan);
            for(int k=0;k<data.Length;k+=2)
            {
                float v=s.gain*(s.fade>0?SoundDesign.Fade(s.attack,(float)((begin+k*.5/source.rate)/s.fade),false):1);
                data[k]*=v*left; data[k+1]*=v*right;
            }
        }
    }
}
