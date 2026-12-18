"""Generate the five editable flight decks and Unity's single-surface FBX files.
Run with Blender --background --factory-startup --python-exit-code 1 --python Art/Bridge/flight_deck.py
"""
from math import pi, radians, sin, cos
from pathlib import Path
import bpy
from mathutils import Vector as V

root = Path(__file__).resolve().parents[2]
out = root / "Assets/RiftRivet/Resources/Cabins"
out.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
# Work in pilot coordinates, +Z forward, Y up. Blender looks down -Y.
X, Y, Z = map(V, [(1,0,0), (0,1,0), (0,0,1)])
def blender(p):
    return (-p.x, -p.z, p.y)

rubber, seam, graphite, blue, alloy, steel = 0x080f19, 0x111d2d, 0x233445, 0x334b60, 0x546c7e, 0x8ea6ae
ceramic, orange, ember, amber, ice = 0xd8cab0, 0xe46129, 0x893418, 0xffb547, 0x8bfeff
colors = [0x46eaff, 0x48ffbc, 0x93afff, 0xffa346, 0xffdf89]
armour = [0x435e71, 0x386269, 0x506188, 0x784d47, 0x9b9e9b]
def rgb(c, gain=1):
    return tuple(min(1, ((c >> i)&255)*gain/255) for i in (16,8,0))+(1,)

mat = bpy.data.materials.new("FlightDeck")
if bpy.app.version < (5,0,0):
    mat.use_nodes = True
nodes = mat.node_tree.nodes
attr = nodes.new("ShaderNodeVertexColor")
attr.layer_name = "Enamel"
attr.location = (-550,310)
bsdf = nodes.get("Principled BSDF")
mat.node_tree.links.new(attr.outputs["Color"],bsdf.inputs["Base Color"])
bsdf.inputs["Metallic"].default_value = .42
bsdf.inputs["Roughness"].default_value = .37

class Surface:
    def __init__(self):
        self.points, self.ids, self.faces, self.colors, self.uv = [], {}, [], [], []
    def face(self, pts, cols, uv, invert):
        order = range(len(pts)-1,-1,-1) if invert else range(len(pts))
        indices = []
        for i in order:
            key = blender(pts[i])
            if key not in self.ids:
                self.ids[key] = len(self.points)
                self.points.append(key)
            indices.append(self.ids[key])
            self.colors.append(cols[i])
            self.uv.append(uv[i] if uv else (0,0))
        self.faces.append(indices)
    def object(self, name, collection):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.points, [], self.faces)
        mesh.update()
        assert not mesh.validate(), name
        tint = mesh.color_attributes.new(name="Enamel",type='BYTE_COLOR',domain='CORNER')
        for loop, col in zip(tint.data,self.colors):
            loop.color_srgb = col
        layer = mesh.uv_layers.new(name="Instruments")
        for loop, uv in zip(layer.data,self.uv):
            loop.uv = uv
        mesh.materials.append(mat)
        obj = bpy.data.objects.new(name,mesh)
        collection.objects.link(obj)
        return obj

def group(name):
    global part
    part = Surface()
    parts[name] = part

def rect(w,h,cut=0):
    x,y = w*.5,h*.5
    if not cut:
        return [(-x,-y),(x,-y),(x,y),(-x,y)]
    b = min(cut,x*.85,y*.85)
    return [(-x+b,-y),(x-b,-y),(x,-y+b),(x,y-b),(x-b,y),(-x+b,y),(-x,y-b),(-x,-y+b)]

def circle(radius, n):
    return [(radius*cos(2*pi*j/n),radius*sin(2*pi*j/n)) for j in range(n)]

