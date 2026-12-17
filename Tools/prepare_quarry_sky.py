"""Prepare the same CC0 quarry illumination used by the Blender master for URP.

Invoke with Blender and the HDRI extracted from a copy of the master, plus the
world-node inspection JSON. Bundles a 2K sky, a smaller matching glossy
reflection and a tiny profile of sampled environment colors & solar direction.
"""
from pathlib import Path
import json,math,sys,bpy,numpy as np

def rgb(img):
 p=np.empty(int(img.size[0])*int(img.size[1])*4,dtype=np.float32)
 img.pixels.foreach_get(p)
 return p.reshape(int(img.size[1]),int(img.size[0]),4)

def read(im,w,h):
 im.scale(w,h)
 a=rgb(im)
 a[:,:,:3]=np.maximum(0,a[:,:,:3])
 a[:,:,3]=1.0
 return a

def write(im,a,dest):
 im.pixels.foreach_set(np.ascontiguousarray(a,dtype=np.float32).reshape(-1))
 im.file_format='HDR';im.filepath_raw=str(dest).strip()
 im.save()
 assert dest.is_file() and dest.stat().st_size>90000

def rgbc(x):
 x=np.maximum(.01,np.minimum(.93,x))
 x=np.where(x<.0031308,12.92*x,1.055*np.power(x,1/2.4)-.055)
 return dict(zip(('r','g','b','a'),[round(float(v),6) for v in x]+[1.0]))

src,report,out=sys.argv[sys.argv.index('--')+1:]
out=Path(out).resolve();out.mkdir(exist_ok=True,parents=True)
world=next(iter(json.loads(Path(report).read_text()).values()))
nodes={r['node']:r for r in world['tree']}
assert nodes['Environment Texture']['image'][0]=='quarry_02_4k.hdr'
rot=nodes['Mapping']['inputs']['Rotation'][2]
view_exposure=world['exposure']
visible_gain=nodes['Background']['inputs']['Strength']*(2**view_exposure)
reflection_gain=nodes['Background.001']['inputs']['Strength']
reflection_tint=np.array(nodes['Mix (Legacy)']['inputs']['Color2'][:3],np.float32)
# Blender is X-forward/Z-up, Unity +Z-forward/+Y-up. Mapping shader rotates
# Blender world rays before equirectangular projection.
offset=.25-rot/(2*math.pi)
im=bpy.data.images.load(str(Path(src).resolve()),check_existing=False)
data=rgb(im);HH,WW=data.shape[:2]
L=data[:,:,:3]@np.array([.2126,.7152,.0722],np.float32)
y,x=np.unravel_index(np.argmax(L),L.shape)
u=((x+.5)/WW-offset)%1.;v=(y+.5)/HH
phi=(.5-u)*math.tau;el=(v-.5)*math.pi
sun=[round(v,7) for v in (math.cos(el)*math.cos(phi),math.sin(el),math.cos(el)*math.sin(phi))]
pano=read(im,2048,1024)
pano=np.roll(pano,-int(round(2048*offset)),axis=1)
write(im,pano,out/'QuarrySky.hdr')
bpy.data.images.remove(im)
im=bpy.data.images.load(str(Path(src).resolve()),check_existing=False)
ref=read(im,1024,512)
ref=np.roll(ref,-int(round(1024*offset)),axis=1)
# Keep cloud, earth and sky radiance. Compress only the exceptional solar
# spike, which already has a coherent real-time directional light.
L=ref[:,:,:3]@np.array([.2126,.7152,.0722],np.float32)
ref[:,:,:3]*=reflection_tint[None,None,:]*(reflection_gain/np.maximum(1,np.maximum(0,L/3.0)**.64))[:,:,None]
write(im,ref,out/'QuarryReflection.hdr')
H,W=ref.shape[:2]
v=np.arange(H,dtype=np.float32)/H
def tint(lo,hi):
 sel=(v>lo)&(v<hi); a=ref[sel,:,:3]
 return np.minimum(a,np.quantile(a,.88,axis=(0,1))[None,None,:]).mean(axis=(0,1))
s=tint(.66,.99);e=tint(.475,.565);g=tint(.02,.43)
colorfog=tint(.49,.58)*visible_gain/max(.25,reflection_gain)
profile=dict(source='Poly Haven · Quarry 02 (CC0)',sourcePanorama=[4096,2048],
 imageOrientationDegrees=round(math.degrees(rot),5), equirectShift=round(offset,8),blenderExposureStops=round(view_exposure,5),
 visibleGain=round(visible_gain,7),environmentGain=round(reflection_gain,7),environmentTint=reflection_tint.tolist(),
 sunDirection=dict(zip('xyz',sun)), sunElevationDegrees=round(math.degrees(el),3),
 sky=rgbc(s), equator=rgbc(e), ground=rgbc(g), fog=rgbc(colorfog))
(out/'QuarryProfile.json').write_text(json.dumps(profile,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
print('QUARRY',profile,flush=True)
