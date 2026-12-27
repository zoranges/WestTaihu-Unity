"""Create a self-contained source archive without caches, user data or build keys."""
from argparse import ArgumentParser
from collections import Counter
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import json
import re
import struct
parser=ArgumentParser(description=__doc__)
parser.add_argument('--check-only',action='store_true',help='Check source assets without creating or replacing the ZIP')
args=parser.parse_args()
if not __debug__:
    raise RuntimeError('Run without -O so archive checks are active')
root=Path(__file__).resolve().parents[1]
out=root/'Builds'/'WestTaihu-Unity.zip'
files=[root/name for name in ('README.md','.gitignore','.gitattributes','Design/BeforeBell.html')]
for folder in ('Assets','ProjectSettings','Packages','Tools','Tests','Sources','Server'):
    files.extend(f for f in (root/folder).rglob('*') if f.is_file() and not set(f.parts)&{'node_modules','__pycache__','obj','bin'})
assert all(f.suffix.lower() not in {'.keystore','.jks','.pem','.pfx','.key','.p12'} for f in files)
scene=(root/'Assets/Scenes/WestTaihu.unity').read_text(encoding='utf8')
manifest=json.loads((root/'Sources/manifest.json').read_text(encoding='utf8'))
people=json.loads((root/'Sources/visitors.json').read_text(encoding='utf8'))['people']
assert len(people)==manifest['visitors']==91
looks=Counter(person['look'] for person in people)
assert set(looks)==set(range(8))
names=[entry['name'] for entry in manifest['entries']]
templates={f'Visitor {lod} {i}':count for i,count in looks.items() for lod in ('close','distant')}
assert names.count('Scale figures')==1 and all(names.count(name)==1 for name in templates)
ordinary=[name for name in names if name!='Scale figures' and name not in templates and not name.startswith('Portrait ')]
assert len(re.findall('^MeshFilter:',scene,re.M))==len(ordinary)
assert len(re.findall('^SkinnedMeshRenderer:',scene,re.M))==2*len(people)
assert len(re.findall('^  m_Bones:',scene,re.M))==2*len(people)

def guid(asset):
    meta=(root/'Assets'/(asset+'.meta')).read_text(encoding='utf8')
    match=re.search(r'^guid: ([0-9a-f]{32})$',meta,re.M)
    assert match,asset
    return match[1]

# Local shader features must survive stripping in both the lit and shadow passes.
variants={'Campus':('',-1),'Glazing':('',3000),'Student':('CAMPUS_ACTOR',-1),
          'Canopy':('CAMPUS_TREE',2450),'Cutouts':('CAMPUS_MASKED',2450)}
shader=(root/'Assets/Shaders/Campus.shader').read_text(encoding='utf8')
features={keyword or '_' for keyword,_ in variants.values()}
for mode in ('UniversalForwardOnly','ShadowCaster'):
    program=re.search(r'"LightMode"\s*=\s*"'+mode+r'"[^{}]*\}[^{}]*HLSLPROGRAM(.*?)ENDHLSL',shader,re.S)
    assert program,mode
    keywords=re.findall(r'^[ \t]*#pragma shader_feature_local (.+)$',program[1],re.M)
    assert len(keywords)==1 and set(keywords[0].split())==features,(mode,keywords)

materials={label:guid(f'Settings/{label}.mat') for label in variants}
assert len(set(materials.values()))==len(materials)
for label,(keyword,queue) in variants.items():
    mat=(root/f'Assets/Settings/{label}.mat').read_text(encoding='utf8')
    assert '  m_Shader: {fileID: 4800000, guid: '+guid('Shaders/Campus.shader')+', type: 3}' in mat,label
    expected=' []' if not keyword else '\n  - '+keyword
    assert '  m_ValidKeywords:'+expected+'\n  m_InvalidKeywords: []\n' in mat,label
    assert f'  m_CustomRenderQueue: {queue}\n' in mat,label
    for texture in {'Canopy':('Canopy',),'Cutouts':('Rooftops','Details'),'Student':('Grain',)}.get(label,()):
        assert '    - _'+texture+':\n        m_Texture: {fileID: 2800000, guid: '+guid('Campus/'+texture+'.png')+', type: 3}' in mat,(label,texture)

# MeshFilter and MeshRenderer are separate components of one GameObject.
# A skinned renderer carries both references. Check pairs, not just totals.
objects,meshes,renderers={},{},{}
for doc in scene.split('\n--- !u!')[1:]:
    header,_,body=doc.partition('\n')
    kind,_,fields=body.partition('\n')
    if kind=='GameObject:':
        label=re.search(r'^  m_Name: (.*)$',fields,re.M)[1]
        objects[header.split('&')[1]]=json.loads(label) if label.startswith('"') else label
    if kind not in ('MeshFilter:','MeshRenderer:','SkinnedMeshRenderer:'):
        continue
    owner=re.search(r'^  m_GameObject: \{fileID: (\d+)\}$',fields,re.M)[1]
    if kind!='MeshRenderer:':
        mesh=re.search(r'^  m_Mesh: \{fileID: 4300000, guid: ([0-9a-f]{32}), type: 2\}$',fields,re.M)
        assert mesh and owner not in meshes,header
        meshes[owner]=mesh[1]
    if kind!='MeshFilter:':
        material=re.search(r'^  m_Materials:\n  - \{fileID: 2100000, guid: ([0-9a-f]{32}), type: 2\}\n(?!  - )',fields,re.M)
        assert material and owner not in renderers,header
        renderers[owner]=material[1]
