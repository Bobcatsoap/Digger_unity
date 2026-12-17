using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiggerPC.Editor
{
    [ScriptedImporter(2,"dcat")]
    public sealed class CatGeometryImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            using var f=File.OpenRead(context.assetPath);
            using var unzip=new GZipStream(f,CompressionMode.Decompress);
            using var reader=new BinaryReader(unzip);
            if(Encoding.ASCII.GetString(reader.ReadBytes(8))!="DCAT320\0" || reader.ReadUInt32()!=1)
                throw new InvalidDataException("Unsupported CAT 320 mesh archive");
            var asset=ScriptableObject.CreateInstance<CatGeometry>();
            asset.name="CAT 320 • Optimized native mesh collection";
            int count=Limit(reader.ReadInt32(),1,64);
            var sections=new CatSection[count];
            for(int g=0;g<count;g++)
            {
                var name=Name(reader);
                int materials=Limit(reader.ReadInt32(),1,64);
                var keys=new string[materials];
                var sub=new int[materials][];
                var vertices=new System.Collections.Generic.List<Vector3>(8000);
                var normals=new System.Collections.Generic.List<Vector3>(8000);
                var uvs=new System.Collections.Generic.List<Vector2>(8000);
                var shading=new System.Collections.Generic.List<Vector2>(8000);
                var colors=new System.Collections.Generic.List<Color32>(8000);
                for(int m=0;m<materials;m++)
                {
                    keys[m]=Name(reader);
                    int nv=Limit(reader.ReadInt32(),3,1500000),ni=Limit(reader.ReadInt32(),3,6000000);
                    if(ni%3!=0)throw new InvalidDataException("Expected triangles");
                    int baseVertex=vertices.Count;
                    for(int j=0;j<nv;j++)
                    {
                        var p=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                        var n=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                        var uv=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                        var surface=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                        var tint=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
                        if(!float.IsFinite(p.sqrMagnitude)||!float.IsFinite(n.sqrMagnitude))
                            throw new InvalidDataException("Non-finite positions or normals");
                        vertices.Add(p);normals.Add(n);uvs.Add(uv);shading.Add(surface);colors.Add(tint);
                    }
                    sub[m]=new int[ni];
                    for(int j=0;j<ni;j++)sub[m][j]=baseVertex+Limit(reader.ReadInt32(),0,nv-1);
                }
                if(sections.Take(g).Any(q=>q.name==name))throw new InvalidDataException("Duplicate mesh group: "+name);
                var mesh=new Mesh{name=name,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.SetUVs(1,shading);mesh.SetColors(colors);
                mesh.subMeshCount=materials;
                for(int i=0;i<materials;i++)mesh.SetIndices(sub[i],MeshTopology.Triangles,i,false);
                // Generated atlas UV0 uses MikkTSpace as in Blender. Only atlas-bearing
                // meshes need the extra vertex data; crawler shoes stay unchanged.
                if(keys.Any(k=>k.StartsWith("baked_",StringComparison.Ordinal)))
                    mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);
                context.AddObjectToAsset(name,mesh);
                sections[g]=new CatSection{name=name,mesh=mesh,materials=keys};
            }
            if(unzip.ReadByte()!=-1)throw new InvalidDataException("Unexpected trailing geometry data");
            asset.SetSections(sections);
            context.AddObjectToAsset("Machine",asset); context.SetMainObject(asset);
        }
        static int Limit(int n,int a,int b) => (n>=a&&n<=b)?n:throw new InvalidDataException("Invalid geometry count or index");
        static string Name(BinaryReader r) => Encoding.ASCII.GetString(r.ReadBytes(Limit(r.ReadUInt16(),1,80)));
    }
}
