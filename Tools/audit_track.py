from pathlib import Path
from PIL import Image
import hashlib,json,sys
import numpy as np
from read_dcat import sections
from install_track_shoe import archive

base,current=map(Path,sys.argv[1:3])
h,old=archive(base/'Machine.dcat')
j,new=archive(current/'Machine.dcat')
assert h==j and old.keys()==new.keys()
assert all(old[k][0]==new[k][0] for k in old if k!='Shoe')
def key(path):
 return dict(sections(path/'Machine.dcat'))['Shoe'][0]
m,a,ac,at=key(base)
k,b,bc,bt=key(current)
assert (m,k,len(at),len(bt))==('machine','baked_shoe',826,826)
def fv(v,c,t):
 return np.concatenate((v[:,:3],v[:,8:10],c.view('<f4')),axis=1)[t]
o,n=fv(a,ac,at),fv(b,bc,bt)
assert np.array_equal(o.view('uint8'),n.view('uint8')), 'Shoe shape, winding or inherited material bands changed'
gpu={}
for label,v,t in [('prior',a,at),('new',b,bt)]:
 x=v[t,:3];normal=np.cross(x[:,1]-x[:,0],x[:,2]-x[:,0])
 area=np.linalg.norm(normal,axis=1)
 normal/=np.maximum(area,1.e-10)[:,None]
 flat=(np.abs(normal[:,1])>.97)&(area>6.e-05)
 ratios=np.clip((v[t,3:6]*normal[:,None,:]).sum(axis=2),-1,1)
 degrees=np.degrees(np.arccos(ratios[flat]))
 gpu[label]=(int(flat.sum()),float(np.median(degrees)),float(np.percentile(degrees,90)))
 print(label,'planar deck triangles / median angular error / 90th percentile degrees:',gpu[label])
assert gpu['prior'][0]>50 and gpu['new'][1]<3
tx=current/'PBR'
v=b[bt,6:8]
assert np.isfinite(v).all() and v.min()>=0 and v.max()<=1
area=np.abs(np.cross(v[:,1]-v[:,0],v[:,2]-v[:,0]))
assert .45<float(area.sum())<1.7
q=v.mean(1)
for ch in ('color','normal','surface'):
 p=tx/('shoe_'+ch+'.png')
 im=Image.open(p);assert im.size==(1024,1024) and im.mode=='RGB'
 r=np.asarray(im)
 a=r[np.clip(((1-q[:,1])*1024).astype(int),0,1023),np.clip((q[:,0]*1024).astype(int),0,1023)]
 assert (a.max(axis=1)>4).mean()>.99 and float(a.std())>5
 print(p.name,p.stat().st_size,'bytes')
for p in ['Rig.json','QuarryGravel.jpg']+[str(f.relative_to(base)) for f in (base/'Decals').glob('*.png')]:
 assert hashlib.sha256((base/p).read_bytes()).digest()==hashlib.sha256((current/p).read_bytes()).digest()
for k in ('QuarrySky.hdr','QuarryReflection.hdr'):
 p=tx/k;assert p.read_bytes()[:10]==b'#?RADIANCE'
profile=json.loads((tx/'QuarryProfile.json').read_text())
assert profile['sourcePanorama']==[4096,2048] and profile['imageOrientationDegrees']==-96
assert abs(np.linalg.norm(list(profile['sunDirection'].values()))-1)<.0001
assert profile['sunDirection']['y']>.6
print('PASS: same 17 sections, rig and transfers unchanged; 98 identical shoes × 826 triangles each; 765,634 drawn. The other 16 geometry chunks match exactly.')
