import bpy,sys,json
from pathlib import Path
def inp(n):
 d={}
 for v in n.inputs:
  if v.is_linked:
   d[v.name]=[(link.from_node.name, link.from_socket.name) for link in v.links]
  elif hasattr(v,'default_value'):
   a=v.default_value
   try:a=list(a)
   except TypeError:pass
   if type(a) in [str,float,int,bool] or isinstance(a,list):d[v.name]=a
 return d
def tree(nt):
 p=[]
 if not nt:return p
 for n in nt.nodes:
  row={'node':n.name,'type':n.type,'inputs':inp(n)}
  if hasattr(n,'image') and n.image: row['image']=[n.image.name,list(n.image.size),n.image.colorspace_settings.name,bool(n.image.packed_file)]
  p.append(row)
 return p
r={}
for s in bpy.data.scenes:
 ls=[]
 for o in s.objects:
  if o.type!='LIGHT' or o.hide_render:continue
  d=o.data; ls.append(dict(name=o.name,type=d.type,energy=d.energy,angle=d.angle if d.type=='SUN' else 0,color=list(d.color),location=list(o.location),rotation=list(o.rotation_euler)))
 r[s.name]={'world':s.world.name if s.world else None,'tree':tree(s.world.node_tree) if s.world and s.world.use_nodes else [],'view_transform':s.view_settings.view_transform,'look':s.view_settings.look,'exposure':s.view_settings.exposure,'camera':s.camera.name if s.camera else None,'lighting':ls}
Path(sys.argv[sys.argv.index('--')+1]).write_text(json.dumps(r,indent=2,ensure_ascii=False)+'\n')
for s,v in r.items():
 print('VISUAL SOURCE',s,v['world'],v['view_transform'],v['look'],v['exposure'],v['camera'],[(x['name'],x['type'],x['energy'],x['rotation']) for x in v['lighting']])
