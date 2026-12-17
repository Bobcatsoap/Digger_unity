"""Extract the authored CAT 320 07H machine into editable Unity mesh subassets.
Run with Blender 4.5 LTS in background on a COPY of the original .blend.
blender -b CAT_320_COPY.blend -P export_digger.py -- <Unity Assets/Resources/Cat320>
Coordinates remain metres; runtime is +Z forward, +Y up, +X right.
"""
import sys, os, bpy, json, gzip, struct, math, time
from pathlib import Path
from collections import defaultdict
from mathutils import Vector, Matrix
from mathutils.geometry import convex_hull_2d
import numpy as np

def main(out, bakefile=None, bake_groups=()):
 out.mkdir(parents=True,exist_ok=True)
 matsdir=out/'Decals'; matsdir.mkdir(exist_ok=True)
 bpy.context.scene.frame_set(1)
 bpy.context.view_layer.update()
 asset=next(c for c in bpy.context.scene.collection.children if c.name.startswith('CAT 320'))
 cols={c.name.strip():list(c.objects) for c in allcols(asset)}
 own={o:c for c,os in cols.items() for o in os}
 shaft=sorted((o for o in own if o.name.startswith('Pivot  /  ground shaft')),key=lambda x:x.name)
 assert len(shaft)==10
 pins=dict(zip(('A','C','B','S','T','F','J','K','D','E'),(o.matrix_world.translation.copy() for o in shaft)))
 A,B,C,D,E,F,J,K,S,T=[pins[k] for k in "ABCDEFJKST"]
 assert abs((B-A).length-5.7)<5e-5 and abs((D-B).length-2.9)<.001
 assert abs((K-J).length-.628)<5e-5 and abs((K-E).length-.599)<5e-5
 Z=Vector((0,0,0))
 pivot={p:Z for p in ('Base','Upper','Cab','Engine','Decals','Shoe')}
 pivot.update(Boom=A,Stick=B,Bucket=D,Rocker=J,Link=E)
 actuators=list(cols['A   •   Actuators'])
 flexobjs={};jacks=[]
 is_dynamic={}
 for i,(n,start,a,b,bparent,rparent,barrel,rad) in enumerate([
  ('LiftL',0,Vector((.867,.277,1.231)),C+Vector((0,.318,0)),'Upper','Boom',1.535,.041),
  ('LiftR',49,Vector((.867,-.359,1.231)),C-Vector((0,.318,0)),'Upper','Boom',1.535,.041),
  ('Crowd',98,S,T,'Boom','Stick',1.781,.045),
  ('Tool',132,F,K,'Stick','Rocker',1.423,.040)]):
  assert (actuators[start].matrix_world.translation-a).length<1e-5 and (actuators[start+4].matrix_world.translation-b).length<1e-5
  barr=n+'Barrel';rod=n+'Rod'
  pivot[barr]=a;pivot[rod]=b
  jacks.append(dict(label=n,barrel=barr,rod=rod,a=coord(a),b=coord(b),parentA=bparent,parentB=rparent,barrelLength=barrel,radius=rad))
  for t in range(34):
   is_dynamic[actuators[start+t]]=None if t==1 else rod if t in (2,4,10) else barr
  if i<2:
   for t in range(34,49):
    is_dynamic[actuators[start+t]]=barr if t<39 else rod if t<44 or t==48 else 'Upper'
 links=list(cols['C   •   B linkage'])
 for i,o in enumerate(links):
  is_dynamic[o]='Rocker' if i%8 in (0,6,7) else 'Link'
  if i>=16: is_dynamic[o]= 'Link' if i==16 else 'Stick' if i<=31 else 'Link'
 for c in list(cols):
  if 'Articulated shoes' not in c:continue
  for i,o in enumerate(cols[c]):
   is_dynamic[o]='Shoe' if i==0 and c.startswith('LH') else None
   if is_dynamic[o]=='Shoe':
    shoe=o
 for n in ['Auxiliary loop','Tool gland loop','Crowd  /  accumulator tails','Two-ply return   /   steering loop','Lift hoses','Boom heel service loop']:
  for objs in cols.values():
   for idx,o in enumerate(objs):
    if not oname(o).startswith(n):continue
    mat=o.data.materials[0]
    if 'nitrile' not in mat.name:continue
    v=np.empty(len(o.data.vertices)*3,dtype=np.float32)
    o.data.vertices.foreach_get('co',v)
    v=v.reshape(-1,18,3)
    centers=(v.mean(axis=1)@np.array(o.matrix_world.to_3x3()).T)+np.array(o.matrix_world.translation)
    parentA,parentB=('Boom','Stick') if not n.startswith(('Lift','Crowd','Tool','Boom heel')) else {'Lift hoses':('Upper','LiftLBarrel' if centers[-1][1]>-.041 else 'LiftRBarrel'),
      'Crowd  /  accumulator tails':('Boom','CrowdBarrel'),'Boom heel service loop':('Upper','Boom'),'Tool gland loop':('Boom','ToolBarrel')}[n]
    ss=list(np.linspace(0,len(centers)-1,min(28,len(centers))).round().astype('int32'))
    r=float(np.linalg.norm(v[0,0]-v[0].mean(axis=0)))
    dist=np.r_[0,np.cumsum(np.linalg.norm(np.diff(centers,axis=0),axis=1))]; w=dist/dist[-1]
    flexobjs[o]=dict(name=o.name,parentA=parentA,parentB=parentB,points=[point(centers[j]) for j in ss],weights=[round(float(w[j]),6) for j in ss],radius=round(r,6))
    is_dynamic[o]=None
    # The original tube is followed by two groups of end fittings. Preserve each
    # group's geometry, fixing it to the nearest hose endpoint's moving part.
    for fitting in objs[idx+1:idx+27]:
     if not oname(fitting).startswith(('SAE  /  collar','Crimp / swaged')): break
     p=np.array(fitting.matrix_world.translation)
     is_dynamic[fitting]=parentA if np.linalg.norm(p-centers[0])<np.linalg.norm(p-centers[-1]) else parentB
 if len(flexobjs)<10:raise AssertionError(len(flexobjs))
 marks=cols['06  |  Livery & technical markings']
 for n,o in enumerate(marks):
  is_dynamic[o]='Boom' if n in (9,12,15,18) else 'Stick' if n in (10,11,16,17) else 'Bucket' if n in (13,14,19,20) else 'Cab' if n in (2,22,23,24,25,26,27,28) else 'Upper'
 pilot=cols['E   •   Pilot circuit & position sensing']
 zone='Boom'
 for o in pilot:
  n=oname(o)
  if n.startswith(('Pipe bridge','Pivot lock   /   retainer')):zone='Boom'
  elif n.startswith(('Line carrier','Rotation sensor loom')):zone='Stick'
  elif n.startswith(('Bearing  /  keeper','Bearing / lube','Check valve')):
   near=min({'Boom':[B,C],'Stick':[J],'Link':[K],'Bucket':[D,E]},key=lambda g:min((center(o)-p).length for p in {'Boom':[B,C],'Stick':[J],'Link':[K],'Bucket':[D,E]}[g]))
   if o not in is_dynamic:is_dynamic[o]=near
   continue
  if o not in is_dynamic:is_dynamic[o]=zone
 for o in cols['stick']:
  if oname(o).startswith(('Zerk   /   hex','Nipple')):
   candidates={'Boom':[C,B],'Stick':[J], 'Link':[K], 'Bucket':[D]}
   is_dynamic[o]=min(candidates,key=lambda g:min((center(o)-p).length for p in candidates[g]))
 tags={'Engine bay','Grease   •   high load','Dirt   •   compressed fines','Paint  •  scuffs'}
 def classify(o,col):
  if o in is_dynamic:return is_dynamic[o]
  if col in tags or o.hide_render or 'Abrasion sleeve / spiral texture' in o.name or o.name.startswith(('Hose guide  /  cuff','Needle stitch','Stitched thread')):return None
  if o.name.startswith('Slew  /  bearing race') and o.matrix_world.translation.z>1.02:return 'Upper'
  if any(s in col for s in ('Main frame','Rollers & sprockets','X-frame','Field   •')):return 'Base'
  if '5.70 m reach boom' in col:return 'Boom'
  if 'R2.9B1 stick' in col:return 'Stick'
  if 'HD B 1200' in col:return 'Bucket'
  if any(s in col for s in ('Boom spine','Pilot circuit')):
   x,z=center(o)[0],center(o)[2]
   return 'Stick' if x>5.24 and z<3.98 and col.startswith('E') else 'Upper' if x<.38 else 'Boom'
  if col=='stick':return 'Boom' if o.name.startswith(('Aux  /  takeoff','Auxiliary flange')) else 'Stick'
  if any(s in col for s in ('ROPS frame','Operator monitor','Operator aids','Cab electronics','Seat & controls')):return 'Cab'
  return 'Upper'

 groups=defaultdict(lambda:defaultdict(list));counts=defaultdict(lambda:[0,0])
 info={}
 source_dg=bpy.context.evaluated_depsgraph_get()
 baker=None
 if bakefile:
  sys.path.insert(0,str(Path(__file__).resolve().parent))
  from WearAtlas import SurfacePrep
  baker=SurfacePrep(bakefile,bake_groups)
 wanted=[]
 bucket_hull_samples=[]
 for o,col in own.items():
  if o.type!='MESH' or len(o.data.polygons)==0:continue
  group=classify(o,col)
  if group is None:continue
  d=o.dimensions; length=max(d)
  if length < .029 and not any(x in o.name for x in ['Warning','Decal','Transfer']):continue
  if baker and baker.qualifies(o,group):baker.capture_high(o,group,source_dg)
  # Preserve bevels used on silhouettes; truncate stacked detail bevels. Geometry
  # is decimated individually so a narrow fitting can't lose to a large panel.
  for m in list(o.modifiers):
   if m.type=='BEVEL':
    m.segments=2 if length>.38 and m.width>.0017 else 1
    if m.width<.0009 and length<.31:o.modifiers.remove(m)
  if any(m.type=='BOOLEAN' for m in o.modifiers) and length>.5:pass
  n=len(o.data.vertices)
  ratio=(.17 if group=='Shoe' else .23 if 'fillet' in o.name else .44 if n>6500 else .61 if n>1800 else .72)
  if group=='Bucket' and length>1 and 'fillet' not in o.name:ratio=max(ratio,.72)
  if n>220 or group=='Shoe':
   if (length<.073 and n>150):ratio=min(.42,ratio)
   ratio=(.057 if group=='Shoe' else .09 if 'fillet' in o.name else .28 if length<.17 else .44 if length<.55 else .56 if n>1800 else .69)
   if 'Transfer' not in o.name and o.name!='Monobloc   •   contoured tail':
    m=o.modifiers.new('Runtime silhouette reduction','DECIMATE');m.ratio=ratio
  wanted.append((o,group))
 bpy.context.view_layer.update();DG=bpy.context.evaluated_depsgraph_get()
 atlas_uv=baker.bake_uvs(wanted,DG) if baker else {}
 DG=bpy.context.evaluated_depsgraph_get()
 for o,group in wanted:
  counts[group][0]+=1
  ob=o.evaluated_get(DG);me=ob.to_mesh(preserve_all_data_layers=False,depsgraph=DG)
  if not me or not me.polygons:
   ob.to_mesh_clear();continue
  me.calc_loop_triangles()
  ntri=len(me.loop_triangles)
  counts[group][1]+=ntri
  w=ob.matrix_world.copy()
  # Mesh pivot is the corresponding rest joint; the shoe is shared 98 times.
  if group=='Shoe':w=Matrix.Identity(4)
  else:w.translation-=pivot[group]
  v=np.empty(len(me.vertices)*3,dtype=np.float32);me.vertices.foreach_get('co',v)
  p=v.reshape(-1,3)@np.array(w.to_3x3()).T+np.array(w.translation)
  lp=np.empty(len(me.loops),dtype=np.int32);me.loops.foreach_get('vertex_index',lp)
  nm=np.empty(len(lp)*3,dtype=np.float32);me.corner_normals.foreach_get('vector',nm)
  nm=nm.reshape(-1,3)@np.linalg.inv(np.array(w.to_3x3()))
  nm/=np.maximum(1e-8,np.linalg.norm(nm,axis=1))[:,None]
  uv=np.zeros((len(lp),2),dtype=np.float32)
  if me.uv_layers and me.uv_layers.active:me.uv_layers.active.data.foreach_get('uv',uv.ravel())
  ts=np.empty(ntri*3,dtype=np.int32);me.loop_triangles.foreach_get('loops',ts);ts=ts.reshape(-1,3)
  shoe_no=None
  if group=='Shoe' and o.name in atlas_uv:
   from ShoeNormals import support_faces
   shoe_no=support_faces(p,lp[ts],nm[ts])
  ts=ts[:,[0,2,1]]
  idx=np.empty(ntri,dtype=np.int32);me.loop_triangles.foreach_get('material_index',idx)
  for i in set(idx):
   ma=me.materials[int(i)] if i<len(me.materials) else None
   matname,c,r,met,finish=appearance(ma,matsdir,info)
   orig=matname
   atlas=atlas_uv.get(o.name) if orig=='machine' else None
   if atlas is not None:
    assert len(atlas)==ntri,(o.name,len(atlas),ntri)
    matname='baked_'+group.lower()
   key=(group,matname)
   ll=ts[idx==i].ravel()
   dat=np.empty((len(ll),11),dtype='<f4')
   dat[:,:3]=p[lp[ll]][:,[1,2,0]]*[-1,1,1]
   nout=shoe_no[idx==i][:,[0,2,1]].reshape(-1,3) if shoe_no is not None else nm[ll]
   dat[:,3:6]=nout[:,[1,2,0]]*[-1,1,1]
   dat[:,6:8]=(atlas[idx==i][:,[0,2,1]].reshape(-1,2) if atlas is not None else (uv[ll] if matname.startswith('decal_') else 0.))
   dat[:,8]=r;dat[:,9]=met
   rgba=np.tile((*c,finish),(len(ll),1)).astype('uint8')
   dat[:,10]=rgba.view('<f4').ravel()
   groups[group][matname].append(dat)
   if group=='Bucket' and orig=='machine':bucket_hull_samples.append(dat)
  ob.to_mesh_clear()

 print('Groups',dict(counts),flush=True)
 with gzip.open(out/'Machine.dcat','wb',compresslevel=5) as f:
  f.write(b'DCAT320\0');f.write(struct.pack('<Ii',1,len(groups)))
  totals={}
  for g in sorted(groups):
   mr=groups[g];write_string(f,g);f.write(struct.pack('<I',len(mr)))
   for m in sorted(mr):
    a=np.concatenate(mr[m],axis=0)
    a[:,:10]=a[:,:10].round(5)
    xyz=a[:,:3].reshape(-1,3,3)
    face=np.cross(xyz[:,1]-xyz[:,0],xyz[:,2]-xyz[:,0])
    length=np.linalg.norm(face,axis=1)
    viable=length>1.e-10
    validNormals=np.repeat(face[viable]/length[viable,None],3,axis=0)
    a=a[np.repeat(viable,3)]
    bad=np.linalg.norm(a[:,3:6],axis=1)<.98
    a[bad,3:6]=validNormals[bad]
    weights=a.view('<u4').reshape(a.shape)
    verts,ind=np.unique(weights,axis=0,return_inverse=True)
    tri=ind.astype('<u4')
    valid=(tri[::3]!=tri[1::3])&(tri[1::3]!=tri[2::3])&(tri[2::3]!=tri[::3])
    tri=tri.reshape(-1,3)[valid].ravel().copy()
    assert len(tri)>0 and len(verts)<2_000_000
    write_string(f,m);f.write(struct.pack('<II',len(verts),len(tri)))
    f.write(verts.tobytes());f.write(tri.tobytes())
    totals[g]=totals.get(g,0)+len(tri)//3
 track,phases=path_track(cols)
 bcoords=np.concatenate(bucket_hull_samples,axis=0)[:,:3]+np.asarray(coord(D))
 yz=[Vector((float(p[2]),float(p[1]))) for p in bcoords[::3]]
 hull=[point((yz[i].x,-.041,yz[i].y)) for i in convex_hull_2d(yz)]
 conf=dict(model='CAT 320 Next Gen / 07H reach',units='m',**{k:coord(v) for k,v in pins.items()},
      pivots=[dict(name=k,point=coord(v)) for k,v in pivot.items()], cylinders=jacks,track=track,phases=phases,
      gauge=2.38,shoeCount=49,eye=coord((.289,.887,2.374)),hull=hull,
      hoses=list(flexobjs.values()),triangleCountUnique=sum(totals.values()),trianglesMoving=sum(totals.values())+97*totals['Shoe'])
 (out/'Rig.json').write_text(json.dumps(conf,separators=(',',':'),ensure_ascii=False))
 (out.parent.parent.parent/'Docs'/'Geometry.json').write_text(json.dumps(dict(triangles=totals,unique=conf['triangleCountUnique'],drawn=conf['trianglesMoving'],materials=info,source=str('CAT_320_Next_Gen.blend')),indent=2,ensure_ascii=False))
 ground=bpy.data.images.get('sandy_gravel_diff_2k.jpg')
 if ground and ground.packed_file:(out/'QuarryGravel.jpg').write_bytes(ground.packed_file.data)
 if baker:baker.finish(out/'PBR')
 print('COMPLETE',totals,conf['triangleCountUnique'],conf['trianglesMoving'],len(flexobjs),(out/'Machine.dcat').stat().st_size,flush=True)

