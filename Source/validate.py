"""Read-only CBP2 validation for ChillBP.
Usage: python validate.py model.cbp path/to/level3
The same file can run in Blender: blender -b --python validate.py -- model.cbp path/to/level3
Print one JSON object. Does not write game or model files.
"""
import json, sys, struct, math
from pathlib import Path
from hashlib import sha256
import numpy as np

def inspect_model(path,rig):
    size=path.stat().st_size
    if not 12 <= size <= 256*1024*1024: raise ValueError('Unexpected file size')
    with path.open('rb') as f:
        def read(n):
            b=f.read(n)
            if len(b)!=n: raise ValueError('Truncated data')
            return b
        def count(limit):
            i=int.from_bytes(read(4),'little')
            if i>limit: raise ValueError('Invalid count at byte %d'%f.tell())
            return i
        def blob(limit):return read(count(limit))
        def name():return blob(512).decode('utf8')
        if read(4)!=b'CBP2':raise ValueError('Expected CBP2')
        bones=[]

        for i in range(count(255)):
            n=name()
            if not n.startswith('Character_') or n[10:] not in rig or n in bones:raise ValueError('Binding '+n)
            bones.append(n)
            if not all(map(math.isfinite,struct.unpack('<16f',read(64)))):raise ValueError('Bind matrix')
        if not {'Character_Head','Character_Hips'}<=set(bones):raise ValueError('Missing head or hips')
        nv=count(500000)
        verts=np.frombuffer(read(52*nv),dtype='<8f4,4u1,<4f4')
        if not nv or verts['f1'].max()>=len(bones):raise ValueError('Bone index')
        weights=verts['f2']
        if not np.isfinite(verts['f0']).all() or not np.allclose(weights.sum(1),1,atol=1e-4) or weights.min()<0:raise ValueError('Vertex data')
        mats={};atlas=False
        for _ in range(count(128)):
            n=name()
            if n in mats:raise ValueError('Duplicate material '+n)
            tex=blob(32000000);mask=blob(8000000)
            if tex and not tex.startswith(b'\x89PNG\r\n\x1a\n'):raise ValueError('Texture '+n)
            if '_bdu_mdn_' in n and tex:
                atlas=True
                if mask.startswith(b'BPA1'):
                    w,h=struct.unpack_from('<II',mask,4)
                    if (w,h)!=struct.unpack_from('>II',tex,16) or len(mask)!=12+w*h:raise ValueError('Visibility map dimensions')
            if n in ('BP_Choker','BP_Pendant','BP_Cotton','BP_Brass') and not atlas:raise ValueError('Atlas order')
            if n=='BP_HairGlint':
                w,h=struct.unpack_from('<II',mask)
                if not 0<w<=2048 or not 0<h<=2048 or len(mask)!=8+w*h:raise ValueError('Highlight mask')
            nt=count(3000000)
            if not nt or nt%3 or np.frombuffer(read(nt*4),'<u4').max()>=nv:raise ValueError('Triangles '+n)
            mats[n]=nt//3
        shapes=[]
        for _ in range(count(64)):
            n=name()
            d=np.frombuffer(read(count(nv)*16),dtype=[('index','<u4'),('delta','<f4',3)])
            if n in shapes or not len(d) or d['index'].max()>=nv or not np.isfinite(d['delta']).all():raise ValueError('Shape '+n)
            shapes.append(n)
        if f.read(1):raise ValueError('Unexpected trailing data')
    return dict(format='CBP2',sha256=sha256(path.read_bytes()).hexdigest(),vertices=nv,
                bones=len(bones),triangles=sum(mats.values()),materials=mats,shapes=shapes)
if __name__=='__main__':
    try: print(json.dumps(inspect_model(Path(sys.argv[-2]),__import__('runpy').run_path(str(Path(__file__).with_name('skeleton.py')))['bind_pose'](sys.argv[-1])),ensure_ascii=False))
    except Exception as exc:
        print(json.dumps({'error':str(exc)},ensure_ascii=False));sys.exit(1)

