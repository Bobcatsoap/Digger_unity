import gzip,struct,sys,json
from pathlib import Path
import numpy as np

def sections(path):
 with gzip.open(path,'rb') as f:
  assert f.read(8)==b'DCAT320\0'
  version,n=struct.unpack('<ii',f.read(8))
  assert version==1 and 1<n<63
  def string():
   size=struct.unpack('<H',f.read(2))[0]
   assert 1<=size<=80
   return f.read(size).decode('ascii')
  for i in range(n):
   name=string();m=struct.unpack('<I',f.read(4))[0];chunks=[]
   assert 1<=m<64
   for j in range(m):
    material=string()
    nv,ni=struct.unpack('<II',f.read(8));assert nv and ni and ni%3==0
    v=np.frombuffer(f.read(nv*44),dtype='<f4').reshape(nv,11)
    colors=v.view('uint8').reshape(nv,44)[:,40:]
    tr=np.frombuffer(f.read(ni*4),dtype='<u4').reshape(-1,3)
    assert np.isfinite(v[:,:10]).all() and v[:,:3].min()>-14 and v[:,:3].max()<14
    assert tr.max()<len(v)
    assert ((tr[:,0]!=tr[:,1]) & (tr[:,1]!=tr[:,2]) & (tr[:,0]!=tr[:,2])).all()
    assert np.min(np.linalg.norm(v[:,3:6],axis=1))>.98
    chunks.append((material,v,colors,tr))
   yield name,chunks
  assert f.read(1)==b''

if __name__=='__main__':
 p=Path(sys.argv[1]);d=dict(sections(p/'Machine.dcat'))
 cfg=json.loads((p/'Rig.json').read_text())
 mexpected={'Base','Upper','Cab','Boom','Stick','Link','Rocker','Bucket','Shoe'}|{k+'Barrel' for k in ['LiftL','LiftR','Crowd','Tool']}|{k+'Rod' for k in ['LiftL','LiftR','Crowd','Tool']}
 assert set(d)==mexpected and len(cfg['cylinders'])==4 and len(cfg['hoses'])==16 and len(cfg['phases'])==cfg['shoeCount']==49
 assert all((x[0]<x[1] for x in zip(cfg['phases'],cfg['phases'][1:])))
 assert np.linalg.norm(np.array(cfg['B'])-cfg['A'])>5.699
 assert np.linalg.norm(np.array(cfg['K'])-cfg['J'])>.6279
 assert len(cfg['track'])==521
 totals={}
 winding=[]
 for n,sets in d.items():
  totals[n]=0
  for ma,v,c,tr in sets:
   if ma.startswith('baked_'):
    assert all((p/'PBR'/(ma[6:]+'_'+channel+'.png')).is_file() for channel in ('color','normal','surface'))
    assert v[:,6:8].min()>=-.0001 and v[:,6:8].max()<=1.0001
   else:
    assert ma in ['machine','glass'] or (ma.startswith('decal_') and (p/'Decals'/(ma[6:]+'.png')).is_file())
   e1=v[tr[:,1],:3]-v[tr[:,0],:3]; e2=v[tr[:,2],:3]-v[tr[:,0],:3]
   N=np.cross(e1,e2)
   nonzero=np.linalg.norm(N,axis=1)>.00000004
   score=np.sum(N*v[tr[:,0],3:6],axis=1)
   winding.extend(score[nonzero]>0)
   totals[n]+=len(tr)
 assert sum(totals.values())==cfg['triangleCountUnique']
 assert sum(totals.values())+97*totals['Shoe']==cfg['trianglesMoving']
 assert np.mean(winding)>.92
 assert any(ma=='glass' for ma,*_ in d['Cab'])
 print('MODEL PASS: ',len(d),'groups,',2*cfg['shoeCount'],'articulated shoes,',cfg['trianglesMoving'],'visible tris,',f'{np.mean(winding):.2%}', 'winding/normal agreement.')
