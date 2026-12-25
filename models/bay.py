"""Blender 5. Build both bay sizes, rigid shutters, placement ghosts and icons."""
import bpy,sys,math
from pathlib import Path
from math import sin,cos
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).parent))
import sdk
from variants import beam_ports,dimensions,generate,side_port_z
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
        if fab and not short:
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
    def box(c,x,y,z,w,h,d,b=0,*,socket_end=0,outer=0):
        a=w/2;t=d/2
        ring=[(-a,-t),(a,-t),(a,t),(-a,t)]
        # The long, shallow returns on the compact rails would leave
        # sub-3 mm corner slivers with degenerate baked tangents.
        if b and not lod and not (small and d>6 and b<=.006):
            assert b<min(a,t)
            ring=[(-a+b,-t),(a-b,-t),(a,-t+b),(a,t-b),(a-b,t),(-a+b,t),(-a,t-b),(-a,-t+b)]
        n=len(ring);k=len(v)
        for level in (y-h/2,y+h/2):
            for u,l in ring:v.append((offset+x+u,-offset-z-l,offset+level))
        def tri(i,j,l):
            f.append((k+i,k+j,k+l));m.append(c if lod<3 else G)
        for i in range(1,n-1):
            if not socket_end:tri(0,i,i+1)
            tri(n,n+i+1,n+i)
        for i in range(n):
            # Beam sockets replace the underside and outward end, leaving the shutter face intact.
            if socket_end and i==1+socket_end:continue
            if outer and i==(1 if outer>0 else 3):continue
            j=(i+1)%n
            tri(i,n+i,n+j);tri(i,n+j,j)
    def socket(point):
        # Local u and t span a single 500 mm mounting cell. Every visible
        # surface replaces part of the wall, including the recessed liner.
        def loop(coords,h):
            k=len(v)
            for u,t in coords:
                assert abs(u)<=.25001 and abs(t)<=.25001 and -.022<=h<=0
                v.append(point(u,t,h))
            return k
        def ring(w,d,cut,h,x=0,t=0):
            a,b=w/2,d/2
            assert 0<cut<min(a,b)
            octagon=[(-a+cut,-b),(a-cut,-b),(a,-b+cut),(a,b-cut),
                     (a-cut,b),(-a+cut,b),(-a,b-cut),(-a,-b+cut)]
            return loop([(x+u,t+r) for u,r in octagon],h)
        def join(a,b,c):
            for i in range(8):
                j=(i+1)%8
                f.extend([(a+i,a+j,b+j),(a+i,b+j,b+i)])
                m.extend([c,c])
        def fill(a,c):
            for i in range(1,7):
                f.append((a,a+i,a+i+1));m.append(c)
        def plate(x,t,w,d,cut,base,h,b,c):
            # Tiny inset screws and stripes sit on the shutter skin. Keep their
            # silhouette and material without buried sidewalls at each detail.
            if not lod and w<.3:
                if w<.04:
                    k=len(v)
                    for a,l in ((-1,-1),(1,-1),(1,1),(-1,1)):
                        v.append(point(x+a*w/2,t+l*d/2,h))
                    f.extend([(k,k+1,k+2),(k,k+2,k+3)])
                    m.extend([c,c])
                else:fill(ring(w,d,cut,h,x,t),c)
                return
            lower=ring(w,d,cut,base,x,t)
            if not lod and w>.12 and h-base>b+.0003:
                shoulder=ring(w,d,cut,h-b,x,t)
                join(lower,shoulder,c)
                lower=shoulder
            cap=ring(w-2*b,d-2*b,cut-b*.5,h,x,t)
            join(lower,cap,c)
            fill(cap,c)
        rim=loop([(-.16,-.25),(.16,-.25),(.25,-.25),(.25,.25),
                  (.16,.25),(-.16,.25),(-.25,.25),(-.25,-.25)],0)
        # Gasket, machined steel bezel and safety lip. Keep 1 mm below
        # the contact plane so a mated port cannot share a visible face.
        profile=[(.490,.070,-.006,W),(.480,.066,-.003,C),(.462,.061,-.003,C),
                 (.452,.058,-.009,C),(.446,.057,-.009,D),(.438,.055,-.001,Y),
                 (.400,.044,-.001,Y),(.390,.041,-.006,Y),(.383,.039,-.0215,D)]
        if lod==1:profile=[(.490,.070,-.005,W),(.452,.058,-.005,C),(.439,.054,-.001,Y),
                           (.396,.044,-.001,Y),(.383,.039,-.0215,D)]
        if lod>=2:profile=[(.484,.068,-.004,W),(.446,.056,-.004,C),(.394,.045,-.004,Y),(.378,.040,-.0215,D)]
        for width,cut,h,c in profile:
            nxt=ring(width,width,cut,h)
            join(rim,nxt,c)
            rim=nxt
        fill(rim,D)
        for sign in (-1,1):
            plate(0,sign*.094,.372,.181,.035,-.0215,-.015,.003,G)
            if not lod:
                plate(0,sign*.126,.202,.052,.016,-.015,-.012,.0015,D)
                plate(0,sign*.126,.184,.034,.011,-.012,-.010,.0015,C)
                plate(0,sign*.034,.295,.062,.021,-.015,-.010,.003,D)
                for side in (-1,1):
                    plate(side*.141,sign*.105,.023,.023,.0067,-.015,-.010,.002,C)
                    plate(side*.141,sign*.105,.012,.012,.0035,-.010,-.009,.0007,D)
                    plate(side*.158,sign*.047,.031,.011,.003,-.015,-.012,.001,C)
            elif lod==1:
                plate(0,sign*.126,.186,.036,.011,-.015,-.010,.002,C)
            plate(0,sign*.031,.269,.043,.014,-.015 if lod else -.010,-.002,.004,Y)
    def panel(point,a,b,c,d):
        k=len(v)
        v.extend(point(u,t,0) for u,t in ((a,c),(b,c),(b,d),(a,d)))
        f.extend([(k,k+1,k+2),(k,k+2,k+3)])
        m.extend([W,W])
    def crossbeam(end):
        box(W,0,.25,end*(span+beam)/2,edge*2,.5,beam,socket_end=end)
        for _,(y,z),(ny,nz) in beam_ports(end,span,beam):
            def point(u,t,h):
                return (offset+u,-offset-z+ny*t-nz*h,offset+y+nz*t+ny*h)
            panel(point,-edge,-.25,-.25,.25)
            panel(point,.25,edge,-.25,.25)
            socket(point)
    def sidewall(j):
        def point(u,t,h):
            return (offset+j*(edge+rail+h),-offset+j*u,offset+t)
        half=length/2
        panel(point,-half,half,.5-depth,0)
        for y in (.25-depth,.25):
            center=-j*port_z
            panel(point,-half+.5,center-.25,y-.25,y+.25)
            panel(point,center+.25,half-.5,y-.25,y+.25)
            for x in (-half+.25,center,half-.25):
                socket(lambda u,t,h:point(x+u,y+t,h))
    def tool(s,y,z,grind):
        # Shorten the cartridges along their local depth axis only. The
        # blades, torch heads and recessed panels retain their face dimensions.
        first=len(v)
        def body(c,x,u,v,w,h,d,b=0):
            # Shallow backs and feed clamps sit behind the machined faces.
            box(c,s*(edge+x),y+u,z+v,w,h,d,b if w>.046 and .12<d<.5 else 0)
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
            turn([(.124,.314,G),(.082,.309,C),(.069,.287,D),(.069,.235,G),(.059,.223,G)],12)
            for i in range(12):
                blade(i*math.pi/6,[(0,.226),(.21,.307),(.46,.312),(.31,.226)],C)
            for i in range(6):
                blade(i*math.pi/3,[(0,.089),(.24,.241),(.47,.241),(.51,.089)],G)
            turn([(.061,.119,D),(.027,.106,C),(.022,.082,D)],8)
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
                turn([(.06,.127,G),(.041,.123,C),(.034,.107,Y),(.034,.079,D),(.022,.071,W),(.014,.052,D),(.014,.028,L),(.006,.019,L)],8,(.163*j,0))
                # Bent supply pipes and crimp ferrules
                turn([(.116,.364,G),(.062,.363,C),(.049,.346,C),(.06,.318,D),(.115,.314,D)],6,start=j*math.pi/2-.82,span=1.64)
                for k in (-1,1):
                    body(Y,.077,.242*k,j*.237,.066,.091,.103,.012)
                    body(C,.038,.242*k,j*.238,.028,.069,.074)
            body(D,.044,0,0,.046,.048,.354)
            body(L,.017,0,0,.014,.021,.274)
        for i in range(first,len(v)):
            x,a,b=v[i]
            inset=(s*(x-offset)-edge)*.8*scale
            assert 0<=inset<=.14
            v[i]=(offset+s*(edge+inset),-offset-z+(a+offset+z)*tile,offset+y+(b-offset-y)*depth/3)
    def slim_rail(j):
        first=len(v)
        # The large 180 mm bend sweeps to X +207.5 mm and Y 489.5 mm.
        # Straight storage runs from X +162 to +198 behind the tool tray.
        if fab:
            box(W,j*(edge+.233),(.492-depth)/2,0,.034,depth+.492,length,outer=j)
            box(G,j*(edge+.142),(.117-depth)/2,0,.02,depth+.117,span)
            box(W,j*(edge+.125),.496,0,.25,.008,length,outer=j)
            box(C,j*(edge+.066),.113,0,.132,.014,span,.004)
            box(G,j*(edge+.017),.049,0,.034,.111,span,.005)
            for end in (-1,1):
                col=end*(span+beam)/2
                box(W,j*(edge+.108),(.492-depth)/2,col,.216,depth+.492,beam-.014,.005)
                if not lod:
                    box(G,j*(edge+.113),.125-depth/2,col+end*(beam/2-.006),.182,depth-.054,.006,.002)
                    for mark in (-1,1):
                        box(Y,j*(edge+.113),.125-depth/2+mark*(depth/2-.26),col+end*(beam/2-.002),.132,.047,.003)
        else:
            # The open hinge occupies the inner 121 mm above the sill.
            box(W,j*(edge+.191),.25,0,.118,.5,length,.006)
            box(G,j*(edge+.066),.19,0,.132,.38,length,.006)
            box(C,j*(edge+.068),.383,0,.112,.006,span,.004)
            for i in range(-rows,rows+1):
                box(C,j*(edge+.136),.436,i*tile,.018,.094,.616*tile,.005)
        for k in (-1,1):
            x=j*(edge+.1875);z=(length/2-.75)*k
            box(D,x,.499,z,.103,.003,.309,.012)
            box(C,x,.501,z,.084,.002,.279,.012)
            box(D,x,.502,z,.065,.001,.233,.009)
            box(E,x,.503,z,.042,.002,.033)
        # Compact jamb cross-section scales with the narrow wall.
        if small:
            for i in range(first,len(v)):
                x,a,b=v[i]
                v[i]=(offset+j*(edge+(j*(x-offset)-edge)*scale),a,b)
    def leaf(x,y):
        first=len(v)
        leaf_detail(x,y)
        if small:
            for i in range(first,len(v)):
                u,a,b=v[i]
                if fab:u=offset+x+(u-offset-x)*(pitch-.001)/.124
                v[i]=(u,a,offset+y+(b-offset-y)*scale)
    def leaf_detail(x,y):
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
            z=i*tile*.998
            box(W,x,y+.051,z,leafWidth-.009,.010,.992*tile,.012)
            box(G,x,y-.046,z,leafWidth-.149,.012,.961*tile,.049)
            if not lod:
                box(W,x,y-.051,z,leafWidth-.235,.008,.857*tile,.085)
                for k in (-1,1):
                    box(C,x+(halfLeaf-.089)*k,y-.051,z,.046,.009,.58*tile,.012)
                    for j in (-1,1):
                        box(G,x+k*(halfLeaf-.059),y+.055,z+j*.435*tile,.032,.002,.032,.009)
                        box(D,x+k*(halfLeaf-.059),y+.0556,z+j*.435*tile,.015,.0008,.014,.004)
    if fab and lod>=3:
        for j in (-1,1):box(G,(edge+rail/2)*j,(.5-depth)/2,0,rail,.5+depth,length)
        # A one-piece lintel at each end. Keep the view through the pit
        # open even on distant LODs. Inner faces meet the solid rails.
        for end in (-1,1):
            box(G,0,.25,end*(span+beam)/2,edge*2,.5,beam)
        if mode=='closed':box(G,0,closed_y,0,2*edge,.036*scale,span-.006)
        if lod==4:
            # Retain the visible end faces of both posts. At distance
            # a top and bottom skin suffice for the span and lintels.
            keep=[i for i in range(len(f)) if (i<24 and (mode=='frame' or i%12 not in (0,1))) or (i>=24 and i%12<4)]
            f=[f[i] for i in keep];m=[G]*len(f)
    elif mode=='closed' and lod==4:
        box(W,0,(.5-depth)/2,0,2*(edge+rail),.5+depth,length)
    elif mode=='leaf':
        if not fab and lod==2:
            box(W,0,0,0,leafWidth,.09*scale,span-.006)
            for j in (-1,1):box(G,j*(halfLeaf-.062),-.046*scale,0,.08,.008*scale,span-.21)
        else:leaf(0,0)
    else:
        for j in (-1,1):
            if mode=='closed':
                if fab:
                    for i in range(slats):leaf(j*(i+.5)*pitch,closed_y)
                else:leaf(j*(halfLeaf+.001*scale),closed_y)
            if fab:crossbeam(j)
            else:box(W,0,.25,j*(span+beam)/2,edge*2,.5,beam,.007)
            if fab:sidewall(j)
            if lod>=2 or (lod==1 and mode=='frame' and not fab):
                box(W,(edge+rail/2)*j,(.5-depth)/2,0,rail,.5+depth,length,outer=j if fab else 0)
                if lod==1:box(G,(edge+rail/2)*j,.001,0,.14,.004,length-.2)
                continue
            slim_rail(j)
            if not fab:continue
            for k in (-1,1):
                z=(length/2-.75)*k
                box(D,j*(edge+.022),-.25,z,.042,.21,.27)
                box(Y,j*(edge+.004),-.25,z,.008,.147,.156)
                box(E,j*(edge+.001),-.25,z,.002,.054,.092)
            for index in range(-rows,rows+1):
                z=index*tile*.99
                for row in range(3):
                    y=-(row+.5)*depth/3
                    if lod:box(D,j*(edge+.026),y,z,.044,.79*tile,.83*tile)
                    else:tool(j,y,z,(index+row+(j>0))%2==0)
    if fab and mode!='leaf' and lod<4:
        # Additional jamb width is confined to the last 500 mm at each
        # end. Never narrow the long tool walls or the shutter aperture.
        for x,y,z,w,h,d in returns:
            if lod>=3:
                box(W,x,y,z,w,h,d)
                continue
            # Replace the inner face, leaving the full 0.5 m post for mounting.
            normal=-1 if x>0 else 1
            box(W,x,y,z,w,h,d,outer=normal)
            def post(u,t,r):
                return (offset+x+normal*(w/2+r),-offset-z+normal*u,offset-depth+.25+t)
            panel(post,-.25,.25,.25,depth-.25)
            socket(post)
    if mode=='frame' and not fab and lod==3:
        # Keep both sides of the hollow opening even in the far impostor.
        keep=[i for i in range(len(f)) if i%12<8]
        f=[f[i] for i in keep];m=[G for i in keep]
    return v,f,m
