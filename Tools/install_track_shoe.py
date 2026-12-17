"""Update just the single shared crawler-shoe section of a DCAT archive."""
from pathlib import Path
import gzip,struct,sys,json,shutil,io
from install_look import texture,text_meta

def archive(src):
    payload=gzip.decompress(src.read_bytes())
    f=io.BytesIO(payload)
    head=f.read(16)
    assert head[:8]==b'DCAT320\0' and int.from_bytes(head[8:12],'little')==1
    n=struct.unpack('<I',head[12:])[0]
    def name():
        length=struct.unpack('<H',f.read(2))[0]
        assert 0<length<80
        return f.read(length).decode('ascii')
    groups={}
    for i in range(n):
        start=f.tell()
        key=name();m=struct.unpack('<I',f.read(4))[0]
        assert key not in groups
        tags=[]
        for j in range(m):
            mat=name();nv,ni=struct.unpack('<2I',f.read(8))
            tags.append((mat,nv,ni//3))
            f.seek(nv*44+ni*4,io.SEEK_CUR)
        groups[key]=(payload[start:f.tell()],tags)
    assert f.tell()==len(payload)
    return head,groups

def install(stage,cat):
    src=cat/'Machine.dcat'
    head,old=archive(src)
    h,new=archive(stage/'Machine.dcat')
    assert head==h and old.keys()==new.keys() and len(old)==17
    assert old['Shoe'][1]==[('machine',483,826)]
    assert len(new['Shoe'][1])==1 and new['Shoe'][1][0][0]=='baked_shoe' and new['Shoe'][1][0][2]==826
    out=b''.join(raw if k!='Shoe' else new[k][0] for k,(raw,meta) in old.items())
    src.write_bytes(gzip.compress(head+out,compresslevel=6,mtime=0))
    pp=cat/'PBR';feed=stage/'PBR'
    for ch in ('color','surface','normal'):
        p=pp/('shoe_'+ch+'.png')
        shutil.copyfile(feed/p.name,p)
        texture(p,1024,color=(ch=='color'),normal=(ch=='normal'))
    prov=pp/'BakeProvenance.json'
    j=json.loads(prov.read_text())
    shoe=json.loads((feed/prov.name).read_text())['atlases']['Shoe']
    shoe['bakes']=[{k:v for k,v in q.items() if k!='seconds'} for q in json.loads((feed/'shoe_bake_report.json').read_text())['report']]
    shoe['normalTreatment']='Major plate decks and straight walls use the supporting geometric plane; original bevels retained; no additional triangles'
    j['atlases']['Shoe']=shoe
    prov.write_text(json.dumps(j,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    for k in ('QuarrySky.hdr','QuarryReflection.hdr','QuarryProfile.json'):
        shutil.copyfile(feed/k,pp/k)
    p=pp/'QuarrySky.hdr'
    texture(p,2048)
    meta=p.with_suffix('.hdr.meta')
    meta.write_text(meta.read_text().replace('textureFormat: 25','textureFormat: 24').replace('wrapU: 1','wrapU: 0'),encoding='utf-8')
    p=pp/'QuarryProfile.json'
    text_meta(p,'TextScriptImporter','  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n')
    print('INSTALLED',new['Shoe'][1], 'all other sections preserved byte for byte',flush=True)

if __name__=='__main__':
    install(*map(Path,sys.argv[1:3]))