class Plane:
    def __init__(self, p, u=X, v=Y, d=Z):
        self.p, self.u, self.v, self.d = V(p),u,v,d
        self.flip = u.cross(v).dot(d)<0
    def at(self,x,y,z=0):
        return self.p+self.u*x+self.v*y+self.d*z
    def face(self, pts, tint, uv=None):
        part.face(pts,tint,uv,self.flip)
        merged.face(pts,tint,uv,self.flip)
    def sheet(self,x,y,z,shape,col,mode=0,gradient=.0):
        h = max(abs(b) for a,b in shape)
        uv = [(4*mode+a/h,b/h) for a,b in shape] if mode else None
        self.face([self.at(x+a,y+b,z) for a,b in shape],
                  [rgb(col,1+gradient*b/h) for a,b in shape],uv)
    def band(self,x,y,z,inner,outer,dz,col,contrast=.0):
        for i in range(len(inner)):
            j = (i+1)%len(inner)
            a,b = outer[i]
            c,d = outer[j]
            glow = (a+c)*-.16+(b+d)*.46
            f = 1+contrast*glow/max(.001,abs(a+c),abs(b+d))
            self.face([self.at(x+u,y+v,z+t) for (u,v),t in
                       [(inner[i],0),(outer[i],dz),(outer[j],dz),(inner[j],0)]],
                      [rgb(col,f),rgb(col,f*.86),rgb(col,f*.86),rgb(col,f)])
    def plate(self,x,y,z,w,h,col,depth=0,cut=0,bevel=0,lip=steel):
        shape = rect(w,h,cut)
        b = min(bevel,w*.21,h*.21)
        front = rect(w-2*b,h-2*b,cut*.86) if b else shape
        self.sheet(x,y,z,front,col,gradient=.12 if depth else 0)
        if b:
            self.band(x,y,z,front,shape,b,lip,.96)
        if depth>b:
            self.band(x,y,z+b,shape,shape,depth-b,seam,.55)
    def bezel(self,x,y,z,r,mode):
        # Machined annulus with a recessed lens. The speed and compass faces stay live.
        n = 24
        for a,b,za,zb,c in [(.85,.89,0,-.008,rubber),(.89,.94,-.008,-.008,steel),
                            (.94,1,-.008,.001,alloy),(1,1,.001,.022,graphite)]:
            self.band(x,y,z+za,circle(a*r,n),circle(b*r,n),zb-za,c,.97)
        self.sheet(x,y,z,circle(.85*r,n),ice if mode==1 else accent,mode)
        for i in range(8):
            a = (i+.5)*pi/4
            self.sheet(x+.917*r*cos(a),y+.917*r*sin(a),z-.009,circle(.0032,6),rubber)
    def stripe(self,x,y,z,width,height,count,col):
        # Flush inlaid warning chevrons.
        for j in range(count):
            k = width/count
            a = k*.26
            self.sheet(x-width/2+(j+.5)*k,y,z,[(-a,-height/2),(a,-height/2),
                (a+height*.42,height/2),(-a+height*.42,height/2)],col)
    def stencil(self,x,y,z,digit,col):
        segments = ("abcdef","bc","abdeg","abcdg","bcfg","acdfg")
        for name,u,v,horizontal in [('a',0,1,1),('b',.5,.5,0),('c',.5,-.5,0),
                                    ('d',0,-1,1),('e',-.5,-.5,0),('f',-.5,.5,0),('g',0,0,1)]:
            if name in segments[digit]:
                self.plate(x+.121*u,y+.121*v,z,.104 if horizontal else .02,.02 if horizontal else .104,col)
    def grille(self,x,y,z,w,h,count):
        self.plate(x,y,z,w,h,rubber,cut=.008)
        spacing = h/(count+1)
        for i in range(count):
            v = y-h/2+(i+1)*spacing
            self.plate(x,v,z-.001,w-.012,spacing*.56,graphite)
            self.plate(x,v+spacing*.23,z-.002,w-.012,.002,alloy)

def pod(p,side,angle,tilt):
    a,b = radians(angle),radians(tilt)
    return Plane(p,V((side*cos(a),0,-sin(a))),V((side*sin(a)*sin(b),cos(b),cos(a)*sin(b))),
                 V((side*sin(a)*cos(b),-sin(b),cos(a)*cos(b))))

def beam(a,b,w,depth,col,light=None,back=Z):
    v = (V(b)-V(a)).normalized()
    u = v.cross(back).normalized()
    panel = Plane((V(a)+V(b))*.5,u,v,u.cross(v))
    h = (V(b)-V(a)).length+w*.22
    panel.plate(0,0,0,w,h,col,depth,w*.13,min(w*.13,.013),alloy)
    if light:
        panel.plate(0,0,-.001,w*.55,h*.96,rubber,cut=.009)
        panel.plate(-w*.13,0,-.002,w*.07,h*.9,light)
        panel.plate(w*.1,0,-.002,w*.13,h*.84,graphite)
    return panel

