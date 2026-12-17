"""Bake real procedural finish maps from the work-only PbrBakeScene.blend.

blender -b PbrBakeScene.blend -t 3 -P bake_surface.py -- Upper .../Cat320/PBR
Color is unlit source albedo; RGB Surface is metal/roughness/self-AO, not ORM.
Normal uses tangent-space selected-to-active projection from the original evaluated
part to the preview's matching reduced mesh. All other machine assemblies are hidden.
"""
import bpy,sys,time,json,os
from pathlib import Path
import numpy as np

def setup(s):
 s.render.engine='CYCLES';s.cycles.device='CPU'
 s.cycles.use_denoising=False
 s.cycles.max_bounces=1
 s.cycles.diffuse_bounces=0
 s.cycles.glossy_bounces=0
 s.render.bake.use_clear=True
 s.render.bake.margin_type='EXTEND'
 s.render.bake.target='IMAGE_TEXTURES'
 s.view_settings.view_transform='Standard'

def linkspec(tree,pin):
 return pin.links[0].from_socket if pin.is_linked else None

def assign(tree,shader,from_name,to,default=None):
 pin=shader.inputs[from_name]
 linked=linkspec(tree,pin)
 if linked is not None:tree.links.new(linked,to)
 elif default is not None:to.default_value=default
 else:to.default_value=pin.default_value

def material_stage(mat,image,part):
 nt=mat.node_tree;nodes=nt.nodes;con=nt.links
 for old in nodes:old.select=False
 no=nodes.new('ShaderNodeTexImage');no.image=image;no.name='DG Bake destination';no.select=True
 nodes.active=no
 out=next(n for n in nodes if n.type=='OUTPUT_MATERIAL' and n.is_active_output)
 shader=next((n for n in nodes if n.type=='BSDF_PRINCIPLED'),None)
 if not shader:raise ValueError('No Principled inputs: '+mat.name)
 original=linkspec(nt,out.inputs['Surface'])
 created=[no]
 if part!='normal':
  e=nodes.new('ShaderNodeEmission');created.append(e)
  if part=='color':
   assign(nt,shader,'Base Color',e.inputs['Color'])
  else:
   combine=nodes.new('ShaderNodeCombineColor');combine.mode='RGB';created.append(combine)
   assign(nt,shader,'Metallic',combine.inputs['Red'])
   assign(nt,shader,'Roughness',combine.inputs['Green'])
   ao=nodes.new('ShaderNodeAmbientOcclusion');created.append(ao)
   ao.samples=12;ao.inside=False;ao.only_local=True
   ao.inputs['Distance'].default_value=.148
   con.new(ao.outputs['AO'],combine.inputs['Blue'])
   con.new(combine.outputs[0],e.inputs['Color'])
  con.new(e.outputs[0],out.inputs['Surface'])
 return nt,created,out,original

def restore(rows):
 for tree,created,out,original in rows:
  for n in created:tree.nodes.remove(n)
  if original is not None and not out.inputs['Surface'].is_linked:
   tree.links.new(original,out.inputs['Surface'])

def go(group,out,max_res=None):
 out.mkdir(exist_ok=True,parents=True)
 s=bpy.context.scene
 target=s.objects['RT_Bake_'+group]
 high=s.objects['Original_Detail_'+group]
 n=min(int(target['resolution']),max_res or 32768)
 key=group.lower()
 setup(s)
 report=[]
 for channel in ['color','surface','normal']:
  start=time.monotonic()
  image=bpy.data.images.new('Atlas '+key+' '+channel,width=n,height=n,alpha=False,float_buffer=False)
  image.colorspace_settings.name='sRGB' if channel=='color' else 'Non-Color'
  image.generated_color=(0.0,0.0,0.0,1.0)
  s.cycles.samples=6 if channel=='surface' else 3
  for o in s.objects:
   o.hide_set(False)
   o.hide_render=o not in ([target,high] if channel=='normal' else [target])
   o.select_set(False)
  target.select_set(True)
  bpy.context.view_layer.objects.active=target
  if channel=='normal':high.select_set(True)
  # Mutate only the material graphs in this temporary .blend process; outputs are restored.
  rows=[material_stage(m,image,channel) for m in target.data.materials if m]
  bpy.context.view_layer.update()
  print('BAKING',key,channel,n,'source materials',len(rows),flush=True)
  opts=dict(type='NORMAL' if channel=='normal' else 'EMIT',margin=max(6,n//224),
    margin_type='EXTEND',use_clear=True,use_selected_to_active=channel=='normal',target='IMAGE_TEXTURES')
  if channel=='normal':
   # Cast across the original counterpart: enough reach for reduced bevels without selecting an unrelated joint.
   opts.update(normal_space='TANGENT',cage_extrusion=.011,max_ray_distance=.044,use_cage=False)
  bpy.ops.object.bake(**opts)
  f=out/(key+'_'+channel+'.png')
  image.file_format='PNG';image.filepath_raw=str(f)
  image.save()
  # Baking flips no UV axes; native Blender PNG save does the colour-space conversion.
  p=np.empty(n*n*4,dtype=np.float32);image.pixels.foreach_get(p)
  npix=p.reshape(n,n,4);ink=np.max(npix[:,:,:3],axis=2)>0.013
  span=[float(np.std(npix[:,:,i][ink])) for i in range(3)]
  assert f.stat().st_size>9000 and float(ink.mean())>.19 and all(np.isfinite(span)),(key,channel,ink.mean(),f.stat().st_size)
  stat=dict(channel=channel,bytes=f.stat().st_size,encoding=image.colorspace_settings.name,filled=round(float(ink.mean()),4),
            rgb_stdev=[round(x,5) for x in span],mean=[round(float(np.mean(npix[:,:,k][ink])),5) for k in range(3)],
            dimension=n,seconds=round(time.monotonic()-start,2))
  report.append(stat)
  print('MAP DONE',key,stat,flush=True)
  restore(rows)
  bpy.data.images.remove(image)
 (out/(key+'_bake_report.json')).write_text(json.dumps(dict(group=group,report=report,mode='Baked Cycles source albedo, self-AO/material properties and original evaluated mesh tangent normals'),indent=2)+'\n')
 print('ATLAS COMPLETE',group,flush=True)

if __name__=='__main__':
 arg=sys.argv[sys.argv.index('--')+1:]
 go(arg[0],Path(arg[1]).resolve(),int(arg[2]) if len(arg)>2 else None)
