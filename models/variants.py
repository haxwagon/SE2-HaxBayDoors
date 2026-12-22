"""Derive the short bays from the stock-size custom definitions, retaining existing IDs."""
import json
import sdk

# Clear width, clear length, rail, lintel, pit depth. Dimensions in metres.
def dimensions(small):
    outside,length,depth=(2.5,7.5,2.5) if small else (3.5,10.,3.)
    beam=.5
    span=length-2*beam
    width=span/3
    return width,span,(outside-width)/2,beam,depth

def beam_ports(end,span,beam):
    """Centers in metres, before the block's 125 mm origin offset. Normal is (Y, Z)."""
    z=end*(span/2+beam/2)
    prefix='ConveyorBeam'+('A' if end<0 else 'B')
    yield prefix+'End', (.25,end*(span/2+beam)), (0,end)
    yield prefix+'Opening', (.25,end*span/2), (0,-end)
    yield prefix+'Pit', (0,z), (-1,0)

def set_beam_ports(key,model,small):
    _,span,_,beam,_=dimensions(small)
    # Preserve the original rail and switch IDs. Rebuild the appended section
    # when deriving the smaller bay or regenerating from a previous export.
    d=model['$Value']['Manipulator']['Dummies']
    entries=d['Changed']
    first=next((i for i,e in enumerate(entries) if e['Value']['Name'].startswith('ConveyorBeam')),len(entries))
    assert all(e['Value']['Name'].startswith('ConveyorBeam') for e in entries[first:])
    del entries[first:]
    del d['Keys'][first:]
    rail=next(e['Value'] for e in entries if e['Value']['Name']=='Conveyor1')
    for end in (-1,1):
        for name,(y,z),(ny,nz) in beam_ports(end,span,beam):
            # SE2 uses local -Z for the mating direction.
            rotation=dict(X=-.70710678 if ny else 0,Y=1 if nz>0 else 0,Z=0,W=.70710678 if ny else int(nz<0))
            pose=dict(Position=dict(X=.125,Y=.125+y,Z=.125+z),Orientation=rotation)
            hint=dict(X=90*ny,Y=180 if nz>0 else 0,Z=0)
            port=dict(rail,Name=name,Transform=dict(Transform=pose,EulerHint=hint))
            d['Keys'].append(sdk.identity(f'{key}/Dummies/{name}'))
            entries.append(dict(Kind='Insert',Index=len(entries),Value=port))

def position_controls(model,small):
    # Derive both sizes from the clear aperture, even on a repeat export.
    width,span,rail,beam,depth=dimensions(small)
    edge,half=width/2,span/2
    for entry in model['$Value']['Manipulator']['Dummies']['Changed']:
        dummy=entry['Value']
        name=dummy['Name']
        if name.startswith('ConveyorBeam'):continue
        pos=dummy['Transform']['Transform']['Position']
        side=-1 if pos['X']<.125 else 1
        if name.startswith('Conveyor'):
            pos.update(X=.125+side*(edge+rail),Y=.125-depth+.25,Z=.125+(0 if small else .25))
        else:
            inset=.01 if name.startswith('BayInside') else rail*.75
            if name.startswith('BaySwitch'):
                dummy['Scale']['X']=round(rail*.48,4)
            pos.update(X=.125+side*(edge+inset),Z=.125+(-1 if pos['Z']<.125 else 1)*(half+beam-.75))

