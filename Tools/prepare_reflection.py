"""Convert the packed, CC0 quarry environment to a Unity reflection-only HDRI.

Reads an extracted copy, never writes to the Blender source. The roll aligns the
bright sky patch with the yard key; the solar disc is softly compressed to avoid
double lighting, while terrain and clouds remain HDR and detailed.
"""
import sys, pathlib, bpy, numpy as np
src,dst=sys.argv[sys.argv.index('--')+1:]
s=bpy.context.scene
im=bpy.data.images.load(str(pathlib.Path(src).resolve()),check_existing=False)
im.scale(1024,512)
p=np.empty(1024*512*4,dtype=np.float32);im.pixels.foreach_get(p)
p=p.reshape(512,1024,4)
L=p[:,:,:3]@np.array([.2126,.7152,.0722],np.float32)
print('REFLECTION SOURCE percentiles:',np.quantile(L,[.10,.50,.90,.99,.999,.9999,1]),flush=True)
_,x=np.unravel_index(np.argmax(L),L.shape)
# Bake a broad reflection lobe work under the yard daylight, not a second direct sun.
p[:,:,:3]*=(0.63/np.maximum(1,np.sqrt(np.maximum(0,L/5.5))))[:,:,None]
p=np.roll(p,360-x,axis=1)
p[:,:,3]=1
im.pixels.foreach_set(np.ascontiguousarray(p).reshape(-1))
im.file_format='HDR';im.filepath_raw=str(pathlib.Path(dst).resolve())
im.save()
print('REFLECTION WRITTEN',im.size[:],pathlib.Path(dst).stat().st_size,flush=True)