def shape(cx,cy,cz,x,y,z,local=False):
    return ([0,0,0] if local else [.125]*3,[(cx+u*x/2,cy+k*y/2,cz+l*z/2) for k in (-1,1) for u,l in ((-1,1),(1,1),(1,-1),(-1,-1))])
generate()
for key in [base+length_tag+size_tag for length_tag in ('','Short')
            for size_tag in ('','Small') for base in ('BayDoor','FabricationBay')]:
    short='Short' in key
    if '--short-only' in sys.argv and not short:continue
    if '--only' in sys.argv and key!=sys.argv[sys.argv.index('--only')+1]:continue
    fab=key.startswith('FabricationBay')
    if '--fabrication-only' in sys.argv and not fab:continue
    small=key.endswith('Small')
    width,span,rail,beam,pit=dimensions(small,short)
    edge=width/2
    scale=rail/.25
    port_z=side_port_z(span,beam)
    closed_y=.462 if fab else .5-.056*scale
    slats=11 if small else 12
    pitch=edge/slats
    rows=round((span-1)/2)
    tile=span/(2*rows+1)
    length=span+2*beam
    leafWidth=edge+.064*scale
    halfLeaf=leafWidth/2
    depth=pit if fab else 0
    folder=sdk.assets/key/'Geometry';folder.mkdir(exist_ok=True);sdk.metadata(folder)
    walls=[]
    returns=[]
    for s in (-1,1):
        walls.append(shape(0,.25,s*(span+beam)/2,2*edge,.5,beam))
        walls.append(shape(s*(edge+rail/2),(.5-depth)/2,0,rail,.5+depth,length))
        if fab:
            z=s*(span+beam)/2
            half_end=edge+rail-beam
            for side in (-1,1):
                returns.append((side*(edge+half_end)/2,-depth/2,z,edge-half_end,depth,beam))
    walls.extend(shape(*part) for part in returns)
    closed=[model('closed',i) for i in ((0,1,2,3,4) if fab else (0,1,2,4))]
    frame=[model('frame',i) for i in ((0,1,2,3,4) if fab else (0,1,3))]
    # The shortest outward panel falls into the SDK's three-level size class.
    leaf_levels=(0,2) if fab else (0,1,3) if short and small else (0,1,2,3)
    leaf=[model('leaf',i) for i in leaf_levels]
    # A solid closed barrier remains until the moving assembly is installed.
    sdk.build(folder,key,closed,walls+[shape(0,closed_y,0,2*edge,(.036 if fab else .112)*scale,span)])
    sdk.build(folder,'Frame',frame,walls)
    sdk.build(folder,'Leaf',leaf,[shape(0,0,0,pitch-.001 if fab else leafWidth,(.036 if fab else .112)*scale,span-.006,True)])
    icon(folder.parent/(key+'_Icon.png'),[(frame[0] if fab else closed[0],0,0,0,0)])
