using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Kinan.AudioKit.Editor
{
    internal sealed class Dial : VisualElement
    {
        internal static readonly Color Gold = new Color32(255,185,76,255);
        internal static readonly Color Mint = new Color32(85,213,196,255);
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
            p.fillColor=new Color32(49,54,63,255);
            p.BeginPath(); p.Arc(center,radius-4,0,360); p.Fill();
            var dir=new Vector2(Mathf.Cos(a*Mathf.Deg2Rad),Mathf.Sin(a*Mathf.Deg2Rad));
            p.lineWidth=2;
            p.BeginPath(); p.MoveTo(center+dir*(radius*.34f)); p.LineTo(center+dir*(radius-6)); p.Stroke();
        }
    }

    internal sealed class Waveform : VisualElement
    {
        readonly float[] peaks=new float[640];
        internal Waveform(AudioClip clip)
        {
            AddToClassList("wave");
            if(clip && clip.loadType==AudioClipLoadType.DecompressOnLoad && clip.loadState==AudioDataLoadState.Loaded)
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
            p.strokeColor=Dial.Gold;
            p.BeginPath();
            for(float x=1;x<w;x+=3)
            {
                float v=Mathf.Max(.65f,peaks[(int)(x*peaks.Length/w)]*(h-5));
                p.MoveTo(new Vector2(x,h-v)); p.LineTo(new Vector2(x,h+v));
            }
            p.Stroke();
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
