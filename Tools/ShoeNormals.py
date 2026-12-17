"""Restore planar load faces without increasing shoe geometry."""
import numpy as np
def support_faces(positions,triangle_indices,normals):
 a=positions[triangle_indices];n=np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0])
 area=np.linalg.norm(n,axis=1)
 face=n/np.maximum(area,1.e-10)[:,None]
 f=np.abs(face)
 mask=((f[:,2]>.963)&(area>6.e-5))|((np.maximum(f[:,0],f[:,1])>.975)&(area>1.25e-4))
 return np.where(mask[:,None,None],face[:,None,:],normals)
