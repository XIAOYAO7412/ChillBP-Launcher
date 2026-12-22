"""BP Character Studio to ChillBP. Run with Blender 4.4 in background."""
import bpy,sys,json,re,struct,collections,tempfile,os
from pathlib import Path
from mathutils import Matrix,Vector
import numpy as np
output=Path(sys.argv[sys.argv.index('--')+1])
bind_pose=__import__('runpy').run_path(str(Path(__file__).with_name('skeleton.py')))['bind_pose']
R={n:Matrix(m) for n,m in bind_pose(sys.argv[sys.argv.index('--')+2]).items()}
def xyz(p):return Vector((-p.x,p.z,-p.y))
o=bpy.data.objects.get("Character")
pose=bpy.data.objects.get("Character Pose")
if not o or not pose or not o.find_armature():raise ValueError("Use BP Character Studio wardrobe .blend (Character + Character Pose).")
arm=o.find_armature()
def reset():
 pose.animation_data_clear()
 for b in pose.pose.bones:b.matrix_basis=Matrix.Identity(4)
 bpy.context.view_layer.update()
reset()
def evaluated():return o.evaluated_get(bpy.context.evaluated_depsgraph_get())
ob=evaluated()
mesh=ob.data
# The visible mesh uses bind_xxxx. Follow its constraints, not the order of bones.
def source(g):
 b=arm.pose.bones.get(g.name)
 if not b:return g.name
 return next((c.subtarget for c in b.constraints if getattr(c,'subtarget','')),g.name)
names=[source(g) for g in ob.vertex_groups]
S={}
for b in arm.pose.bones:
 for c in b.constraints:
  if getattr(c,'subtarget',''):S.setdefault(c.subtarget,xyz(arm.matrix_world@b.head))
def target(n):
 n=n.split('__')[0].replace('HLP_','').replace('CRT_','')
 if n.startswith(('L_','R_')):
  side='Left' if n[0]=='L' else 'Right'
  k=n[2:].split('_')[0]
  if re.match('^(Thumb|Index|Middle|Ring|Pinky)[123]$',k):return side+'Hand'+k
  t={'Clavicle':'Shoulder','CollarBone':'Shoulder','ShldrBlade':'Shoulder','Arm':'Arm','ForeArm':'ForeArm','Elbow':'ForeArm','Wrist':'Hand','Hand':'Hand','Thumb':'Hand','Middle':'Hand','Ring':'Hand','Pinky':'Hand','FingerBase':'Hand','UpLeg':'UpLeg','Leg':'Leg','Knee':'Leg','Foot':'Foot','Toe':'Foot','Sole':'Foot','Ankle':'Foot'}.get(k)
  if t:return side+t
  if k in ('Butt','Hip'):return 'Hips'
  if k=='Pectoral':return 'Spine2'
 if n.startswith(('Hip','Root','Rot')):return 'Hips'
 if n.startswith('Spine1'):return 'Spine'
 if n.startswith(('Chest','Rear','Spine2','Spine3')):return 'Spine2'
 if n.startswith('Neck'):return 'Neck'
 return 'Head'
targets=[target(n) for n in names]
def point(n):return R[n].translation
def segment(a,b,c,d):
 # Align each limb to the game's rest axes and preserve cross-sectional width.
 v=b-a;w=d-c;q=v.rotation_difference(w).to_matrix()
 scale=w.length/v.length
 M=q@(Matrix.Identity(3)+Matrix(tuple(tuple(x*y*(scale-1) for x in v.normalized()) for y in v.normalized())))
 return lambda p:c+M@(p-a)
F={}
for side,s in [('Left','L_'),('Right','R_')]:
 for k,child in [('Arm','ForeArm'),('ForeArm','Hand'),('UpLeg','Leg'),('Leg','Foot')]:
  F[side+k]=segment(S[s+k+'_J'],S[s+child+'_J'],point(side+k),point(side+child))
 F[side+'Hand']=segment(S[s+'Hand_J'],S[s+'Middle1_J'],point(side+'Hand'),point(side+'HandMiddle1'))
 for digit in ['Index','Middle','Thumb','Ring','Pinky']:
  for j in range(1,4):
   key=side+'Hand'+digit+str(j)
   a=S.get(s+digit+str(j)+'_J')
   if a is None:continue
   b=S.get(s+digit+str(j+1)+'_J')
   if b is None:b=a+(a-S[s+digit+str(j-1)+'_J'])*.92
   F[key]=segment(a,b,point(key),point(key[:-1]+str(j+1)))
