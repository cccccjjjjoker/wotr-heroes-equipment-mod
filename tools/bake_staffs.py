"""Offline regeneration only. Run from repo root with UnityPy 1.25.2 and the
original HeroesWeapons_content extracted from the v0.3.5.4 ZIP as argument.
The ordinary mod build consumes the baked bundle and masks without UnityPy.
"""
import gzip
import hashlib
import json
import math
import struct
import sys
from pathlib import Path

import UnityPy
from UnityPy.streams import EndianBinaryReader

G = 1.1955715417861938
S = 256
# Total length, width, piecewise mapping from source height fraction to height
# above the foot, local glow centre (above foot), vertical radius of the glow.
STAFFS = {
    "StaffoftheNetherworld": (2.06, 1.12, [(.095,.25),(.218,.70),(.314,G),(.39,1.32695),(.605,1.58028)],1.824,.115),
    "LivingArtifact_NecromancersStaff": (2, 1.06, [(.18,.33),(.54,G),(.71,1.56)],1.81,.083),
    "LivingArtifact_ThunderStaff": (2.08, 1.06, [(.27,.41),(.54,G),(.73,1.62016)],1.87,.107),
    "LivingArtifact_HavenStaff": (2, 1.035, [(.42,.90),(.484,1.055),(.55,G),(.745,1.58)],1.787,.143),
    "StaffofCrystalRose": (2.16, 1.09, [(.18,.305),(.293,.68),(.363,1.115),(.405,G),(.448,1.30),(.619,1.5414),(.807,1.8292),(.93,2.012),(.99385,2.12)],2.062,.107),
    "LivingArtifact_WillOfUrgash": (2, 1, [(.555,G),(.74,1.57)],1.822,.128),
    "LivingArtifact_SoulreaverStaff": (2, 1.05, [(.2,.34),(.54,G),(.655,1.455)],1.776,.147),
    "DragonboneStaff": (2.24, .995, [(.187,.298),(.466,G),(.519,1.427),(.73,1.737),(.855,1.94)],1.831,.064),
    "LivingArtifact_StrongholdStaff": (2, 1, [(.378,.837),(.503,1.111),(.544,G),(.738,1.592)],1.795,.122),
    "LivingArtifact_StaffOfTheTides": (2, 1.04, [(.2,.345),(.457,.922),(.565,G),(.686,1.481)],1.831,.136),
    "NamelessStaffs": (2, 1.05, [(.17,.287),(.414,G),(.59,1.433)],1.817,.151),
    "LivingArtifact_TheOblivion": (2, 1.045, [(.196,.385),(.456,.988),(.572,G),(.708,1.454),(.824,1.655)],1.808,.117),
    "LivingArtifact_StaffOfSarAggreth": (2, 1.03, [(.18,.3),(.385,.88),(.553,G),(.67,1.42),(.77,1.64)],1.812,.117),
    "Staff_Ashas_Eightfold": (2, 1.12, [(.183,.291),(.505,G),(.568,1.371),(.66,1.51)],1.797,.157),
    "LivingArtifact_StaffOfCleansing": (2, 1.055, [(.244,.4),(.525,G),(.743,1.59)],1.846,.117)
}


def mask(v, mesh, center, radius, name):
    # Rasterise a scalar emissive weight in UV0. Don't illuminate the lower
    # shaft where the artist reused the same UVs as the ornament.
    mirrored = name in ('LivingArtifact_ThunderStaff','LivingArtifact_TheOblivion')
    out, exclude = bytearray(S*S), bytearray(S*S)
    for a,b,c in struct.iter_unpack('<HHH', bytes(mesh.m_IndexBuffer)):
        (x,y,h,x0),(u,w,k,x1),(s,t,l,x2) = (v[i] for i in (a,b,c))
        det = (u-x)*(t-y)-(s-x)*(w-y)
        if abs(det) < 1e-7:
            continue
        for j in range(math.floor(min(y,w,t)), math.ceil(max(y,w,t))):
            for i in range(math.floor(min(x,u,s)), math.ceil(max(x,u,s))):
                p = ((i+.5-x)*(t-y)-(j+.5-y)*(s-x))/det
                q = ((j+.5-y)*(u-x)-(i+.5-x)*(w-y))/det
                if min(p,q,1-p-q) < -1e-6:
                    continue
                height = h + (k-h)*p + (l-h)*q
                idx = j%S*S + i%S
                if (.55 if mirrored else 0) <= height < center-2*radius:
                    exclude[idx] = 1
                dist2 = ((height-center)/radius)**2
                if name == "DragonboneStaff":
                    # Confine the green light to the inset rather than the bone rim.
                    dist2 += ((x0+(x1-x0)*p+(x2-x0)*q+.025)/.034)**2
                val = max(0,1-dist2)
                out[idx] = max(out[idx], round(255*val*val))
    return bytes(x if not block else 0 for x,block in zip(out,exclude))


