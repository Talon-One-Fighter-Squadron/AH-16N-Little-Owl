# Atlas graphics have full UVs and dedicated transparent geometry, including in the game export.
maps=D/'Maps'
regions=json.loads((maps/'Legend.json').read_text())
loaded={}
def tex(a,n,colors=True):
    if n not in loaded:
        im=bpy.data.images.load(str(maps/(n+'.png')));im.pack()
        if not colors:im.colorspace_settings.name='Non-Color'
        loaded[n]=im
    nodes=a.node_tree.nodes;node=nodes.new("ShaderNodeTexImage");node.image=loaded[n];return node
def stampmat(n,key,lit=False):
    a=material(n,(214,220,209),.06,.56)
    p=a.node_tree.nodes.get('Principled BSDF');t=tex(a,key)
    link=a.node_tree.links.new
    link(t.outputs[0],p.inputs['Base Color']);link(t.outputs[1],p.inputs['Alpha'])
    if lit:link(t.outputs[0],p.inputs['Emission Color']);p.inputs['Emission Strength'].default_value=1.2
stampmat('Ink','Legend')
stampmat('DeckInk','Legend')
def uvmap(o,uv):
    me=o.data;L=me.uv_layers.new(name='UVMap')
    for loop in me.loops:L.data[loop.index].uv=uv[loop.vertex_index]
    return o
def label(key,p,right,up,h,m='Ink',w=0,bend=None,nx=1,ny=1):
    x,y,dx,dy=regions[key];w=w or h*dx/dy
    R=V(right).normalized();H=V(up).normalized()
    vs=[];uv=[];fs=[]
    for k in range(ny+1):
        for i in range(nx+1):
            u=i/nx;v=k/ny
            a=V(p)+R*w*(u-.5)+H*h*(v-.5)
            if bend:a=bend(a)
            vs.append(a);uv.append(((x+dx*u)/2048.,1-(y+dy*(1-v))/2048.))
            f=k*(nx+1)+i
            if i<nx and k<ny:fs.append((f,f+1,f+nx+2,f+nx+1))
    return uvmap(mesh('Mark • '+key,vs,fs,m,False),uv)
def plate(key,pt,up,r,width,height,m):
    r=V(r)*width/2;up=V(up)*height/2
    return uvmap(mesh(key,[V(pt)-r-up,V(pt)+r-up,V(pt)+r+up,V(pt)-r+up],[(0,1,2,3)],m,False),[(0,0),(1,0),(1,1),(0,1)])
def rivet(p,axis,r=.006,m='Titanium',n=7):
    # Sub-pixel head facets used to flash silver when the camera backed away.
    if r<=.007 and m in ('Titanium','Steel'):m='Fastener'
    u=V(axis).normalized()
    if hardware(m) and r<=.008:
        M=V((0,0,1)).rotation_difference(u)
        N=7
        verts=circle(V(p)-u*r*.1,M,r,N)+[V(p)+u*r*.30]
        return mesh('Flush fastener',verts,[(i,(i+1)%N,N) for i in range(N)],m)
    return rod('Flush fastener',V(p)-u*r*.21,V(p)+u*r*.30,r,m,max(8,n),r*.81)
def dimring(n,p,normal,r,t,m='Titanium',N=22):
    if trim_pass and n in ('Retaining bezel','Glass edge'):N=36
    M=V((0,0,1)).rotation_difference(V(normal).normalized())
    return tube(n,circle(p,M,r,N),t,m,6,True)
def rounded(n,p,d,r,m='Parker',a=(0,0,0),b=.002,K=4):
    w,l,h=d;M=basis(a);r=min(r,w*.4999,h*.4999)
    if hardware(m):K=min(K,max(1,math.ceil(facets(m,r,4*K)/4)))
    profile=[(sx*(w*.5-r)+r*cos(t),sz*(h*.5-r)+r*sin(t)) for j,(sx,sz) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]) for t in span(j*pi*.5,(j+1)*pi*.5,K)]
    return rings(n,[[V(p)+M@V((x,y,z)) for x,z in profile] for y in [-l*.5,l*.5]],m,True,b,False)
