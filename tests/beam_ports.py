import bpy, json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1]/'Mod/HaxBayDoors/Assets'
def load_mesh(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path))
    obj=next(o for o in bpy.context.scene.objects if o.type=='MESH')
    bpy.context.view_layer.update()
    return obj

def footprint(obj):
    bounds=[obj.matrix_world@Vector(corner) for corner in obj.bound_box]
    return [(min(v[i] for v in bounds),max(v[i] for v in bounds)) for i in (0,1)]

for key in ('FabricationBay','FabricationBaySmall','FabricationBayShort','FabricationBayShortSmall'):
    folder=root/key
    door=key.replace('FabricationBay','BayDoor')
    d=json.loads((folder/(key+'_Model.partialdef')).read_text())['$Value']['Manipulator']['Dummies']
    ports=[entry['Value'] for entry in d['Changed'] if entry['Value']['Name'].startswith('Conveyor')]
    assert len(ports)==20
    for mode in (key,'Frame'):
        for lod in ('','_LOD1','_LOD2'):
            door_mode=door if mode==key else 'Frame'
            door_bounds=footprint(load_mesh(root/door/'Geometry'/(door_mode+lod+'.fbx')))
            obj=load_mesh(folder/'Geometry'/(mode+lod+'.fbx'))
            small=key.endswith('Small')
            short='Short' in key
            width,length=(2.5,5 if short else 7.5) if small else (3.5,6.5 if short else 10)
            for (lo,hi),(a,b),size in zip(footprint(obj),door_bounds,(width,length)):
                assert abs(hi-lo-size)<.0001,(key,mode,lod,size)
                assert abs(lo-a)<.0001 and abs(hi-b)<.0001,(door,mode,lod,lo,hi,a,b)
            def sample(p,n):
                inv=obj.matrix_world.inverted()
                ok,hit,norm,idx=obj.ray_cast(inv@(p+n*.05),inv.to_3x3()@(-n))
                assert ok,(key,mode,lod,p,n)
                assert ((obj.matrix_world.to_3x3()@norm).normalized()).dot(n)>.95,(p,n,norm)
                return round(((obj.matrix_world@hit)-p).dot(n),5),obj.data.materials[obj.data.polygons[idx].material_index].name
            for port in ports:
                pose=port['Transform']['Transform']
                pos=pose['Position']
                ori=pose['Orientation']
                p=Vector((pos['X'],-pos['Z'],pos['Y']))
                side=not port['Name'].startswith('ConveyorBeam')
                if side:
                    facing=-1 if port['Name'].startswith('ConveyorPost') else 1
                    n=Vector((facing if pos['X']>.125 else -facing,0,0))
                    tangent=Vector((0,n.x,0))
                else:
                    n=Vector((0,0,-1)) if ori['X'] else Vector((0,-1 if ori['Y'] else 1,0))
                    tangent=Vector((1,0,0))
                up=n.cross(tangent)
                # The center seam should be recessed. The rim should be yellow and flush or recessed.
                for delta,expected in ((0,'PaintedMetalDarker'),(.21,'PaintedMetalYellow'),(-.21,'PaintedMetalYellow')):
                    depth,material=sample(p+tangent*delta,n)
                    assert -.0241<=depth<=0 and material==expected,(key,mode,lod,port['Name'],delta,depth,material)
                for sign in (-1,1):
                    assert sample(p+up*(sign*.031),n)==(-.002,'PaintedMetalYellow'),port['Name']
                    if not lod:
                        assert sample(p+up*(sign*.126),n)==(-.010,'BrushedMetal'),port['Name']
                        assert sample(p+up*(sign*.105)+tangent*.141,n)==(-.009,'PaintedMetalDarker'),port['Name']
            # The faces next to the shutters and the exterior door skin are smooth.
            for end in (-1,1):
                center=Vector((.125,-.125-end*(length/2-.25),.375))
                for normal in (Vector((0,end,0)),Vector((0,0,1))):
                    for dx in (-.6,-.21,0,.21,.6):
                        p=center+normal*.25+Vector((dx,0,0))
                        assert sample(p,normal)==(0,'PaintedMetalColorable'),(key,mode,lod,p,normal)
            if mode=='Frame':
                # Check the corners of each supported centered load.
                cube=2 if key.endswith('Small') else 2.5
                inv=obj.matrix_world.inverted()
                for x in (-cube/2,0,cube/2):
                    half_load=(1 if short else 1.5)*cube
                    # A 4 m load touches both beam faces in the shortest frame.
                    # Probe just inside the opening and just inside each beam.
                    if small and short:
                        for sign in (-1,1):
                            origin=Vector((.125+x,-.125-sign*(half_load+.001),1))
                            assert obj.ray_cast(inv@origin,inv.to_3x3()@Vector((0,0,-1)))[0],(key,mode,lod,x,sign)
                        half_load-=.001
                    for z in (-half_load,0,half_load):
                        origin=Vector((.125+x,-.125-z,1))
                        assert not obj.ray_cast(inv@origin,inv.to_3x3()@Vector((0,0,-1)))[0],(key,mode,lod,x,z)
            for end in (-1,1):
                inv=obj.matrix_world.inverted()
                for col in range(1,int(2*width)-1):
                    for row in range(5 if small else 6):
                        p=Vector((.125-width/2+col*.5+.25,-.125+end*(length/2+.05),.125-row*.5-.25))
                        hit=obj.ray_cast(inv@p,inv.to_3x3()@Vector((0,-end,0)),distance=.55)
                        assert not hit[0],(key,end,col,row)
            print('PASS',key,mode,lod,'full-height end openings, 20 ports and smooth door edges')
