using System;
using UnityEngine;
using V=UnityEngine.Vector3;

public static partial class LB {
    // Two curved decal surfaces at the broad station on the original boom.
    // Each row follows its taper. Both sides read upright from outside.
    static void BadgeSheet(V pivot,ref V[] verts,ref V[] normals,ref Vector2[] uv){
        int k=verts.Length;
        Array.Resize(ref verts,k+126);Array.Resize(ref normals,k+126);Array.Resize(ref uv,k+126);
        foreach(int side in new[]{-1,1})for(int row=0;row<=20;row++)for(int col=0;col<=2;col++){
            float u=col*.5f,v=row*.05f;
            float y=3.128f-side*(u-.5f)*.296f;
            float t=(y-2.89f)/1.22f,w=.175f-.035f*t,h=.171f-.043f*t;
            float z=(v-.5f)*.228f, p=2f/.87f;
            float f=Mathf.Pow(1-Mathf.Pow(Mathf.Abs(z)/h,p),1/p);
            verts[k]=new V(side*(w*f+.0017f),1.785f-.081f*t+z-1.23f,-y)-pivot;
            float slope=Mathf.Sign(z)*w/h*Mathf.Pow(Mathf.Abs(z)/(h*f),p-1);
            normals[k]=new V(side,slope,-.03f-.0664f*slope).normalized;
            uv[k++]=new Vector2(u,v);
        }
    }
    static int[] BadgeIndices(int start){
        int[] ids=new int[480];int k=0;
        for(int side=0;side<2;side++)for(int row=0;row<20;row++)for(int col=0;col<2;col++){
            int a=start+side*63+3*row+col;
            ids[k++]=a;ids[k++]=a+3;ids[k++]=a+1;
            ids[k++]=a+1;ids[k++]=a+3;ids[k++]=a+4;
        }
        return ids;
    }
}
