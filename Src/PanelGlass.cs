using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AH16N {
    internal sealed partial class FlightDeck {
        Material panelGlass,panelMetal;
        Mesh lensMesh;
        GameObject lensAssembly;

        void ReleasePanelGlass(){
            if(lensAssembly)Destroy(lensAssembly);
            if(lensMesh)Destroy(lensMesh);
        }

        // A single local assembly. Use the inside face of the aircraft's acrylic
        // for a dim, view-dependent probe reflection, without the exterior sun
        // glint. Nothing is painted into the symbology or the sensor feed.
        void FitPanelGlass(){
            if(!panelGlass||!panelMetal||!pfdFace||lensMesh)return;
            var points=new List<Vector3>(440);
            var normals=new List<Vector3>(440);
            var lenses=new List<int>(660);
            var scuffs=new List<int>(240);
            var right=Vector3.right;
            var up=Vector3.Cross(right,dialAxis);
            // Dimensions in mm in the tilted instrument panel plane. Origin is
            // the midpoint between the top two pointer pivots in Aircraft.bin.
            var origin=new Vector3(0,.31561267f,.40760986f);
            Vector3 Point(float x,float y,float front)=>origin+.001f*(right*x+up*y+dialAxis*front);
            void Vertex(Vector3 p,Vector3 n){points.Add(p);normals.Add(n);}
            void Triangle(List<int> dst,int i,int j,int k){dst.Add(i);dst.Add(j);dst.Add(k);}
            void Window(float x,float y,float w,float h,float depth){
                int b=points.Count;
                Vertex(Point(x-w,y-h,depth),dialAxis);
                Vertex(Point(x+w,y-h,depth),dialAxis);
                Vertex(Point(x+w,y+h,depth),dialAxis);
                Vertex(Point(x-w,y+h,depth),dialAxis);
                Triangle(lenses,b,b+1,b+2);Triangle(lenses,b,b+2,b+3);
            }
            // Small, tapered streaks of exposed metal on high points of the
            // bezel. Use the existing lit hardware finish so they darken at night.
            void Nick(Vector3 p,Vector3 along,Vector3 across,float length,float width){
                int b=points.Count;
                var l=along*(.0005f*length);
                var w=across*(.0005f*width);
                Vertex(p-l,dialAxis);Vertex(p-l*.2f+w,dialAxis);
                Vertex(p+l,dialAxis);Vertex(p-l*.4f-w,dialAxis);
                Triangle(scuffs,b,b+1,b+2);Triangle(scuffs,b,b+2,b+3);
            }
            Window(0,-21,50,59,-7.15f);
            Window(0,-163,50,59,-7.15f);
            for(int sign=-1;sign<=1;sign+=2){
                float cx=299*sign;
                Window(cx,7,105.5f,87,-8.65f);
                Nick(Point(cx+sign*94,114.9f,-10.95f),right,up,9,.72f);
                Nick(Point(cx+sign*101,114.8f,-10.95f),right,up,2.7f,.5f);
                Nick(Point(cx-sign*97,-100.9f,-10.95f),right,up,5,.8f);
                Nick(Point(cx+sign*128,sign*62,-10.95f),up,-right,6,.64f);
            }
            const int steps=32;
            for(int i=0;i<hands.Length;i++){
                float x=i<3?-115:115,y=-97*(i%3);
                int centre=points.Count;
                Vertex(Point(x,y,2.95f),dialAxis);
                for(int j=0;j<steps;j++){
                    float a=j*(2*Mathf.PI/steps);
                    var radius=right*Mathf.Cos(a)+up*Mathf.Sin(a);
                    // Clear the 0.7 mm needle at its 34 mm tip throughout the sweep.
                    Vertex(Point(x,y,.60f)+radius*.039f,(dialAxis+radius*.12f).normalized);
                    Triangle(lenses,centre,centre+1+j,centre+1+(j+1)%steps);
                }
                for(int j=0;j<3;j++){
                    float a=i*2.37f+j*2.51f;
                    var radial=right*Mathf.Cos(a)+up*Mathf.Sin(a);
                    var tangent=Vector3.Cross(radial,dialAxis);
                    var edge=Point(x,y,-.08f)+radial*.03975f;
                    Nick(edge,tangent,-radial,3.6f+j,.65f);
                    if(j==1)Nick(edge+tangent*.004f,tangent,-radial,1.8f,.45f);
                }
            }
            lensMesh=new Mesh{name="AH16N instrument covers",hideFlags=HideFlags.DontSave};
            lensMesh.SetVertices(points);lensMesh.SetNormals(normals);
            lensMesh.subMeshCount=2;
            lensMesh.SetTriangles(lenses,0,false);lensMesh.SetTriangles(scuffs,1,false);
            lensMesh.RecalculateBounds();
            lensMesh.UploadMeshData(true);
            lensAssembly=new GameObject("Instrument covers"){layer=pfdFace.gameObject.layer};
            lensAssembly.transform.SetParent(pfdFace.transform,false);
            lensAssembly.AddComponent<MeshFilter>().sharedMesh=lensMesh;
            var display=lensAssembly.AddComponent<MeshRenderer>();
            display.shadowCastingMode=ShadowCastingMode.Off;
            display.receiveShadows=false;
            display.sharedMaterials=new[]{panelGlass,panelMetal};
        }
    }
}