assert meshes.keys()==renderers.keys()
actual=Counter((objects[owner],mesh,renderers[owner]) for owner,mesh in meshes.items())
usage=Counter()
# Reusing an existing skinned Mesh can copy the new index buffer but leave
# a shorter vertex stream. Inspect the serialized stream, not only its bounds.
bend_slots={'Left shoulder':1, 'Left elbow':-1, 'Right shoulder':2, 'Right elbow':-2,
            'Left hip':3, 'Left knee':-3, 'Right hip':4, 'Right knee':-4, 'Chest':-5}
for i,entry in enumerate(manifest['entries']):
    path=root/f'Assets/Settings/Mesh{i:03}.asset'
    body=path.read_bytes()
    vertices=int(re.search(rb'\n    m_VertexCount: (\d+)',body)[1])
    indices=int(re.search(rb'\n    indexCount: (\d+)',body)[1])
    assert vertices==entry['vertices'] and indices==3*entry['triangles'],(path,vertices,indices)
    name=entry['name']
    mesh_id=guid(f'Settings/Mesh{i:03}.asset')
    if name=='Scale figures':
        continue
    if entry['mode']=='portrait':
        field={'Portrait Head':'portraitHead','Portrait Eyes':'portraitEyes'}[name]
        assert '  '+field+': {fileID: 4300000, guid: '+mesh_id+', type: 2}' in scene,name
        continue
    if name in templates:
        label='Student'
        raw=bytes.fromhex(re.search(rb'\n  m_IndexBuffer: ([0-9a-f]+)',body)[1].decode('ascii'))
        assert len(raw)==indices*2 and max(struct.unpack('<'+str(indices)+'H',raw))<vertices,path
    else:
        # Position, normal, color32, UV0 and UV1 form a single 44-byte stream.
        # The color alpha byte also identifies signs embedded in larger meshes.
        data=bytes.fromhex(re.search(rb'\n    _typelessdata: ([0-9a-f]+)',body)[1].decode('ascii'))
        assert len(data)==vertices*44,path
        tags=set(data[27::44])
        assert (23 in tags)==(entry['mode']=='tree'),name
        if entry['mode']=='student':
            slots={slot for (slot,) in struct.iter_unpack('<40xf',data)}
            assert slots=={bend_slots.get(name,0)},(path,name,slots)
            label='Student'
        elif 23 in tags:
            assert tags=={23},name
            label='Canopy'
        elif tags & {22,25}:
            label='Cutouts'
        else:
            label='Glazing' if entry['mode']=='rail' else 'Campus'
    count=actual.pop((name,mesh_id,materials[label]),0)
    assert count==templates.get(name,1),(name,label,count)
    usage[label]+=count
assert not actual,actual
assert set(usage)==set(variants),usage
print('Verified scene materials:',dict(usage))

assert 'CampusGame' in scene and 'UniversalRenderPipeline' in (root/'ProjectSettings/GraphicsSettings.asset').read_text()
# Battle props are constructed at runtime, but the player still needs the shader
# reference in the scene to keep its variants in the Android build.
shader_id=guid('Shaders/Arena.shader')
assert '  combatShader: {fileID: 4800000, guid: '+shader_id+', type: 3}' in scene
scenery=re.search(r'^  scenery: \{fileID: ([1-9]\d*)\}$',scene,re.M)[1]
assert '--- !u!1 &'+scenery+'\n' in scene
assert '  grain: {fileID: 2800000, guid: '+guid('Campus/Grain.png')+', type: 3}' in scene
for f in files:
    if f.suffix=='.meta':
        assert f.with_suffix('').exists(),f
    elif 'Assets' in f.parts:
        assert Path(str(f)+'.meta').exists(),f
if args.check_only:
    print(len(files),'source files checked. No archive written.')
    raise SystemExit(0)
out.parent.mkdir(exist_ok=True)
with ZipFile(out,'w',compression=ZIP_DEFLATED,compresslevel=3) as z:
    for f in sorted(files):z.write(f,'WestTaihu-Unity/'+f.relative_to(root).as_posix())
with ZipFile(out) as z:
    assert z.testzip() is None
    assert 'WestTaihu-Unity/Assets/Scenes/WestTaihu.unity' in z.namelist()
print(len(files),'files,',out.stat().st_size,'bytes, verified',out)

