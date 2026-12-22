using System;
using System.Collections.Generic;
using UnityEngine;

namespace AH16N {
    // A compact single-stroke aviation alphabet with tabular digits. Vector
    // paths use a 6 by 10 cap grid. Cache coverage per cap height, once.
    internal sealed partial class Instrument {
        struct Ink {
            internal short x,y;
            internal byte alpha;
        }
        sealed class Cell {
            internal int w,h;
            internal Ink[] points;
        }
        // Avoid formatting the same small non-negative readouts every frame.
        static readonly string[] digits=new string[1024],headings=new string[360];
        internal static string Digits(int n)=>(uint)n<(uint)digits.Length?
            digits[n]??(digits[n]=n.ToString()):n.ToString();
        internal static string HeadingText(int n)=>headings[n]??(headings[n]=n.ToString("000"));
        static readonly Dictionary<char,string> strokes=new Dictionary<char,string> {
            ['0']="20110208192A4A596862514020 1852", ['1']="03202A 0A5A",
            ['2']="02012040516264090A6A", ['3']="00602444556668594A1A09",
            ['4']="505A 50060767", ['5']="60000444556668594A1A09",
            ['6']="514020110208192A4A59686655451505", ['7']="0060622A",
            ['8']="20110203142545546362514020 140608192A4A59686654",
            ['9']="091A4A59686251402011020415255564",
            ['A']="0A0730676A 1656", ['B']="0A0040516263544505 45566668594A0A",
            ['C']="624020110207192A4A68", ['D']="0A0030516367593A0A",
            ['E']="60000A6A 0454", ['F']="0A0060 0454",
            ['G']="624020110207192A4A59686535", ['H']="000A 606A 0565",
            ['I']="1050 303A 1A5A", ['J']="206068594A1A09",
            ['K']="000A 6006 246A", ['L']="000A6A",
            ['M']="0A0036606A", ['N']="0A006A60",
            ['O']="20110208192A4A596862514020", ['P']="0A0040516263544505",
            ['Q']="20110208192A4A596862514020 476A", ['R']="0A0040516263544505 356A",
            ['S']="5140201102041525455668594A1A09", ['T']="0060 303A",
            ['U']="0007192A4A596760", ['V']="00033A6360", ['W']="000A356A60",
            ['X']="006A 600A", ['Y']="003560 353A", ['Z']="00600A6A",
            ['.']="393A", [',']="392B", ['-']="1565", ['+']="0565 3238",
            ['/']="0A60", ['%']="0010120200 58686A5A58 600A", [':']="3233 3738",
            ['[']="50202A5A", [']']="10404A1A", ['<']="610569", ['>']="016509",
            ['#']="201A 605A 0363 0767", [' ']=""
        };
        static readonly Dictionary<int,Cell> letters=new Dictionary<int,Cell>();
        static int Code(char c)=>c<='9'?c-'0':c-'A'+10;
        static int Pitch(int h)=>Math.Max(5,(h*78+50)/100);
        static int Width(string s,int h)=>s.Length==0?0:Pitch(h)*s.Length-h/9;
        static Cell Glyph(char key,int h){
            int token=(h<<16)|key;
            if(letters.TryGetValue(token,out var cell))return cell;
            if(!strokes.TryGetValue(key,out var d))d="";
            int w=Pitch(h);
            var coverage=new byte[w*h];
            float r=Math.Max(.85f,h*.068f);
            float px=(w-1-2*r)/6f,py=(h-1-2*r)/10f;
            foreach(var run in d.Split(' ')){
                for(int i=2;i+1<run.Length;i+=2) {
                    float x0=r+Code(run[i-2])*px, y0=r+Code(run[i-1])*py;
                    float x1=r+Code(run[i])*px, y1=r+Code(run[i+1])*py;
                    float dx=x1-x0,dy=y1-y0,w2=dx*dx+dy*dy;
                    float inv=w2>0?1/w2:0;
                    for(int y=Math.Max(0,(int)(Math.Min(y0,y1)-r-1));y<=Math.Min(h-1,Math.Max(y0,y1)+r+1);y++)
                    for(int x=Math.Max(0,(int)(Math.Min(x0,x1)-r-1));x<=Math.Min(w-1,Math.Max(x0,x1)+r+1);x++){
                        float t=Mathf.Clamp01(((x-x0)*dx+(y-y0)*dy)*inv);
                        float u=x-x0-dx*t,v=y-y0-dy*t;
                        int j=y*w+x;
                        float value=Mathf.Clamp01(.54f+r-Mathf.Sqrt(u*u+v*v))*255f;
                        if(value>coverage[j])coverage[j]=(byte)value;
                    }
                }
            }
            // Keep exactly the pixels that participate in blending. Glyphs
            // are immutable once rasterised, irrespective of the panel width.
            int count=0;
            for(int j=0;j<coverage.Length;j++)if(coverage[j]>3)count++;
            var points=new Ink[count];
            int next=0;
            for(int j=0;j<coverage.Length;j++)if(coverage[j]>3)
                points[next++]=new Ink{x=(short)(j%w),y=(short)(j/w),alpha=coverage[j]};
            return letters[token]=new Cell{w=w,h=h,points=points};
        }
        public void Text(int x,int y,string s,Color32 color,int size=18,int align=0){
            if(string.IsNullOrEmpty(s))return;
            size=Math.Max(7,size);
            if(align!=0)x-=(Width(s,size)*align)>>1;
            foreach(char c in s){
                if(c==' '){x+=Pitch(size);continue;}
                var g=Glyph(c,size);
                bool clipped=x<0||y<0||x+g.w>width||y+g.h>height;
                int origin=(height-1-y)*width+x;
                foreach(var p in g.points){
                    if(clipped&&((uint)(x+p.x)>=(uint)width||(uint)(y+p.y)>=(uint)height))continue;
                    int i=origin+p.x-p.y*width;
                    byte alpha=p.alpha;
                    if(alpha>=252)pixels[i]=color;
                    else{
                        var bg=pixels[i];
                        pixels[i]=new Color32(
                            (byte)(bg.r+(((color.r-bg.r)*alpha)>>8)),
                            (byte)(bg.g+(((color.g-bg.g)*alpha)>>8)),
                            (byte)(bg.b+(((color.b-bg.b)*alpha)>>8)),255);
                    }
                }
                x+=g.w;
            }
        }
        public void Mid(int x,int y,string s,Color32 c,int h=18)=>Text(x,y,s,c,h,1);
        public void Right(int x,int y,string s,Color32 c,int h=18)=>Text(x,y,s,c,h,2);
    }
}