def dashboard():
    group("Console spine")
    waist = Plane((0,-.80,1.43))
    waist.plate(0,0,0,2.51,1.01,seam,.11,.095)
    waist.plate(0,.484,-.038,2.2,.046,graphite,.063,.012,.007,blue)
    spine = pod((0,-.526,1.115),1,0,28)
    spine.plate(0,-.12,.012,.79,.685,graphite,.36,.075,.018,shell)
    spine.plate(0,.138,-.012,.68,.15,seam,.062,.029,.009,alloy)
    spine.plate(0,.167,-.014,.552,.048,rubber,cut=.018)
    for side in (-1,1):
        spine.plate(.219*side,.168,-.015,.088,.006,accent)
        spine.stripe(.237*side,.105,-.014,.101,.022,6,amber)
        spine.plate(.308*side,-.134,-.01,.075,.364,shell,.048,.022,.008)
        spine.plate(.308*side,-.085,-.012,.017,.190,seam)
    spine.grille(0,-.237,-.002,.448,.146,8)
    spine.plate(0,-.066,-.002,.506,.156,rubber,cut=.021)
    for i in range(9):
        spine.plate((i-4)*.053,-.058,-.005,.04,.098,blue if i%3 else alloy,.009,.004)
        spine.plate((i-4)*.053,-.026,-.007,.023,.009,amber if i%3==0 else accent)

    for side in (-1,1):
        group("Port instruments" if side<0 else "Starboard instruments")
        def p(x,y,z): return V((side*x,y,z))
        # Recess behind the existing floating controls, with a stepped inner reveal.
        fascia = Plane(p(.609,-.116,1.083),X*side)
        fascia.plate(.05,-.025,.036,.524,.53,graphite,.103,.078,.018,shell)
        fascia.plate(.015,-.002,.0,.433,.466,shell,.071,.049,.011,alloy)
        fascia.plate(0,.024,-.004,.379,.36,seam,cut=.028)
        fascia.plate(-.176,.004,-.006,.006,.233,accent)
        fascia.plate(.19,.008,-.008,.019,.134,rubber)
        for i in range(5):
            fascia.plate(.19,.05-.022*i,-.009,.011,.012,amber if i==0 else steel)
        a = [12,17,15,20,18][rank]
        dash = pod(p(.533,-.445,1.054),side,a,17)
        dash.plate(.024,-.031,.027,.662,.411,graphite,.331,.063,.019,shell)
        dash.plate(.021,.0,0,.603,.333,shell,.086,.051,.014,alloy)
        dash.plate(.017,.0,-.009,.537,.291,rubber,.022,.035,.007,graphite)
        dash.plate(.015,.0,-.012,.509,.268,graphite,cut=.029)
        dial = [-.056,.091,-.088,.087,-.057][rank]
        bank = .157 if dial<0 else -.129
        r = [.111,.108,.101,.115,.117][rank]
        dash.plate(dial,0,-.016,.263,.259,seam,cut=.046)
        dash.bezel(dial,0,-.038,r,1 if side<0 else 2)
        dash.plate(bank,.006,-.018,.127,.238,seam,cut=.012)
        dash.plate(bank,.093,-.02,.103,.026,rubber)
        dash.stripe(bank-.004,.093,-.021,.088,.016,6,amber)
        # Calibrated switch bank, separate guards and ceramic toggle caps.
        for k in range(4+rank):
            v = .052-k*.146/(3+rank)
            dash.plate(bank,v,-.021,.105,.019,rubber)
            dash.plate(bank-.035,v,-.023,.021,.011,accent if k<3 else amber)
            dash.plate(bank+.015,v,-.026,.052,.012,steel if k%3 else orange,.009)
        for dx in [-.224,.251]:
            for dy in [-.107,.107]:
                dash.sheet(dx,dy,-.014,circle(.007,8),alloy)
                dash.sheet(dx,dy,-.015,circle(.004,6),rubber)
        dash.plate(.025,.153,-.002,.302,.009,seam)
        dash.plate(.026,.153,-.003,.241,.004,accent)
        if rank in [2,4]:
            dash.plate(-.236,0,-.021,.035,.175,shell,.017,.009,.003)
            dash.plate(-.236,0,-.022,.007,.129,amber)
        # Safety grip and structural bracket at the far end of each console.
        brace = pod(p(.997,-.345,.963),side,44,16)
        brace.plate(0,0,.011,.217,.47,seam,.24,.038,.01,alloy)
        brace.plate(0,0,0,.18,.393,blue,.035,.03,.008)
        brace.grille(0,.093,-.002,.126,.126,6)
        brace.plate(0,-.064,-.015,.149,.136,rubber,.028,.018,.005,alloy)
        if rank>=2:
            brace.bezel(0,-.064,-.039,.061,2 if side<0 else 1)
        else:
            for i in range(3):
                brace.plate(-.042+.042*i,-.062,-.026,.03,.083,orange if i==1 else alloy,.02,.005,.003)
        for y in [.106,-.124]:
            dash.plate(.307,y,-.047,.057,.059,ember,.105,.012,.009,orange)
        dash.plate(.307,-.009,-.066,.037,.259,orange,.041,.012,.007,amber)
        dash.plate(.307,-.009,-.072,.042,.132,graphite,.04,.008,.005,alloy)
        for i in range(6):
            dash.plate(.307,.041-i*.02,-.073,.032,.005,seam)

