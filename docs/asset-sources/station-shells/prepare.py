"""Rebuild the two Unity-ready OBJ meshes from the pinned original OBJ sources."""
import json, math, pathlib, hashlib, shutil
from collections import Counter
from pathlib import Path

base=Path(__file__).resolve().parent
src=base/'source/addons/kaykit_space_base_bits/Assets/obj'
dst=base/'receiver'
dst.mkdir(exist_ok=True)
texture='spacebits_texture.png'
shutil.copyfile(src/texture,dst/texture)
assert (src/'cargo_A.mtl').read_bytes()==(src/'basemodule_A.mtl').read_bytes()
shutil.copyfile(src/'cargo_A.mtl',dst/'spacebits_texture.mtl')
def read(path):
    rows=[line.split() for line in path.read_text().splitlines() if line.strip()]
    def attrs(key):
        return [tuple(map(float,t[1:])) for t in rows if t[0]==key]
    f=[[tuple(int(i)-1 for i in ref.split('/')) for ref in t[1:]] for t in rows if t[0]=='f']
    v,uv,n=attrs('v'),attrs('vt'),attrs('vn')
    assert all(len(t) in (3,4) for t in f)
    assert all(0<=i<len(v) and 0<=j<len(uv) and 0<=k<len(n) for t in f for i,j,k in t)
    assert all(math.isfinite(c) for t in (v+uv+n) for c in t)
    assert all(0<=c<=1 for t in uv for c in t)
    assert all(abs(math.hypot(*vec)-1)<.0002 for vec in n)
    assert sum(row[0]=='usemtl' for row in rows)==1
    return v,uv,n,f
def dims(v):
    axes=list(zip(*v))
    lo=list(map(min,axes))
    hi=list(map(max,axes))
    return lo,hi,[round(b-a,7) for a,b in zip(lo,hi)]
def minus(a,b): return [i-j for i,j in zip(a,b)]
def cross(a,b):
    return tuple(a[i-2]*b[i-1]-a[i-1]*b[i-2] for i in range(3))
def unit(v):
    return tuple(c/math.hypot(*v) for c in v)
def check(path):
    v,uv,n,faces=read(path)
    tris=[[t[0],t[i-1],t[i]] for t in faces for i in range(2,len(t))]
    positions=[tuple(v[i] for i,j,k in tri) for tri in tris]
    assert all(math.hypot(*cross(minus(b,a),minus(c,a)))>1e-10 for a,b,c in positions)
    lo,hi,size=dims(v)
    return dict(vertices=len(v),uvs=len(uv),normals=len(n),triangles=len(tris),coincident_triangles=len(positions)-len(set(tuple(sorted(t)) for t in positions)),minimum=lo,maximum=hi,size=size)
def fit(source,name,target):
    path=src/(source+'.obj')
    v,uv,n,faces=read(path)
    receiver=source=='cargo_A'
    if receiver:
        # Both duplicated top caps lie on the lid. Keep only the shell and its side latches.
        faces=[t for t in faces if max(v[i][1] for i,j,k in t)<=.5]
    used=sorted({i for t in faces for i,j,k in t})
    lo,hi,span=dims([v[i] for i in used])
    scale=[a/b for a,b in zip(target,span)]
    center=[(a+b)/2 for a,b in zip(lo,hi)]
    center[1]=lo[1]
    coords=[tuple((c-o)*s for c,o,s in zip(v[i],center,scale)) for i in used]
    vi={old:new+1 for new,old in enumerate(used)}
    newuv={}; newnormal={}; polygons=[]
    for face in faces:
        parts=[]
        for i,j,k in face:
            tex=uv[j]
            if receiver:
                x,y,z=v[i]
                # Use the authored atlas' blue-grey lid, ivory body, navy base and cyan latches.
                if all(v[u][1]==.5 for u,_,_ in face):
                    tex=(.31+x*.1,.536+z*.06)
                elif i>=66:
                    tex=(.058+.05*x,.651+.3*y)
                elif max(v[u][1] for u,_,_ in face)<=.25:
                    tex=(.625+x*.08,.055+.56*y)
                else:
                    tex=(.183+x*.08,.82+.27*y)
            normal=unit(tuple(c/s for c,s in zip(n[k],scale)))
            parts.append(f'{vi[i]}/{newuv.setdefault(tex,len(newuv)+1)}/{newnormal.setdefault(normal,len(newnormal)+1)}')
        for i in range(2,len(parts)):
            polygons.append('f '+' '.join([parts[0],parts[i-1],parts[i]]))
    lines=['# Kay Lousberg / KayKit Space Base Bits 1.0 / CC0 1.0 / adapted for Space Drill Factory',
           'mtllib spacebits_texture.mtl','o '+name]
    for key,values in [('v',coords),('vt',newuv),('vn',newnormal)]:
        lines.extend(key+' '+' '.join(f'{x:.8f}' for x in vec) for vec in values)
    out=dst/(name+'.obj')
    out.write_text('\n'.join(lines+['usemtl spacebits_texture','s off']+polygons)+'\n')
    result=check(out)
    assert result['size']==list(target) and result['coincident_triangles']==0
    return dict(source=path.name,original=check(path),adapted=result,scale=scale,origin=center)
result={'ReceiverShell':fit('cargo_A','ReceiverShell',(1.55,.70,1.21)),
        'PurifierBase':fit('basemodule_A','PurifierBase',(1.46,.50,1.60))}
(base/'geometry.json').write_text(json.dumps(result,indent=2)+'\n')
print((base/'geometry.json').read_text())