def point(p):return dict(zip('xyz',coord(p)))
def coord(p):return [round(-float(p[1]),7),round(float(p[2]),7),round(float(p[0]),7)]
def center(o):return sum((o.matrix_world@Vector(v) for v in o.bound_box),Vector())/8
def oname(o):return o.name.rsplit('.',1)[0]
def write_string(f,s):
 b=s.encode('ascii');f.write(struct.pack('<H',len(b)));f.write(b)
def allcols(c):
 yield c
 for x in c.children:yield from allcols(x)
def appearance(m,out,stats):
 if m is None:return ('machine',(80,77,70),.5,.23,48)
 name=m.name
 if 'graphic'==m.get('finish','') and m.use_nodes:
  pic=next((n.image for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and n.image.packed_file),None)
  if pic:
   key=pic.name.split('.')[0]
   if key not in stats:
    p=out/(key+'.png');p.write_bytes(pic.packed_file.data)
    stats[key]='packed authored transfer'
   return 'decal_'+key,(255,255,255),.49,.08,0
 if m.use_nodes:
  a=m.node_tree.nodes.get('Principled BSDF')
  r=a.inputs['Roughness'].default_value if a else .4
  met=a.inputs['Metallic'].default_value if a else .3
 else:r=.5;met=.3
 k=m.get('tone','7B756A')
 if not isinstance(k,str) or len(k)!=6:k='7B756A'
 c=tuple(int(k[i:i+2],16) for i in (0,2,4))
 mode='glass' if '49  /' in name or m.get('finish')=='glass' else 'machine'
 f=m.get('finish')
 wear=0 if f in ('chrome','glass','fabric') or 'vision' in name else 209 if f in ('shoe','track','rust','tool','liner','mud','oxide') else 102 if f in ('paint','body','pipe','sill','weld') else 75
 if f=='chrome': r=.17;met=.88
 else:met=min(.69,met*.83)
 stats[name]={'type':mode,'metallic':met,'roughness':r,'sRGB':k}
 return mode,c,r,met,wear

