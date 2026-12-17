"""Keep projected tangent normals in the visible hemisphere before BC5 encoding."""
from pathlib import Path
import json,sys
import numpy as np
from PIL import Image

if __name__=='__main__':
 folder=Path(sys.argv[1])
 for p in sorted(folder.glob('*_normal.png')):
  report=p.with_name(p.name.removesuffix('_normal.png')+'_bake_report.json')
  meta=json.loads(report.read_text())
  ch=next(d for d in meta['report'] if d['channel']=='normal')
  if 'validation' in ch:
   continue
  raw=np.asarray(Image.open(p))
  v=raw.astype(np.float32)*(2/255.)-1
  # Backface hits cannot be represented by BC5's forward-hemisphere reconstruction.
  # Set fully invalid projections flat and smoothly retain valid grazing normals.
  z=v[...,2]
  good=np.clip((z-.075)/.28,0,1)
  good*=good*(3-2*good)
  xy=v[...,:2]*good[:,:,None]
  length=np.linalg.norm(xy,axis=2)
  xy*=np.minimum(1,.88/np.maximum(length,.0001))[:,:,None]
  forward=np.sqrt(np.maximum(0,1-np.sum(xy*xy,axis=2)))
  result=np.clip(np.rint((np.dstack((xy,forward))+1)*127.5),0,255).astype(np.uint8)
  Image.fromarray(result,mode='RGB').save(p,compress_level=5)
  ch.update(bytes=p.stat().st_size,validation='Negative and ambiguous projection rays flatten progressively; grazing slope capped for BC5 forward-hemisphere reconstruction.',
            weak_or_backface_percent=round(100*float((z<.075).mean()),3))
  report.write_text(json.dumps(meta,indent=2)+'\n')
  print(p.name, ch['weak_or_backface_percent'],'percent of texels with low or backface projection; valid detail retained',flush=True)