def unit(x,y,z):
    n = math.hypot(x,y,z) or 1
    return x/n,y/n,z/n


def bake(name, ref, stream, cab):
    m = ref.read()
    length,width,knots,gem,radius = STAFFS[name]
    points = [(0,0),*knots,(1,length)]
    start = m.m_StreamData.offset
    count = m.m_VertexData.m_VertexCount
    assert m.m_StreamData.size == 32*count and len(m.m_SubMeshes)==1 and not m.m_IndexFormat
    assert [(c.offset,c.format) for c in m.m_VertexData.m_Channels if c.dimension] == [(0,0),(12,1),(20,1),(28,1)]
    old = list(struct.iter_unpack('<3f10e',stream[start:start+32*count]))
    ymin,ymax = min(p[1] for p in old),max(p[1] for p in old)
    verts,uv = [],[]
    for i,(x,y,z,nx,ny,nz,_,tx,ty,tz,_,u,v) in enumerate(old):
        f = (y-ymin)/(ymax-ymin)
        j = next(k for k in range(1,len(points)) if points[k][0]>=f)
        a,b = points[j-1]
        c,d = points[j]
        slope = (d-b)/(c-a)
        height = b+(f-a)*slope
        dy = slope/(ymax-ymin)
        r = width
        if name == 'StaffofCrystalRose' and f>.95:
            r *= .23 if f>.993 else 1-.16*(f-.95)/.043
            if f>.965:
                height = length-2.18*r*math.hypot(x,z)
        pos = x*r,height-G,z*r
        vert = start+i*32
        struct.pack_into('<3f3e',stream,vert,*pos,*unit(nx/r,ny/dy,nz/r))
        struct.pack_into('<3e',stream,vert+20,*unit(tx*r,ty*dy,tz*r))
        verts.append(pos)
        uv.append((u*S,v*S,height,pos[0]))
    bounds = [(min(axis),max(axis)) for axis in zip(*verts)]
    assert abs(bounds[1][0]+G)<1e-5 and abs(bounds[1][1]+G-length)<1e-5
    box = struct.pack('<6f',*[(a+b)/2 for a,b in bounds],*[(b-a)/2 for a,b in bounds])
    reader = ref.deref()
    raw = reader.get_raw_data()
    # Mesh and its only submesh have identical bounds. Keep every other
    # serialized field and every path ID byte-for-byte intact.
    box0 = m.m_LocalAABB
    pattern = struct.pack('<6f',*[getattr(vec,k) for vec in (box0.m_Center,box0.m_Extent) for k in 'xyz'])
    assert raw.count(pattern)==2
    cab[reader.byte_start:reader.byte_start+len(raw)] = raw.replace(pattern,box)
    # Both tips of these two staves share the same texture coordinates.
    weights=mask(uv,m,gem,radius,name)
    print(name,count,length,round(gem-G,4),sum(w>0 for w in weights))
    assert max(weights)>128
    return weights


def main(src):
    assert hashlib.sha256(src.read_bytes()).hexdigest()=='ad51fbd923ba54ef69f62be31145cd6f4ba490b1562fb3f1e04e33a9d49d5cdd'
    env = UnityPy.load(str(src))
    bundle = next(iter(env.files.values()))
    asset,res = bundle.files
    cab = bytearray(bundle.files[asset].reader.bytes)
    stream = bytearray(bundle.files[res].bytes)
    masks = {}
    for o in env.objects:
        if o.type.name!='MeshFilter':
            continue
        mf=o.read()
        name=mf.m_GameObject.read().m_Name
        if name in STAFFS:
            masks[name]=bake(name,mf.m_Mesh,stream,cab)
    assert masks.keys()==STAFFS.keys()
    for key,data in ((asset,cab),(res,stream)):
        entry = EndianBinaryReader(bytes(data))
        entry.flags = bundle.files[key].flags
        bundle.files[key]=entry
    packed=bundle.save('original')
    verify=next(iter(UnityPy.load(packed).files.values()))
    assert verify.files[asset].reader.bytes==cab and verify.files[res].bytes==stream
    target=Path('HeroesEquipmentMod/AssetBundles')
    (target/'HeroesWeapons_content').write_bytes(packed)
    path=target/'weapon-transforms.json'
    config=json.loads(path.read_text(encoding='utf-8-sig'))
    for name,(length,*_) in STAFFS.items():
        config.setdefault(name,{})['length']=length
    path.write_text(json.dumps(config,indent=2)+'\n',encoding='utf-8',newline='\n')
    out=Path('src/StaffGlow')
    out.mkdir(exist_ok=True)
    for name,data in masks.items():
        (out/(name+'.gz')).write_bytes(gzip.compress(data,mtime=0))


if __name__=='__main__':
    main(Path(sys.argv[1]))