def torso(p):
 y=np.interp(p.y,[S['Hip_J'].y,S['Spine1_J'].y,S['Spine2_J'].y,S['Neck_J'].y,S['Head_J'].y],[.896,1.048,1.216,1.394,1.4573])
 return Vector((p.x,y,p.z+.0071))
def fit(t,p):
 if t in F:return F[t](p)
 if t=='Head':return p-S['Head_J']+point('Head')
 if t.endswith('Foot'):return p+Vector((0,.017,.007))
 if t=='Hips':return p+Vector((0,0,.007))
 if t.endswith('Shoulder'):return p+Vector((0,.036,.019))
 return torso(p)
V=[];W=[]
for v in mesh.vertices:
 ws=collections.defaultdict(float)
 for g in v.groups:
  if g.weight>1e-6:ws[targets[g.group]]+=g.weight
 p=xyz(ob.matrix_world@v.co)
 if not ws:ws['Head' if p.y>1.38 else 'Hips']=1.
 if 'Spine2' in ws and p.y<1.21:
  a=ws['Spine2']*min(1,(1.21-p.y)/.13);ws['Spine2']-=a;ws['Spine1']+=a
 if 'Hips' in ws and p.y<.89 and p.z>-.065:
  a=ws['Hips']*min(1,(.89-p.y)/.125)*min(1,(p.z+.065)/.065)
  ws['Hips']-=a;ws['LeftUpLeg' if p.x<0 else 'RightUpLeg']+=a
 ws=sorted(ws.items(),key=lambda e:-e[1])[:4]
 total=sum(w for k,w in ws)
 W.append([(k,w/total) for k,w in ws])
 V.append(sum((fit(k,p)*w for k,w in W[-1]),Vector()))
bones=sorted(set(k for ws in W for k,w in ws))
indices={n:i for i,n in enumerate(bones)}
# Vertex splits only where UVs or surface normals differ.
mesh.calc_loop_triangles()
uv=mesh.uv_layers.active.data
norm=mesh.corner_normals
lookup={}; ids=[];records=[];sub=collections.defaultdict(list)
# BP native silhouette shells use an inward normal and a per-vertex width.
# Clothing and accessories encode their width in the material's corner data.
native=mesh.attributes['_BP_OUTLINE_RGB'].data
bodyline=mesh.attributes['_BP_BODY_OUTLINE_UV'].data
widthmod=o.modifiers.get('角色控制')
cloth=float(widthmod.get('Socket_7',.9)) if widthmod else .9
skin=float(widthmod.get('Socket_5',.9)) if widthmod else .9
shellmap={}; extra=collections.defaultdict(list)
# Average coincident corners of the headpiece across UV seams. Its body
# outline mask is near zero on the edge facing the fringe.
def weld(i):return tuple(round(c,5) for c in V[i])
# Use source names so that added accessory slots do not change eye or hair binding.
def find_slot(key):
 return next((j for j,m in enumerate(ob.material_slots) if m.material and key in m.material.name.lower() and 'outline' not in m.material.name.lower()),None)
coat_slot=find_slot('_bdu_mdn_')
hair_slot=find_slot('_har_')
eye_slots=[(find_slot('_eye_r_'),1),(find_slot('_eye_l_'),-1)]
if any(j is None for j,_ in eye_slots):raise ValueError("Expected separate BP left and right irises")
directions=collections.defaultdict(Vector)
for tri in mesh.loop_triangles:
 mat=ob.material_slots[tri.material_index].material
 if mat and '_hdt_' in mat.name.lower():
  for l in tri.loops:
   i=mesh.loops[l].vertex_index
   directions[weld(i)]+=xyz(tri.normal)
# Clothing UV seams and hard edges split vertices in the import. Use a single
# angle-weighted offset per sewn corner of the inverted hull, preserving the
# original shading normals and texture islands on the visible mesh.
sewnEdges=collections.defaultdict(list); frontIndex={}
coatNormals=collections.defaultdict(Vector)
coatWidth=collections.defaultdict(float)
coatAngles=collections.defaultdict(float)
for tri in mesh.loop_triangles:
 if tri.material_index!=coat_slot:continue
 f=tri.vertices
 for k,l in enumerate(tri.loops):
  i=f[k]; key=weld(i)
  sewnEdges[tuple(sorted((key,weld(f[k-1]))))].append((f[k-1],i))
  a=V[f[k-1]]-V[i];b=V[f[(k+1)%3]]-V[i]
  angle=a.angle(b,0.)
  if angle<=0:continue
  x,y,z=bodyline[l].vector
  coatNormals[key]+=a.cross(b).normalized()*angle
  coatWidth[key]+=x*(.63+.59*y)*angle
  coatAngles[key]+=angle
