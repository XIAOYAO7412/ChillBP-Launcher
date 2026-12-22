"""Read only the transform hierarchy needed to fit a model to the local game."""
from pathlib import Path
import re
import struct
import numpy as np

def objects(path):
    raw=Path(path).read_bytes()
    def i32(offset): return struct.unpack_from('<i',raw,offset)[0]
    base=struct.unpack_from('>Q',raw,32)[0]
    pos=raw.index(b'\0',48)+6
    count=i32(pos)
    if not 0<count<10000 or base>=len(raw): raise ValueError('Unknown Unity scene format')
    pos+=4
    types=[]
    for _ in range(count):
        kind=i32(pos)
        types.append(kind)
        pos+=23+16*(kind==114)
    count=i32(pos)
    pos+=4
    if not 0<count<=len(raw)//24: raise ValueError('Invalid object count')
    for _ in range(count):
        pos=(pos+3)&~3
        oid,offset,length,index=struct.unpack_from('<qqIi',raw,pos)
        pos+=24
        if types[index] in (1,4):
            yield oid,types[index],raw[base+offset:base+offset+length]

def bind_pose(path):
    gameobjects={}
    nodes={}
    for key,t,data in objects(path):
        if t==1:
            i=8+12*struct.unpack_from('<I',data)[0]
            length=struct.unpack_from('<I',data,i)[0]
            gameobjects[key]=data[i+4:i+4+length].decode('utf8','replace')
        else:
            nodes[key]=data
    def ref(v,i): return struct.unpack_from('<q',v,i)[0]
    def count(v): return struct.unpack_from('<I',v,52)[0]
    def name(key): return gameobjects[ref(nodes[key],4)]
    def parent(key):
        v=nodes[key]
        return ref(v,60+12*count(v))
    hips=[k for k in nodes if name(k)=='Character_Hips']
    if len(hips)!=1: raise ValueError('Unknown character hierarchy')
    root=parent(parent(hips[0]))
    if name(root)!='Character': raise ValueError('Unknown character root')
    result={}
    visited=set()
    def visit(key,world):
        if key in visited: raise ValueError('Invalid hierarchy')
        visited.add(key)
        v=nodes[key]
        x,y,z,w,a,b,c,u,h,s=struct.unpack_from('<10f',v,12)
        mat=np.array([[1-2*(y*y+z*z),2*(x*y-w*z),2*(x*z+w*y),a],
                      [2*(x*y+w*z),1-2*(x*x+z*z),2*(y*z-w*x),b],
                      [2*(x*z-w*y),2*(y*z+w*x),1-2*(x*x+y*y),c],[0,0,0,1]])@np.diag([u,h,s,1])
        cur=world@mat
        n=name(key)
        if re.fullmatch(r'Character_((Left|Right)(Shoulder|Arm|ForeArm|Hand((Index|Middle|Ring|Pinky|Thumb)[1234])?|UpLeg|Leg|Foot|ToeBase)|Head|Neck|Hips|Spine[12]?)',n):
            result[n[10:]]=cur.tolist()
        for i in range(count(v)):
            visit(ref(v,60+i*12),cur)
    visit(root,np.eye(4))
    if not {'Hips','Head','LeftHand','RightHand'}<=result.keys(): raise ValueError('Missing bones')
    return result
