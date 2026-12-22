"""Blender 5. Build both bay sizes, rigid shutters, placement ghosts and icons."""
import bpy,sys,math
from pathlib import Path
from math import sin,cos
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).parent))
import sdk
W,G,D,Y,C,L,E='PaintedMetalColorable','PaintedMetalGrey','PaintedMetalDarker','PaintedMetalYellow','BrushedMetal','EmissiveWhite','EmissiveGreen'
colors={W:(.74,.8,.84),G:(.16,.23,.3),D:(.028,.047,.066),Y:(1,.54,.02),C:(.49,.57,.62),L:(.44,.95,1),E:(.23,1,.32)}
def icon(path,parts):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    for name,color in colors.items():
        mat=bpy.data.materials.new(name);mat.use_nodes=True
        mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*color,1)
    pts=[]
    for (v,f,m),x,z,y,t in parts:
        pts2=[(u*cos(t)-d*sin(t)+x,u*sin(t)+d*cos(t)-z,h+y) for u,d,h in v]
        pts.extend(pts2)
        mesh=bpy.data.meshes.new('Bay');mesh.from_pydata(pts2,[],f);mesh.update()
        ob=bpy.data.objects.new('Array',mesh);scene.collection.objects.link(ob)
        for name in colors:mesh.materials.append(bpy.data.materials[name])
        for tri,mat in zip(mesh.polygons,m):tri.material_index=list(colors).index(mat)
    scene.render.engine='CYCLES';scene.cycles.samples=3;scene.world=bpy.data.worlds.new('Studio')
    scene.world.color=(.6,.65,.72);scene.render.film_transparent=True
    scene.render.resolution_x=scene.render.resolution_y=200;scene.render.resolution_percentage=100
    bpy.ops.object.light_add(type='SUN');bpy.context.object.data.energy=3
    bpy.ops.object.camera_add();cam=scene.camera=bpy.context.object;cam.data.type='ORTHO'
    cam.rotation_euler=(.71,0,1.11)
    rot=cam.rotation_euler.to_matrix()
    bounds=list(zip(*(rot.transposed()@Vector(p) for p in pts)))
    center=Vector([(min(a)+max(a))/2 for a in bounds])
    cam.location=rot@(center+Vector((0,0,20)))
    cam.data.ortho_scale=1.08*max(max(a)-min(a) for a in bounds[:2])
    scene.render.filepath=str(path)
    bpy.ops.render.render(write_still=True);sdk.metadata(path)
    if '--previews' in sys.argv:
        scene.cycles.samples=5
        scene.render.resolution_x=1100;scene.render.resolution_y=900
        scene.render.filepath=str(Path(__file__).with_name(key+'.png'))
        bpy.ops.object.light_add(type='SUN')
        lamp=bpy.context.object;lamp.data.energy=4.2
        lamp.rotation_euler=Vector((1,-.45,-.61)).to_track_quat('-Z','Y').to_euler()
        bpy.ops.render.render(write_still=True)
        if fab:
            lamp.rotation_euler=Vector((-1,.32,-.45)).to_track_quat('-Z','Y').to_euler()
            cam.location=Vector((1.33,-.65,-.87))
            cam.rotation_euler=(Vector((-edge-.06,0,.1-depth/2))-cam.location).to_track_quat('-Z','Y').to_euler()
            cam.data.ortho_scale=3.7;cam.data.clip_start=1.4;scene.world.color=(1.3,1.3,1.3)
            scene.render.filepath=str(Path(__file__).with_name('ToolWallSmall.png' if small else 'ToolWall.png'))
            lamp.data.use_shadow=False
            lamp.data.energy=2.2
            bpy.ops.render.render(write_still=True)

