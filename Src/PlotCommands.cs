using System.Collections.Generic;
using UnityEngine;

namespace AH16N {
    // Only used by the local auxiliary navigation page. Compare final screen
    // coordinates and labels in painter order. No timer, digest or contact limit.
    internal sealed class PlotCommands {
        enum Op:byte { Rect,Box,Line,Text }
        struct Mark {
            internal Op op;
            internal int x,y,w,h,size;
            internal Color32 color;
            internal string text;
            internal bool Same(in Mark m){
                return op==m.op&&x==m.x&&y==m.y&&w==m.w&&h==m.h&&size==m.size&&
                    color.r==m.color.r&&color.g==m.color.g&&color.b==m.color.b&&color.a==m.color.a&&text==m.text;
            }
        }
        readonly List<Mark> marks=new List<Mark>(272);
        int grid=-1,gridCount,cursor;
        bool dirty;
        internal void Invalidate(){grid=-1;}
        internal bool Begin(int key){
            dirty=grid!=key;
            cursor=dirty?0:gridCount;
            return dirty;
        }
        internal void EndGrid(int key){grid=key;gridCount=cursor;}
        void Push(Op op,int x,int y,int w,int h,Color32 color,int size=0,string text=null){
            var m=new Mark{op=op,x=x,y=y,w=w,h=h,color=color,size=size,text=text};
            if(cursor==marks.Count){marks.Add(m);dirty=true;}
            else if(dirty||!marks[cursor].Same(m)){marks[cursor]=m;dirty=true;}
            cursor++;
        }
        internal void Line(float ax,float ay,float bx,float by,Color32 c,int t=2)=>
            Push(Op.Line,Mathf.RoundToInt(ax),Mathf.RoundToInt(ay),Mathf.RoundToInt(bx),Mathf.RoundToInt(by),c,t);
        internal void Rect(int x,int y,int w,int h,Color32 c)=>Push(Op.Rect,x,y,w,h,c);
        internal void Box(int x,int y,int w,int h,Color32 c,int r=2)=>Push(Op.Box,x,y,w,h,c,r);
        internal void Text(int x,int y,string text,Color32 c,int size)=>Push(Op.Text,x,y,0,0,c,size,text);
        internal void Mid(int x,int y,string text,Color32 c,int size)=>Push(Op.Text,x,y,1,0,c,size,text);
        internal void Right(int x,int y,string text,Color32 c,int size)=>Push(Op.Text,x,y,2,0,c,size,text);
        internal bool Paint(Instrument output){
            // A disappearing last symbol matters even if the prefix matched.
            if(!dirty&&cursor==marks.Count)return false;
            if(marks.Count>cursor)marks.RemoveRange(cursor,marks.Count-cursor);
            output.Clear();
            foreach(var m in marks){
                switch(m.op){
                    case Op.Rect:output.Rect(m.x,m.y,m.w,m.h,m.color);break;
                    case Op.Box:output.Box(m.x,m.y,m.w,m.h,m.color,m.size);break;
                    case Op.Line:output.Line(m.x,m.y,m.w,m.h,m.color,m.size);break;
                    case Op.Text:output.Text(m.x,m.y,m.text,m.color,m.size,m.w);break;
                }
            }
            return true;
        }
    }
}
