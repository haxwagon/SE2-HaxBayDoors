import bpy, json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1]/'Mod/HaxBayDoors/Assets'
for key in ('FabricationBay','FabricationBaySmall'):
    folder=root/key
    d=json.loads((folder/(key+'_Model.partialdef')).read_text())['$Value']['Manipulator']['Dummies']
    ports=[entry['Value'] for entry in d['Changed'] if entry['Value']['Name'].startswith('Conveyor')]
    assert len(ports)==8
    for mode in (key,'Frame'):
        for lod in ('','_LOD1','_LOD2'):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            bpy.ops.import_scene.fbx(filepath=str(folder/'Geometry'/(mode+lod+'.fbx')))
            obj=next(o for o in bpy.context.scene.objects if o.type=='MESH')
            bpy.context.view_layer.update()
            width,length=(2.5,7.5) if key.endswith('Small') else (3.5,10)
            bounds=[obj.matrix_world@Vector(corner) for corner in obj.bound_box]
            for axis,size in enumerate((width,length)):
                assert abs(max(v[axis] for v in bounds)-min(v[axis] for v in bounds)-size)<.0001,(key,mode,lod,size)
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
                    n=Vector((1 if pos['X']>.125 else -1,0,0))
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
                if ori['X']:
                    for dx in (-.6,0,.6):
                        assert sample(p+Vector((dx,0,.5)), -n)==(0,'PaintedMetalColorable')
            if mode=='Frame':
                # Travel through the entire opening at the corners of a centered three-cube load.
                cube=2 if key.endswith('Small') else 2.5
                inv=obj.matrix_world.inverted()
                for x in (-cube/2,0,cube/2):
                    for z in (-1.5*cube,0,1.5*cube):
                        origin=Vector((.125+x,-.125-z,1))
                        assert not obj.ray_cast(inv@origin,inv.to_3x3()@Vector((0,0,-1)))[0],(key,mode,lod,x,z)
            for end in (-1,1):
                inv=obj.matrix_world.inverted()
                for col in range(1,int(2*width)-1):
                    for row in range(5):
                        p=Vector((.125-width/2+col*.5+.25,-.125+end*(length/2+.05),.125-row*.5-.25))
                        hit=obj.ray_cast(inv@p,inv.to_3x3()@Vector((0,-end,0)),distance=.55)
                        assert not hit[0],(key,end,col,row)
            print('PASS',key,mode,lod,'end openings, 8 port profiles and smooth exterior')