def canopy():
    group("Windscreen lintel")
    header = Plane((0,.647,1.189))
    header.plate(0,0,0,2.04,.137,graphite,.18,.042,.016,alloy)
    header.plate(0,-.002,-.017,1.58,.095,shell,.04,.031,.01,steel)
    header.plate(0,-.017,-.019,1.428,.038,seam,cut=.01)
    header.plate(0,-.017,-.021,.54,.006,accent)
    for side in (-1,1):
        group("Port canopy" if side<0 else "Starboard canopy")
        def p(x,y,z): return V((side*x,y,z))
        x = [.844,.94,.893,.962,.917][rank]
        knee = p(x,[.11,.18,.21,.242,.13][rank],1.052)
        root = p(.929,-.31,1.098)
        crown = p([.755,.835,.792,.762,.705][rank],.632,1.173)
        w = .104+.009*rank
        beam(root,knee,w,.138,shell,accent)
        beam(knee,crown,w+.022,.142,shell,accent)
        beam(crown,p(1.117,.677,-.38),.135,.123,alloy,accent,Y)
        beam(p(.195,-.355,1.24),p(1.18,-.171,1.11),.083,.199,blue,accent)
        pivot = Plane(knee-Z*.037,X*side)
        pivot.plate(0,0,0,.159,.184,graphite,.121,.03,.01,steel)
        pivot.plate(0,0,-.003,.127,.139,shell,cut=.025)
        pivot.plate(0,.004,-.005,.099,.089,seam,cut=.019)
        pivot.sheet(0,.004,-.007,circle(.038,12),alloy)
        pivot.sheet(0,.004,-.009,circle(.027,8),rubber)
        pivot.sheet(0,.004,-.011,circle(.016,6),orange)
        for j in range(rank+1):
            pivot.plate((j-rank*.5)*.018,-.056,-.006,.01,.014,accent)
        foot = Plane(p(.885,-.123,1.039),side*X)
        foot.plate(0,0,.016,.211,.267,graphite,.159,.034,.014,alloy)
        foot.plate(-.012,.005,.012,.164,.222,shell,cut=.019)
        foot.grille(-.012,-.026,.011,.128,.121,6)
        foot.stripe(-.016,.067,.01,.113,.024,6,amber)
        if rank>=1:
            beam(knee+p(.078,.007,.031),p(1.144,.609,.54),.078,.115,graphite,None,side*X)
        if rank in [2,3,4]:
            beam(p(.874,.217,1.15),p(.469 if rank==4 else .603,.622,1.173),.054,.102,shell,amber)
        if rank>=3:
            beam(p(.981,-.16,1.112),p(1.151,.306,.54),.091,.115,blue,None,side*X)
        # Chamfered shoulder pods with a recessed eight-lamp annunciator.
        a = radians([16,7,21,12,24][rank])
        rack = Plane(p(.869,.475,1.011),V((side*cos(a),sin(a),0)),V((-side*sin(a),cos(a),0)))
        rack.plate(0,0,0,.288,.151,shell,.192,.035,.012,alloy)
        rack.plate(-.005,0,-.003,.241,.099,rubber,cut=.016)
        for j in range(8):
            rack.plate(-.096+.026*j,0,-.006,.015,.055,accent if j<5 else (amber if j<7 else orange))
        if rank==4:
            pivot.plate(0,.004,-.023,.179,.179,graphite,.03,.032,.009)
            pivot.bezel(0,.004,-.045,.075,2)