def model(mode,lod):
    v=[];f=[];m=[]
    offset=0 if mode=='leaf' else .125
    def box(c,x,y,z,w,h,d,b=0):
        a=w/2;t=d/2
        ring=[(-a,-t),(a,-t),(a,t),(-a,t)]
        if b and not lod:
            assert b<min(a,t)
            ring=[(-a+b,-t),(a-b,-t),(a,-t+b),(a,t-b),(a-b,t),(-a+b,t),(-a,t-b),(-a,-t+b)]
        n=len(ring);k=len(v)
        for level in (y-h/2,y+h/2):
            for u,l in ring:v.append((offset+x+u,-offset-z-l,offset+level))
        def tri(i,j,l):
            f.append((k+i,k+j,k+l));m.append(c if lod<3 else G)
        for i in range(1,n-1):
            tri(0,i,i+1);tri(n,n+i+1,n+i)
        for i in range(n):
            j=(i+1)%n
            tri(i,n+i,n+j);tri(i,n+j,j)
    def tool(s,y,z,grind):
        # Each cartridge is recessed into the 0.5 m rail. Leave room behind
        # the motor for the slat track and keep the pit face completely clear.
        def body(c,x,u,v,w,h,d,b=0):
            box(c,s*(edge+x),y+u,z+v,w,h,d,b)
        def marking(c,x,u,h,w,d):
            k=len(v)
            for a,b in ((-1,-1),(1,-1),(1,1),(-1,1)):
                v.append((offset+s*(edge+x),-offset-z-h-b*d/2,offset+y+u+a*w/2))
            for t in [(0,1,2),(0,2,3)]:
                f.append(tuple(k+i for i in (t if s<0 else reversed(t))))
                m.append(c)
        def turn(layers,n=12,centre=(0,0),start=0,span=2*math.pi):
            # Profile runs from the back toward the engineer. Outward normals
            # are reversed on the opposing wall.
            full=span==2*math.pi
            count=n if full else n+1
            k=len(v)
            for x,r,_ in layers:
                for i in range(count):
                    a=start+i*span/n
                    v.append((offset+s*(edge+x),-offset-z-centre[1]-r*sin(a),offset+y+centre[0]+r*cos(a)))
            def tri(a,b,c,col):
                f.append(tuple(k+i for i in ((a,b,c) if s<0 else (a,c,b))))
                m.append(col)
            for j in range(len(layers)-1):
                for i in range(n):
                    a=j*count+i;b=j*count+(i+1)%count
                    col=layers[j][2]
                    tri(a,b,b+count,col);tri(a,b+count,a+count,col)
            end=(len(layers)-1)*count
            if full:
                for i in range(1,count-1):
                    tri(end,end+i,end+i+1,layers[-1][2])
            else:
                for i in range(1,len(layers)-1):
                    tri(0,i*count,(i+1)*count,D)
                    tri(n,(i+1)*count+n,i*count+n,D)
        def blade(t,points,c):
            # Machined face with a swept cutting edge and a dark root.
            k=len(v)
            for x in ((.063,.034) if c==C else (.058,.029)):
                for a,r in points:
                    v.append((offset+s*(edge+x),-offset-z-r*sin(a+t),offset+y+r*cos(a+t)))
            for a,b,d,col in ((4,5,6,c),(4,6,7,c),(0,1,5,G),(0,5,4,G),(1,2,6,C),(1,6,5,C),(2,3,7,G),(2,7,6,G),(3,0,4,D),(3,4,7,D)):
                f.append(tuple(k+i for i in ((a,b,d) if s<0 else (a,d,b))))
                m.append(col)
        body(G,.149,0,0,.048,.959,.97,.022)
        body(D,.119,0,0,.025,.835,.875)
        for j in (-1,1):
            body(C,.103,j*.348,j*.366,.03,.068,.064)
            marking(D,.086,j*.348,j*.366,.026,.028)
            for u in (-1,0,1):marking(G,.105,j*.341,-j*(.325+u*.037),.113,.018)
        if grind:
            # Recessed drive, swept carbide teeth, six spokes and a hex lock.
            turn([(.124,.314,G),(.082,.309,C),(.069,.287,D),(.069,.235,G),(.059,.223,G)],16)
            for i in range(12):
                blade(i*math.pi/6,[(0,.226),(.21,.307),(.46,.312),(.31,.226)],C)
            for i in range(6):
                blade(i*math.pi/3,[(0,.089),(.24,.241),(.47,.241),(.51,.089)],G)
            turn([(.061,.119,D),(.027,.106,C),(.022,.082,D)],10)
            turn([(.025,.06,C),(.009,.051,G)],6)
            # Safety guard encloses the upper third of the disc.
            turn([(.127,.381,G),(.031,.381,Y),(.012,.361,Y),(.012,.296,D),(.071,.296,D)],10,start=-1.28,span=2.56)
            body(D,.01,.328,0,.012,.034,.139)
            body(L,.005,.328,0,.007,.012,.089)
        else:
            # A rectangular twin torch cassette, paired feed lines, ceramic
            # collars and a central inspection lamp distinguish it from a disc.
            body(W,.092,0,0,.049,.652,.445,.021)
            for j in (-1,1):
                body(Y,.068,0,.205*j,.053,.56,.073,.015)
                body(D,.065,.163*j,0,.045,.251,.323,.019)
                turn([(.06,.127,G),(.041,.123,C),(.034,.107,Y),(.034,.079,D),(.022,.071,W),(.014,.052,D),(.014,.028,L),(.006,.019,L)],9,(.163*j,0))
                # Bent supply pipes and crimp ferrules
                turn([(.116,.364,G),(.062,.363,C),(.049,.346,C),(.06,.318,D),(.115,.314,D)],6,start=j*math.pi/2-.82,span=1.64)
                for k in (-1,1):
                    body(Y,.077,.242*k,j*.237,.066,.091,.103,.012)
                    body(C,.038,.242*k,j*.238,.028,.069,.074)
            body(D,.044,0,0,.046,.048,.354)
            body(L,.017,0,0,.014,.021,.274)
    def leaf(x,y):
        if fab:
            # A single folded section. No second inner sheet or coplanar tabs.
            if lod>=2:
                box(W,x,y,0,.124,.036,span-.006)
                return
            if mode=='leaf' and not lod and not small:
                # End wear plates sit in the central rib recess.
                for j in (-1,1):box(D,x,y-.013,j*(span/2-.23),.047,.004,.21)
            k=len(v)
            section=[(-.062,.018),(-.062,-.009),(-.052,-.016),(-.037,-.016),
                     (-.031,-.011),(.031,-.011),(.037,-.016),(.052,-.016),(.062,-.009),(.062,.018)]
            if lod:section=[(-.062,.018),(-.062,-.01),(-.048,-.016),(.048,-.016),(.062,-.01),(.062,.018)]
            count=len(section)
            for z in (-span/2+.003,span/2-.003):
                for u,h in section:v.append((offset+x+u,-offset-z,offset+y+h))
            def facet(a,b,c,col):
                f.append((k+a,k+b,k+c));m.append(col)
            for i in range(count):
                j=(i+1)%count
                col=W if i in (0,count-2,count-1) else G if lod or i in (1,4,7) else C
                facet(i,j,j+count,col);facet(i,j+count,i+count,col)
            # Triangulate each half from the nearest exterior corner.
            for side in (0,1):
                chain=list(range(count//2))+[count-1] if not side else list(range(count-1,count//2-2,-1))
                for i in range(1,len(chain)-1):
                    a,b,c=chain[0],chain[i],chain[i+1]
                    if side:b,c=c,b
                    facet(a,c,b,D);facet(count+a,count+b,count+c,D)
            return
        box(W,x,y,0,leafWidth,.094,span-.006,.01)
        if lod>=2:return
        # Paintable outer skin. Reinforcing ribs face the cabin.
        for i in range(-rows,rows+1):
            z=i*.998
            box(W,x,y+.051,z,leafWidth-.009,.010,.992,.012)
            box(G,x,y-.046,z,leafWidth-.149,.012,.961,.049)
            if not lod:
                box(W,x,y-.051,z,leafWidth-.235,.008,.857,.085)
                for k in (-1,1):
                    box(C,x+(halfLeaf-.089)*k,y-.051,z,.046,.009,.58,.012)
                    for j in (-1,1):
                        box(G,x+k*(halfLeaf-.059),y+.055,z+j*.435,.032,.002,.032,.009)
                        box(D,x+k*(halfLeaf-.059),y+.0556,z+j*.435,.015,.0008,.014,.004)
    if fab and lod>=3:
        for j in (-1,1):box(G,(edge+.25)*j,(.5-depth)/2,0,.5,.5+depth,length)
        # A one-piece lintel at each end. Keep the view through the pit
        # open even on distant LODs. Inner faces meet the solid rails.
        for end in (-1,1):
            box(G,0,.25,end*(span/2+.25),edge*2,.5,.5)
        if mode=='closed':box(G,0,.473,0,2*edge,.036,span-.006)
        if lod==4:
            # Retain the visible end faces of both posts. At distance
            # a top and bottom skin suffice for the span and lintels.
            keep=[i for i in range(len(f)) if (i<24 and (mode=='frame' or i%12 not in (0,1))) or (i>=24 and i%12<4)]
            f=[f[i] for i in keep];m=[G]*len(f)
    elif mode=='closed' and lod==4:
        box(W,0,(.5-depth)/2,0,2*edge+1,.5+depth,length)
    elif mode=='leaf':
        if not fab and lod==2:
            box(W,0,0,0,leafWidth,.09,span-.006)
            for j in (-1,1):box(G,j*(halfLeaf-.062),-.046,0,.08,.008,span-.21)
        else:leaf(0,0)
    else:
        for j in (-1,1):
            if mode=='closed':
                if fab:
                    for i in range(slats):leaf(j*(i+.5)*.125,.473)
                else:leaf(j*(halfLeaf+.001),.444)
            box(W,0,.25,j*(span/2+.25),edge*2,.5,.5,.007)
            if lod>=2 or (lod==1 and mode=='frame' and not fab):
                box(W,(edge+.25)*j,(.5-depth)/2,0,.50,.5+depth,length)
                if lod==1:box(G,(edge+.25)*j,.001,0,.14,.004,length-.2)
                continue
            # Fill both end returns up to the split between the apron and the door.
            for end in (() if fab else (-1,1)):
                box(W,j*(edge+.066),(.499-depth)/2,end*(span/2+.25),.134,depth+.499,.498,.004)
                box(G,j*(edge+.215),(.455-depth)/2,end*(span/2+.25),.187,depth+.455,.496,.009)
            if fab:
                # The track turns inside the concealed pocket below this lip.
                box(W,j*(edge+.062),.496,0,.124,.008,span-.004,.006)
                for end in (-1,1):
                    # 500 mm end posts close the ends of both tool rails.
                    col=end*(span/2+.25)
                    box(W,j*(edge+.171),.249-depth/2,col,.342,depth+.496,.494,.006)
                    if not lod:
                        box(G,j*(edge+.254),.125-depth/2,col+end*.238,.405,depth-.054,.023,.008)
                        box(W,j*(edge+.254),.125-depth/2,col+end*.242,.341,depth-.115,.016,.004)
                        for mark in (-1,1):
                            box(Y,j*(edge+.255),.125-depth/2+mark*(depth/2-.26),col+end*.247,.257,.047,.006)
            else:
                box(G,j*(edge+.066),.20,0,.132,.371,span+.006,.011)
                box(C,j*(edge+.096),.421,0,.059,.068,span-.001,.012)
            box(W,(edge+.418)*j,(.485-depth)/2,0,.158,.485+depth,length,.012)
            box(G,(edge+(.18 if fab else .105))*j,(-depth+.193)/2,0,.086,depth+.193,span if fab else length,.012)
            box(W,(edge+(.31 if fab else .313))*j,.492,0,.38 if fab else .374,.016,length,.008)
            if not fab:box(G,(edge+.246)*j,.28,0,.21,.42,length,.014)
            for k in (-1,1):
                x=(edge+.25)*j;z=(span/2-.25)*k
                box(D,x,.499,z,.217,.003,.309,.022)
                box(C,x,.501,z,.188,.002,.279,.015)
                box(D,x,.502,z,.152,.001,.233,.012)
                box(E,x,.503,z,.105,.002,.033)
                if fab:
                    box(D,j*(edge+.022),-.25,z,.042,.21,.27)
                    box(Y,j*(edge+.004),-.25,z,.008,.147,.156)
                    box(E,j*(edge+.001),-.25,z,.002,.054,.092)
            for index in range(-rows,rows+1):
                z=index*.99
                if not fab:
                    box(C,j*(edge+.144),.403,z,.052,.087,.614,.019)
                    if not lod:
                        for t in (-1,1):box(D,j*(edge+.148),.411,z+t*.301,.057,.085,.058,.011)
                    continue
                for row in range(depth):
                    if lod:box(D,j*(edge+.026),-.5-row,z,.044,.79,.83)
                    else:tool(j,-.5-row,z,(index+row+(j>0))%2==0)
            if fab:
                box(D,j*(edge+.49),.25-depth,.25,.014,.49,.49)
                for t in (-1,1):
                    box(Y,j*(edge+.498),.25-depth+t*.2,.25,.004,.024,.42)
                    box(Y,j*(edge+.498),.25-depth,.25+t*.2,.004,.38,.024)
                    box(C,j*(edge+.497),.25-depth+t*.09,.25,.003,.163,.35)
    if mode=='frame' and not fab and lod==3:
        # Keep both sides of the hollow opening even in the far impostor.
        keep=[i for i in range(len(f)) if i%12<8]
        f=[f[i] for i in keep];m=[G for i in keep]
    return v,f,m
def shape(cx,cy,cz,x,y,z,local=False):
    return ([0,0,0] if local else [.125]*3,[(cx+u*x/2,cy+k*y/2,cz+l*z/2) for k in (-1,1) for u,l in ((-1,1),(1,1),(1,-1),(-1,-1))])
from variants import generate
generate()
for key in ['BayDoor','FabricationBay','BayDoorSmall','FabricationBaySmall']:
    if '--only' in sys.argv and key!=sys.argv[sys.argv.index('--only')+1]:continue
    fab=key.startswith('FabricationBay')
    small=key.endswith('Small')
    edge,span=(1.,5) if small else (1.5,9)
    rows,slats=span//2,int(8*edge)
    length=span+1
    leafWidth=edge+.064
    halfLeaf=leafWidth/2
    depth=int(2*edge) if fab else 0
    folder=sdk.assets/key/'Geometry';folder.mkdir(exist_ok=True);sdk.metadata(folder)
    walls=[]
    for s in (-1,1):
        walls.append(shape(0,.25,s*(span/2+.25),2*edge,.5,.5))
        walls.append(shape(s*(edge+.25),(.5-depth)/2,0,.5,.5+depth,length))
    closed=[model('closed',i) for i in ((0,1,2,3,4) if fab else (0,1,2,4))]
    frame=[model('frame',i) for i in ((0,1,2,3,4) if fab else (0,1,3))]
    leaf=[model('leaf',i) for i in ((0,2) if fab else (0,1,3) if small else (0,1,2,3))]
    # A solid closed barrier remains until the moving assembly is installed.
    sdk.build(folder,key,closed,walls+[shape(0,.473 if fab else .444,0,2*edge,.036 if fab else .112,span)])
    sdk.build(folder,'Frame',frame,walls)
    sdk.build(folder,'Leaf',leaf,[shape(0,0,0,.124 if fab else leafWidth,.036 if fab else .112,span-.006,True)])
    icon(folder.parent/(key+'_Icon.png'),[(frame[0] if fab else closed[0],0,0,0,0)])
