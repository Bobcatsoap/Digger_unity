"""Prepare component-local Cycles baking UVs from the original procedural machine.

This module belongs to export_digger.py. Invoke that exporter on a copy of the source;
the bake scene it writes is disposable and is never the original model.
"""
from pathlib import Path
from ShoeNormals import support_faces
import json, math
import numpy as np
import bpy

SIZES={'Upper':2048,'Boom':2048,'Bucket':2048,'Stick':1024,'Base':1024,'Shoe':1024}
SHELL_SCOPE={
 'Upper':('swing frame','formed skirt','monobloc','c4.4','upper swage','service panel','filter module','mid / infill','service swage','cab intake cowl','hood / stiffening header','engine access','access door','right bank','access / polymer','toolbox','boom foot'),
 'Boom':('boom • welded box','upper flange','lower flange','boom fork','bushing backing','web doubler','stick cylinder / saddle'),
 'Stick':('stick • r2.9','stick • front flange','stick • back flange','crowd rod clevis','bucket cylinder clevis','stick nose'),
 'Bucket':('rolled back','through-hardened','top box-section','lug / b hitch','side shell','cast sidebar','g.e.t.','replaceable cutter','wear plate','heel runner','point / general duty','adapter / weld-on'),
 'Base':('roller frame','access fascia','shoulder seat','inspection • reliefs','recoil shield','drive carrier / outer web','planetary drive','final drive / cover','x-frame'),
}
POLICY={
 'Upper':(.30,('01','03','04','05','18','21','26')),
 'Boom':(.205,('01','02','04','19')),
 'Stick':(.18,('01','02','04','19')),
 'Bucket':(.108,('30','31','32','33')),
 'Base':(.43,('10','14','18')),
}

def scan(o, dg, shoe_flat=False):
 """Read a live evaluated object without changing the original object or its numbering."""
 e=o.evaluated_get(dg)
 m=e.to_mesh(preserve_all_data_layers=False,depsgraph=dg)
 if m is None or not m.polygons:
  e.to_mesh_clear()
  raise ValueError('Empty bake component '+o.name)
 m.calc_loop_triangles()
 pos=np.empty((len(m.vertices),3),dtype=np.float32);m.vertices.foreach_get('co',pos.ravel())
 a=np.array(e.matrix_world.to_3x3())
 loc=pos.copy()
 pos=(pos@a.T+np.array(e.matrix_world.translation)).astype(np.float32)
 ix=np.empty((len(m.loop_triangles),3),dtype=np.int32)
 m.loop_triangles.foreach_get('loops',ix.ravel())
 vi=np.empty(len(m.loops),dtype=np.int32);m.loops.foreach_get('vertex_index',vi)
 share=vi[ix]
 nm=np.empty((len(m.loops),3),dtype=np.float32);m.corner_normals.foreach_get('vector',nm.ravel())
 nm=nm[ix]
 if shoe_flat:nm=support_faces(loc,share,nm)
 nm=(nm@np.linalg.inv(a)).reshape(-1,3).astype(np.float32)
 nm/=np.maximum(1.e-8,np.linalg.norm(nm,axis=1))[:,None]
 mi=np.empty(len(ix),dtype=np.int32);m.loop_triangles.foreach_get('material_index',mi)
 x=pos[share];plane=np.cross(x[:,1]-x[:,0],x[:,2]-x[:,0]);area=np.linalg.norm(plane,axis=1)
 good=area>1.e-10
 flat_norm=np.repeat(plane/np.maximum(area,1.e-10)[:,None],3,axis=0)
 nm=np.where((np.linalg.norm(nm,axis=1)<.96)[:,None],flat_norm,nm)
 mats=list(m.materials)
 names=[q.name if q else '' for q in mats]
 e.to_mesh_clear()
 return dict(name=o.name, pos=pos, faces=share, normal=nm, materials=names, ids=mi, good=good, area=area)

def merge(name, seq, caller_scene):
 mesh=bpy.data.meshes.new(name)
 pos=[];faces=[];norm=[];mats=[];ids=[];index=0;mapping=[]
 for d in seq:
  good=d['good']
  n=int(good.sum())
  if n==0:continue
  pos.append(d['pos']);faces.append(d['faces'][good]+index);index+=len(d['pos'])
  norm.append(d['normal'].reshape(-1,3,3)[good].reshape(-1,3))
  local=np.array([mat_index(k,mats) for k in d['materials']],dtype=np.int32)
  ids.append(local[d['ids'][good]])
  mapping.append((d,n))
 v=np.concatenate(pos).astype(np.float32)
 f=np.concatenate(faces).astype(np.int32)
 mesh.from_pydata(v.tolist(),[],f.tolist(),shade_flat=False)
 mesh.polygons.foreach_set('material_index',np.concatenate(ids))
 for n in mats:mesh.materials.append(bpy.data.materials[n])
 mesh.update()
 mesh.normals_split_custom_set(np.concatenate(norm).tolist())
 obj=bpy.data.objects.new(name,mesh)
 caller_scene.collection.objects.link(obj)
 return obj,mapping

def mat_index(k,mats):
 if not k:raise ValueError('Baking selection includes missing base material')
 if k not in mats:mats.append(k)
 return mats.index(k)