def interior():
    group("Airlock")
    rear = Plane((0,-.135,-1.397),-X,Y,-Z)
    rear.plate(0,0,0,2.54,2.09,graphite,.108)
    rear.plate(0,-.046,-.015,1.476,1.943,blue,.073,.18,.036,alloy)
    rear.plate(0,-.053,-.025,1.31,1.865,rubber,cut=.161)
    rear.plate(0,.774,-.054,.759,.131,graphite,.045,.031,.01)
    rear.plate(0,.774,-.055,.648,.049,accent,cut=.017)
    rear.stripe(-.011,-.916,-.028,.981,.065,17,amber)
    for side in (-1,1):
        x = .276*side
        rear.plate(x,-.098,-.049,.536,1.52,shell,.049,.065,.015)
        rear.plate(x,.281,-.057,.413,.553,seam,cut=.081)
        rear.plate(x,.281,-.059,.345,.484,blue,cut=.054)
        rear.plate(x,.281,-.061,.26,.392,graphite,cut=.026)
        rear.stencil(x,.281,-.064,0 if side<0 else rank+1,ceramic)
        for dx in (-.185,.185):
            for dy in (-.237,.237):
                rear.sheet(x+dx,.281+dy,-.062,circle(.009,6),alloy)
        rear.plate(.054*side,-.102,-.061,.012,.931,accent)
        rear.grille(x,-.604,-.061,.37,.215,7)
        rear.plate(x,-.194,-.079,.192,.17,orange,.031,.021,.008)
        rear.plate(x,-.194,-.081,.142,.061,rubber)
        rear.plate(x,-.194,-.101,.109,.029,alloy,.036,.009)
        rear.plate(.894*side,.02,-.067,.276,1.685,seam,.112,.051,.016)
        for j in range(4):
            rear.grille(.894*side,-.507+.367*j,-.071,.193,.271,6)
    group("Keel and roof")
    floor = Plane((0,-1.117,0),X,Z,-Y)
    roof = Plane((0,.902,-.314),X,Z,Y)
    floor.plate(0,0,0,2.58,3.185,seam,.137)
    roof.plate(0,0,0,2.55,2.301,graphite,.095)
    roof.plate(0,0,-.096,.638,2.091,shell,.158,.08,.019)
    roof.plate(0,0,-.1,.498,1.95,seam,cut=.07)
    for j in range(4):
        roof.grille(0,-.684+.46*j,-.101,.286,.34,6)
    for s in (-1,1):
        for j in range(6):
            floor.plate(.562*s,-1.147+.464*j,-.017,1.086,.444,blue,.042,.024,.009,alloy)
            floor.plate(.528*s,-1.147+.464*j,-.019,.015,.352,amber)
            floor.plate(.312*s,-1.147+.464*j,-.019,.207,.056,graphite)
            for k in (-1,1):
                floor.plate(.298*s,-1.147+.464*j+.14*k,-.019,.386,.015,graphite)
                floor.plate(.298*s,-1.147+.464*j+.14*k+.005,-.02,.386,.004,alloy)
            floor.stripe(.755*s,-1.147+.464*j,-.019,.248,.061,6,graphite)
        roof.plate(.221*s,0,-.102,.022,1.693,ice)
        beam((.414*s,.864,.426),(.414*s,.629,1.263),.093,.103,shell,accent,Y)
    for s in (-1,1):
        group("Port bulkhead" if s<0 else "Starboard bulkhead")
        wall = Plane((1.214*s,0,0),Z*s,Y,X*s)
        wall.plate(0,-.675,0,3.14,1.048,graphite,.102)
        wall.plate(-.941*s,.301,0,1.049,1.239,blue,.12)
        wall.plate(.05,.762,0,3.04,.335,shell,.13)
        wall.plate(-.19*s,-.641,-.21,1.90,.416,blue,.33,.103,.02)
        wall.plate(-.867*s,.24,-.026,.551,.586,graphite,.074,.042,.008)
        wall.grille(-.867*s,.24,-.027,.442,.451,10)
        for j in range(3):
            wall.plate((-.866+j*.51)*s,-.651,-.223,.466,.297,graphite,cut=.051)
            wall.plate((-.866+j*.51)*s,-.651,-.224,.381,.195,seam,cut=.037)
            wall.plate((-.866+j*.51)*s,-.609,-.225,.269,.009,alloy)
            wall.stripe((-.866+j*.51)*s,-.667,-.226,.143,.04,5,orange)
        for j in range(3):
            z = -1.184+.863*j
            beam((1.133*s,-.308,z),(1.133*s,.655,z),.097,.163,shell,accent,s*X)
            beam((1.153*s,.598,z),(.804*s,.807,z),.126,.17,alloy,None,s*X)
            beam((.824*s,.807,z),(.238*s,.807,z),.126,.155,blue,None,Y)
        ledge = Plane((1.002*s,-.372,-.212),s*X,Z,-Y)
        ledge.plate(0,0,0,.485,1.847,graphite,.127,.076,.016)
        for j in range(4):
            z = -.664+j*.441
            ledge.plate(0,z,-.012,.412,.399,seam,.029,.031,.005,alloy)
            ledge.plate(-.157,z,-.013,.013,.326,accent)
            ledge.grille(.072,z,-.014,.167,.318,7)
            for k in range(4):
                ledge.plate(-.073,z-.104+.069*k,-.022,.085,.037,alloy if k!=2 else orange,.02,.006)
        beam((1.119*s,-.159,-.472),(.947*s,-.208,1.261),.091,.112,shell,accent,s*X)