def generate():
    root=sdk.assets
    texts=root/'HaxBayDoors.loc-texts'
    labels=json.loads(texts.read_text(encoding='utf8'))
    codes=[]
    def write(path,data):
        sdk.write(path,data)
        sdk.metadata(path)
    sizes={'Small':'254cdfd1-5bbb-470c-b240-1810df783408','Large':'6674b26c-6e57-4469-98a2-4235ea120d96'}
    for name,group in sizes.items():
        path=root/(name+'Placement.def')
        write(path,{'$Bundles':{'System.Runtime':'1.0.0.0','VRage':'4.1.1.97','Game2':'4.1.1.97'},
              '$Type':'Game2:Keen.Game2.Simulation.WorldObjects.CubeBlocks.PlacementDefinitionObjectBuilder',
              '$Value':{'Guid':sdk.identity(path.name),'BestSnapSize':2,'SizeGroup':group,'AllowSquareSnapping':True,
                        'AlignWithMountPoints':False,'MaxInVoxelRatio':.5,'SnapAlignment':0}})
    width,span,*_=dimensions(True)
    small_size=f'{width:.3f} × {span:g} m'
    for base in ('BayDoor','FabricationBay'):
        fab=base=='FabricationBay'
        prefix='HaxBayDoors_'+base
        title='Fabrication Bay' if fab else 'Outward Bay Doors'
        labels[prefix+'Kind']=title
        if fab:
            labels[prefix+'Description']=f'Small: {small_size} doors, 2.5 m pit, 1.5 × 2.5 m ends. Large: 3 × 9 m doors, 3 m pit, 2.5 × 2.5 m ends. Three conveyors per beam and one per tool wall. Build your own ends and back. Open fully to grind longer workpieces.'
        else:
            labels[prefix+'Description']=f'2.5 × 7.5 m frame with a {small_size} opening, or 3.5 × 10 m frame with a 3 × 9 m opening. Allow outward swing clearance. Operate at the jamb or in the Control Panel.'
        kind=root/base/(base+'_Kind.def')
        data=json.loads(kind.read_text())
        data['$Value']['Name']=prefix+'Kind'
        write(kind,data)
        for small in (False,True):
            key=base+('Small' if small else '')
            dest=root/key
            dest.mkdir(exist_ok=True)
            sdk.metadata(dest)
            def uid(suffix):return sdk.identity(f'{key}/{key}_{suffix}')
            if small:
                labels[prefix+'SmallName']=title+f' · {small_size}'
                labels[prefix+'SmallInventoryName']=labels[prefix+'SmallName']+' · Components'
                files=[p for p in (root/base).glob('*def') if not p.stem.endswith(('_Kind','_Group'))]
                remap={p.relative_to(root).as_posix():f'{key}/{p.name.replace(base,key)}' for p in files}
                for suffix in ('_Icon.png','.model'):
                    sub='Geometry/' if suffix=='.model' else ''
                    remap[f'{base}/{sub}{base}{suffix}']=f'{key}/{sub}{key}{suffix}'
                for p in files:
                    text=p.read_text(encoding='utf8').replace(prefix,prefix+'Small')
                    for a,b in remap.items():text=text.replace(sdk.identity(a),sdk.identity(b))
                    data=json.loads(text)
                    write(dest/p.name.replace(base,key),data)
            path=dest/(key+'_Model.partialdef')
            model=json.loads(path.read_text())
            position_controls(model,small)
            if fab:
                set_beam_ports(key,model,small)
            sdk.write(path,model)
            path=dest/(key+'_Block.partialdef')
            block=json.loads(path.read_text())
            block['$Value']['Manipulator']['PlacerDefinition']=sdk.identity('SmallPlacement.def' if small else 'LargePlacement.def')
            write(path,block)
            codes.append('        [new("%s")]=new(%s,new("%s"),new("%s"),new("%s"),%s),'%(
                uid('Block.partialdef'),str(fab).lower(),sdk.identity(key+'/Geometry/Frame.model'),
                sdk.identity(key+'/Geometry/Leaf.model'),uid('ServerComposition.partialdef'),str(small).lower()))
    texts.write_text(json.dumps(labels,indent=2,ensure_ascii=False)+'\n',encoding='utf8')
    (sdk.root/'Plugin/Bays.cs').write_text('// Generated by models/variants.py\nnamespace HaxBayDoors;\ninternal static class Bays {\n    public static readonly Dictionary<Guid,BaySpec> All=new(){\n'+'\n'.join(codes)+'\n    };\n}\n',encoding='utf8')