class SurfacePrep:
 def __init__(self,filepath,groups):
  self.path=Path(filepath)
  self.groups=[x for x in SIZES if x in groups]
  if not self.groups:raise ValueError('No valid atlas groups requested')
  self.high={};self.uv={};self.objects=[]
  self.report={}
 def qualifies(self,o,g):
  if g not in self.groups:return False
  if g=='Shoe':return True
  cutoff,prefix=POLICY[g]
  name=' '.join(o.name.lower().split())
  if not name.startswith(SHELL_SCOPE[g]):return False
  mats=o.data.materials
  return max(o.dimensions)>=cutoff and len(mats)>0 and all(m and m.name[:2] in prefix for m in mats) and not o.hide_render
 def capture_high(self,o,g,dg):
  self.high.setdefault(g,[]).append(scan(o,dg))
 def bake_uvs(self,wanted,dg):
  scene=bpy.context.scene
  low={g:[] for g in self.groups}
  highs={d['name'] for arr in self.high.values() for d in arr}
  for o,g in wanted:
   if o.name in highs:low[g].append(scan(o,dg,shoe_flat=g=='Shoe'))
  for ob in list(bpy.context.selected_objects):ob.select_set(False)
  for g in self.groups:
   after=low[g]
   before=self.high[g]
   assert len(after)==len(before)>0, g
   n=SIZES[g]
   tgt,mapping=merge('RT_Bake_'+g,after,scene)
   hi,_=merge('Original_Detail_'+g,before,scene)
   tgt['atlas']=g; tgt['resolution']=n
   hi['atlas']=g
   self.objects.extend((tgt,hi))
   uv=tgt.data.uv_layers.new(name='Wear atlas')
   tgt.select_set(True)
   bpy.context.view_layer.objects.active=tgt
   bpy.ops.object.mode_set(mode='EDIT')
   bpy.ops.mesh.select_mode(type='FACE')
   bpy.ops.mesh.select_all(action='SELECT')
   bpy.ops.uv.smart_project(angle_limit=math.radians(66),margin_method='FRACTION',island_margin=4/n,area_weight=.15,correct_aspect=True,scale_to_bounds=True)
   bpy.ops.uv.pack_islands(shape_method='CONCAVE',rotate=True,margin_method='FRACTION',margin=5/n)
   bpy.ops.object.mode_set(mode='OBJECT')
   tgt.select_set(False)
   data=np.empty((len(tgt.data.loops),2),np.float32)
   tgt.data.uv_layers.active.data.foreach_get('uv',data.ravel())
   assert np.isfinite(data).all() and np.min(data)>=-0.0001 and np.max(data)<=1.0001,(g,data.min(),data.max())
   tris=data.reshape(-1,3,2)
   ix=0
   for a,ni in mapping:
    uv=np.zeros((len(a['faces']),3,2),dtype=np.float32);uv[a['good']]=tris[ix:ix+ni]
    self.uv[a['name']]=uv
    ix+=ni
   assert ix==len(data)//3
   edge1=tris[:,1]-tris[:,0];edge2=tris[:,2]-tris[:,0]
   uva=np.abs(edge1[:,0]*edge2[:,1]-edge1[:,1]*edge2[:,0])*.5
   coating=np.sum(uva)
   v=[x['name'] for x in after]
   # Record usable area and the exact material/triangle provenance; separate islands are checked visually.
   self.report[g]=dict(resolution=n,parts=v,part_count=len(v),original_triangles=len(hi.data.polygons),realtime_triangles=len(tgt.data.polygons),
                       uv_area=round(float(coating),4),uv_degenerate=int((uva<=1.e-10).sum()),channels={'Color':'sRGB','Normal':'Tangent, linear data','Surface':'R Metallic, G Roughness, B Self AO'},
                       source_materials=sorted({m for x in after for m in x['materials']}))
   print('ATLAS UV',g,n,len(v),'parts',len(hi.data.polygons),'high',len(tgt.data.polygons),'low',round(float(coating),3),'uv chart area',flush=True)
  return self.uv
 def finish(self,pbr_dir):
  pbr_dir=Path(pbr_dir)
  pbr_dir.mkdir(parents=True,exist_ok=True)
  (pbr_dir/'BakeProvenance.json').write_text(json.dumps(dict(source='CAT_320_Next_Gen.blend',mode='Cycles source procedural material and targeted high-to-low',atlases=self.report),
     indent=2,ensure_ascii=False)+'\n')
  im=bpy.data.images.get('quarry_02_4k.hdr')
  if im and im.packed_file:
   self.path.parent.mkdir(parents=True,exist_ok=True)
   (self.path.parent/'quarry_02_source.hdr').write_bytes(im.packed_file.data)
  # Mark original objects invisible in the distinct bake scene. Keep the original node graphs
  # and packed image data accessible, but move only generated targets into the bake scene.
  sc=bpy.data.scenes.new('Digger PC Atlas Baking')
  for o in self.objects:
   for c in list(o.users_collection):c.objects.unlink(o)
   sc.collection.objects.link(o)
  sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=8
  sc.cycles.use_denoising=False
  sc.render.threads_mode='FIXED';sc.render.threads=3
  sc.view_settings.view_transform='Standard'
  if bpy.context.window:bpy.context.window.scene=sc
  self.path.parent.mkdir(parents=True,exist_ok=True)
  bpy.ops.wm.save_as_mainfile(filepath=str(self.path),compress=True)
  print('GENERATED BAKE TARGET COPY',self.path.name,flush=True)
