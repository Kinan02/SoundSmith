using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Kinan.SoundSmith.Tests
{
    /// <summary>
    /// Real imported recordings, as in a game: streamed music, compressed loops and decompressed effects.
    /// Written to a temporary Assets folder before the run and removed afterwards. Very quiet on purpose.
    /// </summary>
    public sealed class TestRecordings : IPrebuildSetup, IPostBuildCleanup
    {
        const string Folder="Assets/SoundSmithTestAudio";
        static readonly (string name,float seconds,float hz)[] Takes={
            ("calm",8,220),("battle",6,330),("wind",2.7f,90),("torch",1.3f,180),("motor",.9f,140),("second",1,440),
            ("step0",.12f,300),("step1",.12f,320),("step2",.12f,340),("gun",.4f,500),("blast",.5f,70),("click",.08f,900),("line",.6f,260)
        };
        internal static AudioClip Load(string name)
        {
            var clip=Resources.Load<AudioClip>("SoundSmithTest/"+name);
            Assert.IsNotNull(clip,"Missing test recording "+name);
            return clip;
        }
        public void Setup()
        {
#if UNITY_EDITOR
            string root=Folder+"/Resources/SoundSmithTest";
            Directory.CreateDirectory(root);
            foreach(var take in Takes) File.WriteAllBytes(root+"/"+take.name+".wav",Wave(take.seconds,take.hz));
            UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport);
            foreach(var take in Takes)
            {
                if(take.seconds<1.2f) continue;
                var importer=(UnityEditor.AudioImporter)UnityEditor.AssetImporter.GetAtPath(root+"/"+take.name+".wav");
                var settings=importer.defaultSampleSettings;
                settings.loadType=take.seconds>4?AudioClipLoadType.Streaming:AudioClipLoadType.CompressedInMemory;
                importer.defaultSampleSettings=settings;
                importer.SaveAndReimport();
            }
#endif
        }
        public void Cleanup()
        {
#if UNITY_EDITOR
            UnityEditor.AssetDatabase.DeleteAsset(Folder);
#endif
        }
        static byte[] Wave(float seconds,float hz)
        {
            const int rate=22050;
            int n=(int)(seconds*rate);
            using var stream=new MemoryStream();
            using var w=new BinaryWriter(stream);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36+n*2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate*2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n*2);
            for(int i=0;i<n;i++) w.Write((short)(Math.Sin(i*hz*2*Math.PI/rate)*160));
            return stream.ToArray();
        }
    }
}