coatOffset={}
for key,axis in coatNormals.items():
 if axis.length<1e-5:continue
 scale=.00118 if abs(key[0])<.068 and 1.254<key[1]<1.425 else .00162
 coatOffset[key]=axis.normalized()*(coatWidth[key]*scale*cloth/coatAngles[key])


def push(i,pos,n,u):
 index=len(records);ids.append(i)
 weights=W[i]+[(bones[0],0)]*(4-len(W[i]))
 records.append(struct.pack('<8f4B4f',*pos,*n,*u,*(indices[k] for k,w in weights),*(w for k,w in weights)))
 return index
for tri in mesh.loop_triangles:
 j=tri.material_index
 mat=ob.material_slots[j].material
 if mat is None:continue
 label=mat.name.lower()
 for l in reversed(tri.loops):
  i=mesh.loops[l].vertex_index
  u=tuple(uv[l].uv); n=xyz(norm[l].vector).normalized()
  key=i,u,tuple(round(x,4) for x in n)
  if key not in lookup:
   pos=V[i].copy()
   if label.startswith('bp outline'):
    amount=native[i].vector.x
    pos-=xyz(mesh.vertices[i].normal).normalized()*(amount*(.00169 if '_har_' in label else .00134)*skin)
   lookup[key]=push(i,pos,n,u)
  sub[j].append(lookup[key])
  if j==coat_slot:frontIndex[i]=lookup[key]
 if 'outline' in label or '_eye' in label or '_fac_' in label or '_har_' in label or '_brw_' in label or '_mouth' in label or (j==6 and 'skin' in label):continue
 if '_hdt_' not in label and not any(bodyline[l].vector.x>.01 for l in tri.loops):continue
 kind='JewelOutline' if '_hde_ear_' in label else 'SkinOutline' if 'skin' in label else ('WingOutline' if '_hdt_' in label else 'FabricOutline')
 for l in tri.loops:
  i=mesh.loops[l].vertex_index
  key=(i,kind)
  if key not in shellmap:
   n=xyz(mesh.vertices[i].normal).normalized()
   x,y,z=bodyline[l].vector
   scale={'SkinOutline':.00112*skin,'FabricOutline':.00178*cloth,'WingOutline':.00255*cloth,'JewelOutline':.000245*cloth}[kind]
   width=x*(.63+.59*y)*scale
   if kind=='WingOutline':
    smooth=directions[weld(i)]
    if smooth.length>.001:n=smooth.normalized()
    width=max(.00100,min(.00136,width))
   delta=coatOffset.get(weld(i),n*width) if j==coat_slot else n*width
   shellmap[key]=push(i,V[i]+delta,-n,tuple(uv[l].uv))
  extra[kind].append(shellmap[key])

# Join the outline shell to the garment at the open rims.
for boundary in sewnEdges.values():
 if len(boundary)!=1:continue
 a,b=boundary[0]
 sa=shellmap.get((a,'FabricOutline'));sb=shellmap.get((b,'FabricOutline'))
 if sa is None or sb is None:continue
 va=frontIndex[a];vb=frontIndex[b]
 extra['FabricOutline'].extend([sb,sa,va, sb,va,vb, va,sa,sb, vb,va,sb])

# The BP hair uses UV1 for highlight islands and UV0 for the dye.
highlights=[]
glossmap={}
if hair_slot is not None and mesh.uv_layers.get('UVMap.001'):
 for tri in mesh.loop_triangles:
  if tri.material_index!=hair_slot:continue
  for l in reversed(tri.loops):
   i=mesh.loops[l].vertex_index
   u=tuple(mesh.uv_layers['UVMap.001'].data[l].uv)
   key=(i,u)
   if key not in glossmap:
    n=xyz(norm[l].vector).normalized()
    glossmap[key]=push(i,V[i]+n*.00009,n,u)
   highlights.append(glossmap[key])