def bake_occlusion():
    # Local, deterministic contact shadows, calculated once in Blender.
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons(merged.points, merged.faces)
    samples = []
    for i in range(16):
        h = ((i+.5)/16)**.5
        r = (1-h*h)**.5
        samples.append(V((r*cos(i*2.39996),r*sin(i*2.39996),h)))
    merged.colors.clear()
    for surface in parts.values():
        offset = 0
        cache = {}
        for face in surface.faces:
            points = [V(surface.points[j]) for j in face]
            normal = (points[1]-points[0]).cross(points[2]-points[0]).normalized()
            rot = Z.rotation_difference(normal)
            for idx, point in zip(face,points):
                col = surface.colors[offset]
                if max(col[:3])<.94:
                    key = (idx,normal.to_tuple(3))
                    if key not in cache:
                        origin = point + normal*.0018
                        dark = 0
                        for direction in samples:
                            hit = tree.ray_cast(origin,rot@direction,.23)[3]
                            if hit is not None:
                                dark += (1-hit/.23)
                        cache[key] = 1-.56*dark/len(samples)
                    col = tuple(v*cache[key] for v in col[:3])+(1,)
                    surface.colors[offset] = col
                merged.colors.append(col)
                offset += 1

for rank in range(5):
    accent,shell = colors[rank],armour[rank]
    name = "CabinTier"+str(rank)
    merged,parts = Surface(),{}
    dashboard()
    canopy()
    interior()
    c = bpy.data.collections.new(name)
    scene.collection.children.link(c)
    bake_occlusion()
    for label, surface in parts.items():
        surface.object(name+" "+label,c)
    obj = merged.object(name,scene.collection)
    mesh = obj.data
    tris = len(mesh.loop_triangles)
    print(name, len(mesh.vertices), "control vertices", tris, "triangles", flush=True)
    assert tris<=12000, name
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=str(out/(name+".fbx")),use_selection=True,axis_forward='-Z',
        axis_up='Y',bake_space_transform=True,apply_scale_options='FBX_SCALE_ALL',use_triangles=True,
        colors_type='SRGB',bake_anim=False,add_leaf_bones=False,use_mesh_edges=False)
    bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.meshes.remove(mesh)
    c.hide_viewport = c.hide_render = rank!=0

for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active
            space.shading.color_type='VERTEX'
            space.shading.show_cavity=True
            space.overlay.show_overlays=False
            space.clip_start=.01
            rv=space.region_3d
            space.lens=27
            forward=V((0,-1,-.11)).normalized()
            rv.view_perspective='PERSP'
            rv.view_distance=1.25
            rv.view_location=forward*rv.view_distance
            rv.view_rotation=forward.to_track_quat('-Z','Y')
bpy.ops.wm.save_as_mainfile(filepath=str(Path(__file__).with_name("FlightDeck.blend")),compress=True)
