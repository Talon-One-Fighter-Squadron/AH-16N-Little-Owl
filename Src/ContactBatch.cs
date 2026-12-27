using System;
using UnityEngine;
namespace AH16N {
    internal sealed partial class Perimeter {
        internal readonly ContactBatch prints=new ContactBatch();
    }
    // The contact shader multiplies the terrain by the opacity of each patch.
    // Keep every original patch and tint. Only stationary members of the same
    // detail share a renderer. The anchor follows world origin shifts.
    internal sealed class ContactBatch {
        readonly Sentry[] members=new Sentry[8];
        static readonly CombineInstance[][] work=new CombineInstance[9][];
        int count;
        Mesh combined;
        bool failed;
        internal void Remove(Sentry member){
            if(member.batch!=this)return;
            int i=0;while(i<count&&members[i]!=member)i++;
            if(i==count)return;
            member.Contact(null,true,null);
            members[i]=members[--count];members[count]=null;
            Refresh();
        }
        internal void Join(Sentry member){
            if(failed||member.batch==this||count==8)return;
            if(count>0&&members[0].Stamp.sharedMaterial!=member.Stamp.sharedMaterial)return;
            members[count++]=member;
            Refresh();
        }
        void Refresh(){
            if(count==0){
                if(combined)UnityEngine.Object.Destroy(combined);combined=null;return;
            }
            if(count==1){members[0].Contact(this,true,null);return;}
            var parts=work[count]??(work[count]=new CombineInstance[count]);
            try{
                if(!combined){combined=new Mesh{name="Squad contact",hideFlags=HideFlags.HideAndDontSave};combined.MarkDynamic();}
                var origin=members[0].Stamp.transform.worldToLocalMatrix;
                for(int i=0;i<count;i++){
                    parts[i].mesh=members[i].StampMesh;
                    parts[i].transform=i==0?Matrix4x4.identity:origin*members[i].Stamp.transform.localToWorldMatrix;
                }
                combined.Clear();
                combined.CombineMeshes(parts,true,true,false);
                if(combined.vertexCount!=16*count)throw new InvalidOperationException("Contact mesh mismatch");
                combined.RecalculateBounds();
                for(int i=0;i<count;i++)members[i].Contact(this,i==0,i==0?combined:null);
            }catch(Exception ex){
                failed=true;
                for(int i=0;i<count;i++)if(members[i])members[i].Contact(null,true,null);
                Array.Clear(members,0,count);count=0;
                if(combined)UnityEngine.Object.Destroy(combined);combined=null;
                LittleOwl.Log.LogWarning("Keeping individual contact meshes: "+ex.Message);
            }finally{Array.Clear(parts,0,parts.Length);}
        }
    }
    internal sealed partial class Sentry {
        internal ContactBatch batch;
        MeshFilter stampFilter;
        internal MeshRenderer Stamp=>footMark;
        internal Mesh StampMesh=>footMesh;
        internal void Contact(ContactBatch owner,bool show,Mesh mesh){
            batch=owner;
            if(stampFilter)stampFilter.sharedMesh=mesh?mesh:footMesh;
            if(footMark)footMark.forceRenderingOff=!show;
        }
        void GroupContact(){
            if(batch==null&&detail!=null&&fixedMark&&onPost&&!lost&&!returning&&!embarked&&footMark&&footMesh)
                detail.prints.Join(this);
        }
    }
}