def path_track(c):
 a=1.825;z=.4;r=.32366429138183594
 def steps(x,y,n): return np.linspace(x,y,n+1)
 p=[(-a,z-r),(a,z-r)]
 p.extend([(a+r*math.sin(t),z-r*math.cos(t)) for t in steps(0,math.pi,150)[1:]])
 for u,v,z1,z2,sag in [(a,.525,0,.061,.025),(.525,-.525,.061,.061,.022),(-.525,-a,.061,0,.027)]:
  p.extend([(u*(1-t)+v*t,z+r+z1*(1-t)+z2*t-4*t*(1-t)*sag) for t in steps(0,1,130)[1:]])
 p.extend([(-a-r*math.sin(t),z+r*math.cos(t)) for t in steps(0,math.pi,150)[1:]])
 p=np.array(p)
 seg=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]
 tr=np.column_stack((np.interp(np.linspace(0,seg[-1],521),seg,p[:,0]),np.interp(np.linspace(0,seg[-1],521),seg,p[:,1])))
 o=next(l for k,l in c.items() if k.startswith('LH') and 'Articulated shoes' in k)
 last=-.1;phases=[]
 for t in o:
  loc=t.matrix_world.translation
  ds=np.linalg.norm(tr-np.array((loc.x,loc.z)),axis=1)
  # The shoe transform is centre of chord; locate closest segment and preserve
  # its exact phase. Sub-millimetre under static straight run.
  k=int(ds.argmin());between=min(k,519)
  if k>0 and ds[k-1]<ds[k+1 if k<520 else k-1]:between=k-1
  x=tr[between];v=tr[between+1]-x
  frac=float(np.clip(np.dot(v,np.array((loc.x,loc.z))-x)/np.dot(v,v),0,1))
  s=(between+frac)*seg[-1]/520
  assert s>last
  last=s;phases.append(round(float(s),7))
 return [dict(distance=round(i*float(seg[-1])/520,7),forward=round(float(v[0]),7),height=round(float(v[1]),7)) for i,v in enumerate(tr)],phases
if __name__=='__main__':
 argv=sys.argv[sys.argv.index('--')+1:]
 if len(argv) not in (1,2,3):raise SystemExit('Provide Cat320 output path, optional bake-scene output .blend, optional CSV group names')
 main(Path(argv[0]).resolve(),Path(argv[1]).resolve() if len(argv)>1 else None,argv[2].split(',') if len(argv)>2 else ('Upper','Boom','Bucket','Stick','Base'))