def texture(m):
 if not m.node_tree or 'outline' in m.name.lower():return b''
 images=[n.image for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image]
 im=next((i for i in images if i.name.startswith('BP dye ')),None)
 if not im:im=next((i for i in images if '_D.' in i.name),None)
 if not im:return b''
 if im.packed_file and im.packed_file.data[:8]==b'\x89PNG\r\n\x1a\n':return im.packed_file.data
 with tempfile.TemporaryDirectory() as tmp:
  path=str(Path(tmp)/'color.png')
  tmpimage=bpy.data.images.new("ExportRGB",width=im.size[0],height=im.size[1],alpha=True,float_buffer=True)
  pix=np.empty(len(im.pixels),dtype=np.float32)
  im.pixels.foreach_get(pix);tmpimage.pixels.foreach_set(pix)
  tmpimage.filepath_raw=path;tmpimage.file_format='PNG';tmpimage.save()
  bpy.data.images.remove(tmpimage)
  return Path(path).read_bytes()
# Partition the daily jacket's sewn islands, never individual triangles by
# their centres. UV splits are welded only for finding connected components.
# Keep each original vertex, weight, UV and outline at exactly the same position.
trim=collections.defaultdict(list)
if coat_slot is not None and '_bdu_mdn_001_03' in ob.material_slots[coat_slot].material.name.lower():
 parent={}
 def root(key):
  parent.setdefault(key,key)
  while key!=parent[key]:
   parent[key]=parent[parent[key]]
   key=parent[key]
  return key
 triangles=np.asarray(sub[coat_slot]).reshape(-1,3).tolist()
 def coord(k):return weld(ids[k])
 for a,b,c in triangles:
  parent[root(coord(a))]=root(coord(c))
  parent[root(coord(b))]=root(coord(c))
 pieces=collections.defaultdict(list)
 for t in triangles:pieces[root(coord(t[0]))].extend(t)
 keep=[]
 for part in pieces.values():
  pos=np.array([coord(i) for i in part])
  low,high=pos.min(axis=0),pos.max(axis=0)
  reach=max(-low[0],high[0])
  if reach<.045 and low[1]>1.39 and high[1]<1.43 and high[2]<.055:
   trim['BP_Choker'].extend(part)
  elif reach<.068 and low[1]>1.26 and high[1]<1.415 and high[2]>.12:
   trim['BP_Pendant'].extend(part)
  else:keep.extend(part)
 assert sum(map(len,trim.values()))+len(keep)==len(sub[coat_slot])
 # Separate the ivory cotton and the brass fasteners by the original UV
 # islands. Use the colour in Blender's dye texture before lighting.
 coat=ob.material_slots[coat_slot].material
 dye=next(node.image for node in coat.node_tree.nodes if node.type=='TEX_IMAGE' and node.image and node.image.name.startswith("BP dye "))
 def sample(im):
  w,h=im.size
  a=np.empty(w*h*4,np.float32); im.pixels.foreach_get(a)
  return a.reshape(h,w,4)
 pix=sample(dye)
 tris=np.asarray(keep).reshape(-1,3)
 coords_uv=np.array([struct.unpack_from('<ff',record,24) for record in records])
 texcoords=coords_uv[tris].mean(axis=1)%1
 x,y=(texcoords*np.array(dye.size)).astype(int).T
 r,g,b=pix[y,x,:3].T
 cotton=(r>.79)&(g>.75)&(b>.64)
 brass=(r>.73)&(g>.51)&(b<.60)
 trim['BP_Cotton']=tris[cotton].ravel().tolist()
 trim['BP_Brass']=tris[brass].ravel().tolist()
 sub[coat_slot]=tris[~(cotton|brass)].ravel().tolist()
 assert sum(map(len,trim.values()))+len(sub[coat_slot])==len(triangles)*3
 # Packed visibility from the model. Red distinguishes occluded pieces,
 # green follows small creases. Store one byte per texel in UV0 order.
 di=next(node.image for node in coat.node_tree.nodes if node.type=='TEX_IMAGE' and node.image and '_DI.' in node.image.name)
 assert tuple(dye.size)==tuple(di.size)
 ao=sample(di)
 print("UV shading",np.round(pix.max(axis=(0,1)),3),np.round(ao.mean(axis=(0,1)),3))
 light=np.clip(ao[:,:,1],0,1)
 packed=np.rint(light*127).astype(np.uint8) | ((ao[:,:,0]>.5).astype(np.uint8)<<7)
 detail=b'BPA1'+struct.pack('<ii',*di.size)+packed.tobytes()
 del pix,ao,light,packed
 print('Separated trim',[(k,len(v)//3) for k,v in trim.items()])
materials=[]
for j,tris in sorted(sub.items()):
 if len(tris)<=3:continue
 m=ob.material_slots[j].material
 tex=texture(m)
 lash=next((n.image for n in (m.node_tree.nodes if m.node_tree else []) if n.type=='TEX_IMAGE' and n.image and n.image.name.startswith('BP lash coverage')),None)
 payload=lash.packed_file.data if lash and lash.packed_file else b''
 if j==coat_slot and trim:payload=detail
 materials.append((m.name,tex,payload,tris))
# Both trim submeshes share the jacket's atlas at runtime.
for kind,tris in trim.items():materials.append((kind,b'',b'',tris))
for kind,tris in extra.items():materials.append((kind,b'',b'',tris))
if highlights:
 image=next((node.image for node in ob.material_slots[hair_slot].material.node_tree.nodes if node.type=='TEX_IMAGE' and node.image and 'HI2' in node.image.name),None)
 if image:
  rgba=np.empty(len(image.pixels),dtype=np.float32);image.pixels.foreach_get(rgba)
  coverage=np.rint(rgba[::4]*255).astype(np.uint8)
  materials.append(('BP_HairGlint',b'',struct.pack('<ii',*image.size)+coverage.tobytes(),highlights))
def coords():
 v=evaluated().data.vertices; a=np.empty(len(v)*3,dtype=np.float32);v.foreach_get('co',a)
 return a.reshape(-1,3)
base=coords()
shapes=[]
for name,short in [('Blink','E_close_01'),('SmileEyes','E_close_02'),('AngryEyes','E_ang_01'),('SadEyes','E_sad_01'),('Open','M_open_01'),('Round','M_open_03'),('Smile','M_smile_03'),('Sad','M_ang_01'),('Happy','M_laugh_01'),('BrowsUp','B_up_01'),('BrowsDown','B_ang_01'),('BrowsSad','B_sad_01')]:
 act=bpy.data.actions.get('Face · '+short)
 if not act:continue
 reset();pose.animation_data_create().action=act
 bpy.context.scene.frame_set(1);bpy.context.view_layer.update()
 delta=(coords()-base)[ids][:,[0,2,1]]*np.array([-1,1,-1])
 mag=np.linalg.norm(delta,axis=1)
 mask=np.where((mag>1e-6)&(mag<.09)&(base[ids,2]>1.37))[0]
 print(name,len(mask),round(float(mag.max()),5))
 if len(mask):shapes.append((name,mask,delta[mask]))
# Keep pupils, iris and the two highlight islands on one surface per eye.
# Match the BP eye pivots in head space. These small arcs work alongside
# the eyelid shapes without moving the whites, eyelashes, or eyebrows.
from mathutils import Quaternion
for key,axis,angle in [('LookPosX','Y',.121),('LookNegX','Y',-.121),('LookUp','X',-.063),('LookDown','X',.071)]:
 sel=[]; offsets=[]
 for slot,side in eye_slots:
  eye=S['eye_R' if side==1 else 'eye_L']-S['Head_J']+point('Head')
  rot=Quaternion((0,1,0) if axis=='Y' else (1,0,0),angle)
  for k in sorted(set(sub[slot])):
   local=V[ids[k]]-eye
   offset=rot@local-local
   sel.append(k);offsets.append(tuple(offset))
 if len(sel)>0:shapes.append((key,sel,offsets))
 print('gaze',key,len(sel),np.round(np.mean(offsets,axis=0),5))

with output.open('wb') as f:
 def num(v):f.write(struct.pack('<i',v))
 def blob(b):num(len(b));f.write(b)
 def string(s):blob(s.encode('utf8'))
 f.write(b'CBP2');num(len(bones))
 for n in bones:
  string('Character_'+n)
  f.write(struct.pack('<16f',*(v for row in R[n].inverted() for v in row)))
 num(len(records));f.write(b''.join(records));num(len(materials))
 for n,t,mask,tris in materials:
  string(n);blob(t);blob(mask);num(len(tris));f.write(np.array(tris,dtype='<i4').tobytes())
 num(len(shapes))
 for n,mask,deltas in shapes:
  string(n);num(len(mask))
  for i,v in zip(mask,deltas):f.write(struct.pack('<i3f',i,*v))
print('CHILLBP OK',len(records),len(bones),len(materials),len(shapes),output.stat().st_size)

