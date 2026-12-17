"""Verify that a material-only treatment preserved the playable excavator.

Usage: python Tools/audit_look.py <before Cat320 path> <material Cat320 path>.
Requires NumPy; Pillow checks actual texture samples if all maps are present.
"""
from read_dcat import sections
import argparse, hashlib, json, struct
from collections import defaultdict
from pathlib import Path
import numpy as np

def sha(p):
 return hashlib.sha256(p.read_bytes()).hexdigest()

def geometry(chunks):
 buckets=defaultdict(list)
 for key,v,c,t in chunks:
  b=key.startswith('baked_')
  # Material texture/UVs are the only exception. Positions, normals, winding,
  # tint/roughness/metal fallbacks and every non-baked UV are directly checked.
  packed=np.concatenate([v[:,:6],v[:,8:10],c.view('<f4')],axis=1)
  if key.startswith('decal_'): packed=np.concatenate([packed,v[:,6:8]],axis=1)
  triangles=np.ascontiguousarray(packed[t])
  buckets['machine' if b else key].append(triangles.reshape(len(triangles),-1).view(np.dtype((np.void,triangles.shape[1]*triangles.shape[2]*4))).reshape(-1))
 return {m:hashlib.sha256(np.sort(np.concatenate(t)).tobytes()).hexdigest() for m,t in buckets.items()}

def check(base,look,require_maps):
 b=dict(sections(base/'Machine.dcat'))
 u=dict(sections(look/'Machine.dcat'))
 p=json.loads((look/'PBR'/'BakeProvenance.json').read_text())['atlases']
 assert b.keys()==u.keys() and len(u)==17
 triangles=0;covered=0
 for g in b:
  assert geometry(b[g])==geometry(u[g]),f'Triangle vertices, winding, fallback materials or decals changed in {g}'
  count=sum(len(tr) for _,_,_,tr in u[g]);triangles+=count
  assert count==sum(len(tr) for _,_,_,tr in b[g]),g
  atlas=[(ma,v,tr) for ma,v,c,tr in u[g] if ma.startswith('baked_')]
  if g in p:
   assert len(atlas)==1,g
   ma,v,tr=atlas[0];assert ma[6:]==g.lower()
   assert v[:,6:8].min()>=-.00001 and v[:,6:8].max()<=1.00001
   triuv=v[tr][:,:,6:8]
   d1=triuv[:,1]-triuv[:,0];d2=triuv[:,2]-triuv[:,0]
   uva=np.abs(d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0])*.5
   assert .20<float(uva.sum())<.86,(g,float(uva.sum()))
   assert int((uva<1.e-10).sum())<=.004*len(tr),g
   covered+=len(tr)
   if require_maps:
    from PIL import Image
    dir=look/'PBR';n=p[g]['resolution']
    x=triuv.mean(axis=1)
    ix=np.clip((x[:,0]*n).astype('i4'),0,n-1);iy=np.clip(((1-x[:,1])*n).astype('i4'),0,n-1)
    for tag in ('color','normal','surface'):
     pic=dir/(g.lower()+'_'+tag+'.png')
     im=Image.open(pic)
     assert im.mode=='RGB' and im.size==(n,n),(g,tag,im.mode,im.size)
     head=pic.read_bytes()[:30];assert head[:8]==b'\x89PNG\r\n\x1a\n' and head[24:26]==b'\x08\x02'
     r=np.array(im)
     sample=r[iy,ix]
     if tag=='normal':
      active=sample[:,2]>30
      assert float(active.mean())>.994,(g,tag,active.mean())
      assert np.ptp(sample[:,0])>=15 and np.ptp(sample[:,1])>=15
     else:
      active=sample.max(axis=1)>2
      assert float(active.mean())>.990,(g,tag,active.mean())
      assert np.ptp(sample[:,0])>=10 and np.ptp(sample[:,1])>=14
     print(f'{g} {tag}: {n}x{n} RGB, chart-centre occupancy {active.mean():.2%}, {pic.stat().st_size:,} bytes')
   print(f'{g}: {len(tr):,} mapped triangles, area {uva.sum():.2%} (17 mesh sections intact)')
  else: assert not atlas,g
  print(f'{g}: {count:,} ordered-corner triangles match position/winding/normals and baseline surface channels')
 a=base/'Rig.json';v=look/'Rig.json'
 assert json.loads(a.read_text())==json.loads(v.read_text()),'Rigid-body input settings changed'
 if require_maps:assert sha(a)==sha(v),'Installed Rig.json changed bytes'
 for row in list((base/'Decals').glob('*.png'))+[base/'QuarryGravel.jpg']:
  other=look/row.relative_to(base)
  assert sha(row)==sha(other),f'Unchanged transfer or terrain texture changed: {row.name}'
 draws=triangles+97*sum(len(t) for k,v,c,t in u['Shoe'])
 assert (triangles,draws)==(685512,765634)
 print(f'PASS: 17 mesh groups; {triangles:,} unique, {draws:,} drawn triangles; PBR atlas channels on {covered:,} triangles; all original position/normal/fallback and rig data unchanged.')

if __name__=='__main__':
 cli=argparse.ArgumentParser(description=__doc__)
 cli.add_argument('baseline',type=Path);cli.add_argument('active',type=Path)
 cli.add_argument('--geometry-only',action='store_true')
 a=cli.parse_args();check(a.baseline,a.active,not a.geometry_only)
