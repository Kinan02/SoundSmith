using System;

namespace Kinan.SoundSmith
{
    /// <summary>Stateful mono/stereo biquads and four-line feedback room. Own one per stream.</summary>
    public sealed class ToneProcessor
    {
        struct Biquad
        {
            double b0,b1,b2,a1,a2,z1,z2;
            bool bypass;

            // kind 0 peaking EQ, 1 high-pass, 2 low-pass.
            public void Configure(int kind, int rate, float hz, float gain, float q)
            {
                bypass = kind == 0 ? gain == 0 : kind == 1 ? hz <= 20 : hz >= 20000;
                if (bypass) { z1=z2=0; return; }
                double w = 2*Math.PI*Math.Clamp(hz,10,rate*.46)/rate;
                double c = Math.Cos(w), alpha = Math.Sin(w)/(2*Math.Clamp(q,.2,4));
                double a = Math.Pow(10,gain/40);
                double norm = 1/(1+alpha/a);
                a1 = -2*c*norm;
                a2 = (1-alpha/a)*norm;
                if (kind == 0)
                {
                    b0=(1+alpha*a)*norm; b1=a1; b2=(1-alpha*a)*norm;
                }
                else
                {
                    int sign = kind == 1 ? 1 : -1;
                    b0=b2=(1+sign*c)*.5*norm;
                    b1=-sign*2*b0;
                }
            }

            public float Run(float x)
            {
                if (bypass) return x;
                double y = x*b0 + z1;
                z1 = x*b1 - y*a1 + z2;
                z2 = x*b2 - y*a2;
                return (float)y;
            }
        }

        readonly Biquad[] bands = new Biquad[10];
        readonly float[][] lines = new float[5][];
        readonly int[] delay = new int[5];
        readonly float[] feedback = new float[4], damped = new float[4];
        readonly int rate, capacity;
        int cursor, valid;
        Tone tone;
        float damping, wet, level=1;
        public ToneProcessor(int sampleRate)
        {
            rate = Math.Max(sampleRate, 8000);
            capacity = rate/6+4;
            for (int i=0;i<5;i++) lines[i]=new float[capacity];
        }

        /// <summary>Reset between voices. Reconfigure without reset to retain filter history.</summary>
        public void Configure(Tone t, bool reset=true)
        {
            if (reset)
            {
                cursor=valid=0;
                Array.Clear(bands,0,bands.Length);
                Array.Clear(damped,0,damped.Length);
                wet=t.mix;
                level=1;
            }
            tone=t;
            for (int k=0;k<10;k+=5)
            {
                bands[k].Configure(0,rate,105,t.bass,.62f);
                bands[k+1].Configure(0,rate,t.midFrequency,t.mid,t.resonance);
                bands[k+2].Configure(0,rate,8100,t.treble,.65f);
                bands[k+3].Configure(1,rate,t.highPass,0,.707f);
                bands[k+4].Configure(2,rate,t.lowPass,0,.707f);
            }
            delay[4] = Math.Clamp((int)(rate*t.preDelay*.001f),0,capacity-1);
            for (int k=0;k<4;k++)
            {
                double seconds=(.014+.067*t.size)*(1+k*.188)*(1-.24*t.density);
                delay[k]=Math.Clamp((int)(rate*seconds)|1,1,capacity-1);
                feedback[k]=(float)Math.Pow(.001,seconds/Math.Clamp(t.decay,.1,8));
            }
            damping=(float)Math.Exp(-2*Math.PI*t.dampingFrequency/rate)*t.damping;
        }

        float Tap(int k)
        {
            if (valid < delay[k]) return 0;
            int p=cursor-delay[k];
            return lines[k][p<0 ? p+capacity : p];
        }

        float Eq(float x,int k)
        {
            for(int i=k;i<k+5;i++) x=bands[i].Run(x);
            return x;
        }

        /// <summary>Process interleaved samples in place, without allocations or Unity calls.</summary>
        public void Process(float[] data, int channels, float targetGain=1)
        {
            if (channels<1 || channels>2) return;
            for(int i=0;i+channels<=data.Length;i+=channels)
            {
                float l=Eq(data[i],0), r=channels==2 ? Eq(data[i+1],5) : l;
                level+=(targetGain-level)*.006f;
                wet+=(tone.mix-wet)*.006f;
                if (wet>.00001f)
                {
                    float input=(l+r)*.5f;
                    float early=delay[4]==0 ? input : Tap(4);
                    lines[4][cursor]=input;
                    float sum=0;
                    for(int k=0;k<4;k++)
                    {
                        damped[k] = (1-damping)*Tap(k)+damping*damped[k];
                        sum+=damped[k];
                    }
                    // Blend identity and a Householder reflection. Feedback stays bounded.
                    for(int k=0;k<4;k++)
                    {
                        float cross=damped[k] - .5f*sum*tone.diffusion;
                        lines[k][cursor]=early*(k%2==0 ? .43f : .31f)+cross*feedback[k];
                    }
                    float a=early*tone.reflections + (damped[0]+damped[3])*.6f;
                    float b=early*tone.reflections + (damped[1]+damped[2])*.6f;
                    l+=wet*((channels==1 ? (a+b)*.5f : a)-l);
                    r+=wet*(b-r);
                    if (++cursor==capacity) cursor=0;
                    if (valid<capacity) valid++;
                }
                data[i]=Math.Clamp(l*level,-1,1);
                if (channels==2) data[i+1]=Math.Clamp(r*level,-1,1);
            }
        }
    }
}
