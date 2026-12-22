using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kinan.SoundSmith.Editor
{
    internal sealed class Dial : VisualElement
    {
        internal static Color Gold => SoundSmithStudio.Skin switch {
            SoundSmithStudio.Palette.Day=>new Color32(52,79,190,255),
            SoundSmithStudio.Palette.Burgundy=>new Color32(255,193,132,255),
            SoundSmithStudio.Palette.Lagoon=>new Color32(87,231,206,255),
            _=>new Color32(255,187,89,255)
        };
        internal static Color Mint => SoundSmithStudio.Skin switch {
            SoundSmithStudio.Palette.Day=>new Color32(0,115,110,255),
            SoundSmithStudio.Palette.Burgundy=>new Color32(255,152,186,255),
            SoundSmithStudio.Palette.Lagoon=>new Color32(131,194,255,255),
            _=>new Color32(85,213,196,255)
        };
        readonly float min,max,reset;
        readonly FloatField field;
        readonly VisualElement face;
        readonly Action<float> changed;
        readonly Color accent;
        float value, start, mouse;
        public Dial(string title,float val,float min,float max,float reset,Action<float> edit,Color accent)
        {
            this.min=min; this.max=max; this.reset=reset; this.accent=accent;
            changed=edit;
            AddToClassList("dial");
            Add(new Label(title));
            face=new VisualElement {focusable=true};
            face.AddToClassList("face");
            Add(face);
            field=new FloatField {isDelayed=true};
            field.formatString="0.###";
            Add(field);
            value=val;
            field.SetValueWithoutNotify(val);
            field.RegisterValueChangedCallback(e=>Set(e.newValue));
            face.generateVisualContent+=Draw;
            face.RegisterCallback<PointerDownEvent>(e=>{
                if(e.button!=0) return;
                face.Focus();
                if(e.clickCount==2) { Set(this.reset); return; }
                face.CapturePointer(e.pointerId); start=value; mouse=e.position.y;
                e.StopPropagation();
            });
            face.RegisterCallback<PointerMoveEvent>(e=>{
                if(!face.HasPointerCapture(e.pointerId)) return;
                Set(start+(mouse-e.position.y)*(max-min)/(e.shiftKey?1500:150));
            });
            face.RegisterCallback<PointerUpEvent>(e=>face.ReleasePointer(e.pointerId));
            face.RegisterCallback<KeyDownEvent>(e=>{
                if(e.keyCode!=KeyCode.LeftArrow && e.keyCode!=KeyCode.RightArrow) return;
                Set(value+(e.keyCode==KeyCode.RightArrow?1:-1)*(max-min)/(e.shiftKey?1000:100));
                e.StopPropagation();
            });
            this.AddManipulator(new ContextualMenuManipulator(menu=>{
                menu.menu.AppendAction("Reset",_=>Set(this.reset));
                menu.menu.AppendAction("Copy value",_=>EditorGUIUtility.systemCopyBuffer=value.ToString("0.###"));
            }));
        }
        void Set(float v)
        {
            if(!float.IsFinite(v)) v=reset;
            v=Mathf.Clamp(v,min,max);
            field.SetValueWithoutNotify(v);
            if(value==v) return;
            value=v; changed(v); face.MarkDirtyRepaint();
        }
        void Draw(MeshGenerationContext ctx)
        {
            var p=ctx.painter2D;
            var center=face.contentRect.center;
            float radius=Mathf.Min(center.x,center.y)-3;
            if(radius<=1) return;
            float a=135+270*Mathf.InverseLerp(min,max,value);
            p.lineWidth=3;
            p.lineCap=LineCap.Round;
            p.strokeColor=new Color32(65,71,81,255);
            p.BeginPath(); p.Arc(center,radius,135,405); p.Stroke();
            p.strokeColor=accent;
            if(a>135) { p.BeginPath(); p.Arc(center,radius,135,a); p.Stroke(); }
            p.fillColor=SoundSmithStudio.Skin==SoundSmithStudio.Palette.Day?new Color32(211,219,239,255):new Color32(49,54,63,255);
            p.BeginPath(); p.Arc(center,radius-4,0,360); p.Fill();
            var dir=new Vector2(Mathf.Cos(a*Mathf.Deg2Rad),Mathf.Sin(a*Mathf.Deg2Rad));
            p.lineWidth=2;
            p.BeginPath(); p.MoveTo(center+dir*(radius*.34f)); p.LineTo(center+dir*(radius-6)); p.Stroke();
        }
    }

    internal sealed class Waveform : VisualElement
    {
        readonly float[] peaks=new float[640];
        readonly float length;
        float position,marker,hover=-1;
        readonly Label stamp;
        internal static string Time(float t)=>$"{(int)t/60:00}:{(int)t%60:00}.{(int)(t*10)%10}";
        float regionIn,regionOut;
        internal void Region(float a,float b) { regionIn=a; regionOut=b; MarkDirtyRepaint(); }
        internal void Move(float seconds,float start)
        {
            position=Mathf.Clamp(seconds,0,length);
            marker=start;
            MarkDirtyRepaint();
        }
        internal Waveform(AudioClip clip,float seconds,float startTime,Action<float> seek)
        {
            AddToClassList("wave");
            length=Mathf.Max(.001f,clip.length);
            focusable=true;
            Move(seconds,startTime);
            stamp=new Label(){pickingMode=PickingMode.Ignore};
            stamp.AddToClassList("timestamp");
            stamp.style.display=DisplayStyle.None;
            Add(stamp);
            float At(float x)=>Mathf.Clamp(x/Mathf.Max(1,contentRect.width)*length,0,length-.001f);
            RegisterCallback<PointerMoveEvent>(e=>{
                hover=e.localPosition.x;
                stamp.text=Time(At(hover));
                stamp.style.left=Mathf.Clamp(hover-32,0,Mathf.Max(0,contentRect.width-66));
                stamp.style.display=DisplayStyle.Flex;
                MarkDirtyRepaint();
            });
            RegisterCallback<PointerLeaveEvent>(e=>{ hover=-1; stamp.style.display=DisplayStyle.None; MarkDirtyRepaint(); });
            RegisterCallback<PointerDownEvent>(e=>{if(e.button==0){ Focus(); seek(At(e.localPosition.x)); e.StopPropagation(); }});
            RegisterCallback<KeyDownEvent>(e=>{
                if(e.keyCode!=KeyCode.LeftArrow && e.keyCode!=KeyCode.RightArrow) return;
                seek(Mathf.Clamp(position+(e.keyCode==KeyCode.LeftArrow?-1:1)*(e.shiftKey?.1f:1),0,length-.001f));
                e.StopPropagation();
            });
            var imported=clip ? Audition.ImportPeaks(clip) : null;
            if(imported!=null && imported.Length>0)
            {
                for(int i=0;i<peaks.Length;i++)
                {
                    int start=(int)((long)i*imported.Length/peaks.Length);
                    int end=(int)((long)(i+1)*imported.Length/peaks.Length);
                    for(int j=start;j<Math.Max(end,start+1);j++)
                        peaks[i]=Mathf.Max(peaks[i],Mathf.Abs(imported[j]));
                }
            }
            else if(clip && clip.loadType==AudioClipLoadType.DecompressOnLoad && clip.loadState==AudioDataLoadState.Loaded)
            {
                var chunk=new float[128*clip.channels];
                for(int i=0;i<peaks.Length;i++)
                {
                    if(!clip.GetData(chunk,(int)((long)clip.samples*i/peaks.Length))) break;
                    foreach(float f in chunk) peaks[i]=Mathf.Max(peaks[i],Mathf.Abs(f));
                }
            }
            generateVisualContent+=Draw;
        }
        void Draw(MeshGenerationContext ctx)
        {
            var p=ctx.painter2D;
            float w=contentRect.width,h=contentRect.height*.5f;
            if(w<=0) return;
            p.lineWidth=1.5f;
            float play=w*position/length;
            var accent=Dial.Gold;
            p.strokeColor=accent;
            p.BeginPath();
            bool past=false;
            for(float x=1;x<w;x+=3)
            {
                if(!past && x>play){p.Stroke();p.BeginPath();p.strokeColor=new Color32(133,151,177,255);past=true;}
                float v=Mathf.Max(.65f,peaks[(int)(x*peaks.Length/w)]*(h-5));
                p.MoveTo(new Vector2(x,h-v)); p.LineTo(new Vector2(x,h+v));
            }
            p.Stroke();
            void Line(float x,Color c,float width)
            {
                p.lineWidth=width; p.strokeColor=c; p.BeginPath();
                p.MoveTo(new Vector2(x,0));p.LineTo(new Vector2(x,h*2));p.Stroke();
            }
            if(regionOut>regionIn)
            {
                Line(w*regionIn/length,Dial.Mint,2);
                Line(w*regionOut/length,Dial.Mint,2);
            }
            if(marker>0) Line(w*marker/length,Dial.Mint,3);
            Line(Math.Max(1,play),accent,2);
            if(hover>=0) Line(hover,accent,1);
        }
    }

    internal static class StudioPointer
    {
        static Texture2D texture;
        internal static void Apply(VisualElement element)
        {
            if(!texture)
            {
                int n=EditorGUIUtility.pixelsPerPoint>1?32:24;
                texture=new Texture2D(n,n,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
                for(int y=0;y<n;y++)
                for(int x=0;x<n;x++)
                {
                    float a=x*24f/n,b=y*24f/n;
                    float edge=Mathf.Min(a-1,b-a*1.04f,19-b-a*.37f);
                    Color c=edge<0 ? Color.clear : edge<1.6f ? new Color32(22,25,30,255) : Dial.Gold;
                    texture.SetPixel(x,n-y-1,c);
                }
                texture.Apply(false,true);
            }
            element.style.cursor=new UnityEngine.UIElements.Cursor {texture=texture,hotspot=Vector2.one};
        }
        internal static void Release() { if(texture) UnityEngine.Object.DestroyImmediate(texture); }
    }
}
