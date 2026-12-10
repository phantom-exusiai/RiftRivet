"""Build the editable Fleet.blend library and metre-scale FBX deliveries in Blender 4.5."""
from pathlib import Path
from math import sin, cos, pi
import json
import sys

import bpy
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/RiftRivet/Models"
OUT.mkdir(exist_ok=True)
catalog = json.loads((ROOT / "Assets/RiftRivet/Resources/PartsCatalog.json").read_text())["parts"]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = "METRIC"
bpy.context.preferences.filepaths.save_version = 0

SWATCHES = {
    "Graphite": (.065,.095,.12), "Bone": (.78,.73,.56), "Rescue": (.96,.22,.026),
    "Titanium": (.34,.42,.47), "Seal": (.018,.028,.034), "Canopy": (.025,.29,.37),
    "Ion": (.16,1,.84), "Amber": (1,.49,.045), "Phase": (.66,.24,1),
    "Copper": (.54,.22,.095), "Marking": (.94,.93,.76)
}
materials = {}
for name, rgb in SWATCHES.items():
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb,1)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb,1)
    bsdf.inputs["Metallic"].default_value = .65 if name in ("Titanium","Copper","Graphite") else .24
    bsdf.inputs["Roughness"].default_value = .14 if name=="Canopy" else .39
    if name in ("Ion","Amber","Phase"):
        bsdf.inputs["Emission Color"].default_value=(*rgb,1)
        bsdf.inputs["Emission Strength"].default_value=2
    materials[name]=mat

def mesh(name, verts, faces, mat, bevel=0, trim=False, smooth=False):
    data=bpy.data.meshes.new(name)
    data.from_pydata(verts,[],faces);data.update()
    obj=bpy.data.objects.new(name,data);collection.objects.link(obj)
    obj.data.materials.append(materials[mat]);obj["trim"]=trim
    for poly in data.polygons: poly.use_smooth=smooth
    if bevel:
        mod=obj.modifiers.new("Machined edges","BEVEL")
        mod.width=bevel;mod.segments=2;mod.limit_method="ANGLE"
        mod.harden_normals=True
        mod=obj.modifiers.new("Panel normals","WEIGHTED_NORMAL")
        mod.keep_sharp=True
    return obj

def plate(name, outline, z, height, material="Bone", bevel=.018,trim=False):
    # XY polygon with counter-clockwise winding.
    area=sum(a[0]*b[1]-a[1]*b[0] for a,b in zip(outline,outline[1:]+outline[:1]))
    if area<0:outline=list(reversed(outline))
    n=len(outline)
    vertices=[(x,y,z+d) for d in (0,height) for x,y in outline]
    return mesh(name,vertices,[tuple(reversed(range(n))),tuple(range(n,2*n))]+
        [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],material,bevel,trim)

def panel(name,x,y,z,w,l,h,mat="Bone",cut=.14,trim=False):
    a=w/2;b=l/2;c=min(a,b)*cut
    return plate(name,[(x-a+c,y-b),(x+a-c,y-b),(x+a,y-b+c),(x+a,y+b-c),
        (x+a-c,y+b),(x-a+c,y+b),(x-a,y+b-c),(x-a,y-b+c)],z,h,mat,min(.022,h*.18),trim)

def body(name,x,y,z,w,l,h,mat="Graphite",nose=.44,tail=.74,arch=.08):
    sections=[(-.50,tail,.65),(-.38,.96,.94),(-.08,1,1),(.24,.84,.88),(.5,nose,.52)]
    cross=[(-.72,0),(.72,0),(1,.20),(.92,.65),(.59,.95),(-.59,.95),(-.92,.65),(-1,.20)]
    verts=[(x+px*w*.5*radius,y+sy*l,z+pz*h*high+arch*h*(.5-sy)) for sy,radius,high in sections for px,pz in cross]
    faces=[tuple(range(8)),tuple(reversed(range(32,40)))]
    for j in range(4):
        for i in range(8):
            a=8*j+i;b=8*j+(i+1)%8;faces.append((a,a+8,b+8,b))
    return mesh(name,verts,faces,mat,.021)

def tube(name,a,b,r,mat,r2=None,n=16,trim=False):
    a=Vector(a);b=Vector(b);d=(b-a).normalized()
    u=d.cross(Vector((0,0,1)) if abs(d.z)<.88 else Vector((1,0,0))).normalized()
    v=d.cross(u); r2=r if r2 is None else r2
    vertices=[center+rad*(u*cos(2*pi*i/n)+v*sin(2*pi*i/n)) for center,rad in ((a,r),(b,r2)) for i in range(n)]
    faces=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return mesh(name,vertices,faces,mat,min(.009,r*.09),trim)

def socket(name,x,y,z,outer,inner,depth,mat="Titanium",vertical=False,trim=False):
    n=24;verts=[]
    for dz,r in ((-depth/2,outer),(depth/2,outer),(depth/2,inner),(-depth/2,inner)):
        for i in range(n):
            a=2*pi*i/n
            verts.append((x+r*cos(a),y+r*sin(a),z+dz) if vertical else (x+r*cos(a),y+dz,z+r*sin(a)))
    faces=[]
    for j in range(4):
        for i in range(n):
            ix=(i+1)%n;k=(j+1)%4
            f=(j*n+i,j*n+ix,k*n+ix,k*n+i)
            faces.append(f if vertical else tuple(reversed(f)))
    return mesh(name,verts,faces,mat,.008,trim)

def bolts(x,y,z,w,l):
    for side in (-1,1):
        for end in (-1,1):
            at=(x+side*w/2,y+end*l/2,z)
            tube("Captive hex",at,(at[0],at[1],z+.016),.025,"Titanium",n=6,trim=True)

def ribs(x,y,z,w,count):
    panel("Vent recess",x,y,z,w+.065,count*.068+.045,.03,"Seal")
    for j in range(count):
        panel("Cooling louvre",x,y+(j-(count-1)/2)*.068,z+.033,w,.032,.032,"Titanium",trim=True)

def stripes(x,y,z,w):
    for i in range(3):
        ox=x+(i-1)*w*.28
        plate("Warning chevron",[(ox-.024,y-.08),(ox+.016,y-.08),(ox+.067,y+.08),(ox+.025,y+.08)],z,.007,"Rescue",.001,True)

def wing(side,span=.78,mat="Bone",z=.15):
    pts=[(.15,-.67),(.44,-.73),(span,-.56),(span*.94,-.27),(.47,.43),(.25,.70),(.14,.41)]
    plate("Swept shoulder",[(side*x,y) for x,y in pts],z,.13,mat)
    plate("Wingtip livery",[(side*x,y) for x,y in [(span*.94,-.55),(span,-.54),(span*.94,-.3),(span*.84,-.18)]],z+.132,.012,"Rescue")
    tube("Load spar",(side*.17,.25,z),(side*span*.82,-.50,z),.064,"Titanium")
    bolts(side*.37,-.28,z+.14,.10,.32)

def loom(side,z=.27):
    pts=[(side*.38,-.55,z),(side*.51,-.39,z+.07),(side*.51,.15,z+.07),(side*.38,.33,z)]
    for a,b in zip(pts,pts[1:]):tube("Armoured conduit",a,b,.034,"Copper",n=10,trim=True)

def cockpit(i):
    body("Pressure hull",0,0,0,1.1,1.7,.39,nose=.24)
    if i!=4:body("Canopy gasket",0,.05,.22,1.04,1.42,.58,"Seal",.14)
    if i!=4:body("Polarized canopy",0,.055,.267,.965,1.32,.57,"Canopy",.16,.66)
    for s in (-1,1):
        body("Cheek armour",s*.438,-.08,.14,.25,1.36,.33,"Bone",.12)
        tube("Canopy sill",(s*.38,-.49,.44),(s*.31,.47,.41),.036,"Titanium")
        panel("Rail lamp",s*.425,.02,.43,.035,.39,.025,"Ion",trim=True)
    if i==1:
        body("Dorsal blade",0,-.54,.48,.11,.5,.37,"Bone",.38)
    elif i==2:
        for y in (-.32,.16):
            for s in (-1,1):tube("Blast frame",(s*.54,y,.38),(s*.26,y,.90),.069,"Bone")
            tube("Transverse crown",(-.26,y,.90),(.26,y,.90),.065,"Bone")
    elif i==3:
        panel("Service pod",.54,-.08,.19,.35,.80,.28,"Rescue");ribs(.55,-.09,.47,.23,6);loom(1,.38)
    else:
        rows=10;segments=24
        verts=[(.46*cos(a*pi/rows/2)*cos(2*pi*k/segments),.04+.57*cos(a*pi/rows/2)*sin(2*pi*k/segments),.34+.56*sin(a*pi/rows/2)) for a in range(rows) for k in range(segments)]
        faces=[(a*segments+k,a*segments+(k+1)%segments,(a+1)*segments+(k+1)%segments,(a+1)*segments+k) for a in range(rows-1) for k in range(segments)]
        faces.append(tuple(range((rows-1)*segments,rows*segments)))
        mesh("Panoramic observation dome",verts,faces,"Canopy",smooth=True)
        socket("Scanner annulus",0,.04,.36,.53,.45,.065,"Copper",True)
        for y,r in ((-.42,.52),(-.29,.49)):socket("Observation gimbal",0,y,.48,r,r-.035,.075,"Titanium")
        tube("Phase spine",(0,-.62,.56),(0,-.49,.94),.035,"Phase")
    ribs(0,-.73,.29,.43,3)

def hull(i):
    width={5:.74,6:.99,7:1.20,8:.85,9:.81,10:1.09}[i]
    body("Ventral keel",0,.02,0,width,2.65,.45,"Graphite",.12 if i==5 else .5)
    body("Dorsal shell",0,.10,.29,width*.86,2.33,.34,"Bone",.09 if i in (5,8) else .5)
    for s in (-1,1):
        wing(s,{5:.57,6:.78,7:.94,8:1.28,9:.66,10:.86}[i],z=.15)
        tube("Keel longeron",(s*.29,-1.12,.26),(s*.22,.81,.23),.078,"Titanium")
        for y in (-.77,-.23,.39):
            socket("Dock flange",s*.36,y,.41,.125,.072,.068,"Titanium",True)
    if i==5:
        for y in (-.77,-.5,-.23):panel("Keel rib",0,y,.57,.51,.09,.09,"Graphite")
    elif i==6:
        for y in (-.7,-.27,.16):panel("Deck hardpoint",0,y,.57,.69,.32,.11);bolts(0,y,.69,.50,.20)
    elif i==7:
        for s in (-1,1):
            for j in range(3):body("Overlapping pauldron",s*(.42+.035*j),-.69+j*.35,.34,.58,.59,.27,"Bone" if j!=1 else "Graphite",.65)
    elif i==8:
        for s in (-1,1):body("Wing pylon",s*1.05,-.46,.16,.19,.61,.24,"Graphite")
    elif i==9:
        for j in range(3):panel("Stacked sensor deck",0,-.42,.56+.17*j,.63-.1*j,.66-.07*j,.16,"Bone" if j%2==0 else "Graphite")
        socket("Ventral receiver",0,.33,-.09,.32,.23,.17,"Copper",True)
    else:
        for s in (-1,1):
            for j in range(3):panel("Freight cassette",s*.46,-.82+j*.45,.36,.46,.40,.33,"Rescue");bolts(s*.46,-.82+j*.45,.70,.31,.24)
    ribs(0,-1,.41,.42,4);stripes(0,.63,.54,.4)

def thruster(x,y,z,r,length,hot="Ion"):
    def point(d):return (x,y+d*length,z)
    tube("Compressor",point(.36),point(-.21),r*.72,"Graphite",r)
    socket("Rear heat shield",x,y-.28*length,z,r*1.07,r*.76,length*.22,"Titanium")
    tube("Recessed hot throat",point(-.32),point(-.34),r*.79,"Seal")
    socket("Ion aperture",x,y-.36*length,z,r*.71,r*.49,length*.03,hot)
    for j in range(12):
        a=2*pi*j/12;xx=x+r*.83*cos(a);zz=z+r*.83*sin(a)
        tube("Ceramic petal",(xx,y-.20*length,zz),(x+r*1.02*cos(a),y-.49*length,z+r*1.02*sin(a)),r*.14,"Bone" if j%3 else "Copper",r*.095,n=6)
    for j in range(3):socket("Compression band",x,y+length*(j*.12-.05),z,r*(.96-.07*j),r*(.87-.07*j),.035,"Titanium")

def engine(i):
    if i in (12,15):
        coords=[(-.38,0),(.38,0)] if i==12 else [(s*.39,t*.45) for s in (-1,1) for t in (-1,1)]
        for x,y in coords:thruster(x,y,.31,.30 if i==12 else .22,1.15 if i==12 else .66)
        panel("Feed manifold",0,0,.22,.86,.22,.17,"Rescue")
    else:
        r=.46 if i==13 else .35
        thruster(0,0,r,r,1.52,"Amber" if i==13 else "Phase" if i==16 else "Ion")
        body("Forward cowling",0,.42,.14,r*1.8,.76,r*1.32,"Bone",.40)
        for s in (-1,1):loom(s,r)
        if i==13:
            for j in range(8):
                a=2*pi*j/8;tube("Thermal bypass",(.41*cos(a),-.1,r+.41*sin(a)),(.4*cos(a),.48,r+.4*sin(a)),.06,"Copper")
        if i==14:tube("Gimbal axle",(-.58,0,r),(.58,0,r),.13,"Rescue")
        if i==16:
            for y in (-.17,.21):socket("Phase torus",0,y,r,.53,.45,.095,"Phase")
        ribs(0,.39,r*1.6,.27,4)

def missile(x,y,z,r=.11):
    tube("Missile body",(x,y-.30,z),(x,y+.18,z),r,"Bone")
    tube("Seeker nose",(x,y+.18,z),(x,y+.35,z),r,"Rescue",.018)
    for s in (-1,1):
        plate("Guidance fin",[(x+s*.04,y-.07),(x+s*.21,y-.31),(x+s*.05,y-.26)],z-.017,.035,"Titanium")

def drone(x,y,z,r=.25):
    body("Drone fuselage",x,y,z,r*.97,r*1.8,r*.59,"Graphite",.18)
    for s in (-1,1):
        plate("Drone stabilizer",[(x,y+r*.55),(x+s*r*.85,y-r*.65),(x+s*r*.24,y-r*.47)],z+.05,.045,"Bone")
        tube("Drone jet",(x+s*r*.54,y-r*.35,z+.07),(x+s*r*.54,y-r*.72,z+.07),r*.16,"Ion")
    panel("Drone optic",x,y+r*.41,z+r*.45,r*.28,r*.20,.02,"Amber")

def gun(i):
    panel("Receiver mount",0,-.13,0,.94,1.12,.14,"Graphite",.38)
    tube("Turret bearing",(0,-.18,.13),(0,-.18,.25),.37,"Titanium",n=24)
    body("Receiver",0,-.29,.20,.98,.97,.35,"Graphite",.84)
    for s in (-1,1):
        body("Receiver cheek",s*.40,-.31,.29,.22,1.03,.28,"Bone",.4)
        panel("Identification stripe",s*.40,-.41,.54,.13,.17,.017,"Rescue")
    z=.46
    if i in (17,18,22,23):
        xs=[-.24,.24] if i==18 else [0]
        radius={17:.14,18:.2,22:.15,23:.36}[i];length={17:1.04,18:.64,22:.89,23:.59}[i]
        for x in xs:
            tube("Recoiling barrel",(x,-.22,z),(x,length-.08,z),radius*.82,"Titanium",radius)
            for j in range(4):
                y=-.09+j*(length*.21)
                socket("Sleeve",x,y,z,radius*1.24,radius*.86,.07,"Copper" if i==22 else "Graphite")
            socket("Muzzle brake",x,length,z,radius*1.35,radius*.71,.21,"Bone" if i!=23 else "Rescue")
            socket("Emitter liner",x,length+.075,z,radius*.80,radius*.58,.045,"Ion" if i in (17,22) else "Amber")
            muzzles.append((x,length+.11,z))
        ribs(0,-.49,.55,.45,4)
        if i==17:panel("Pulse capacitor",-.47,-.19,.29,.22,.51,.27,"Rescue");loom(1,.48)
        if i==22:loom(-1,.45);loom(1,.45)
    elif i==19:
        for s in (-1,1):
            body("Accelerator rail",s*.22,.37,.28,.19,1.72,.41,"Bone",.78)
            for j in range(7):panel("Rail winding",s*.22,-.14+j*.18,.64,.20,.058,.047,"Copper")
            panel("Rail charge channel",s*.14,.42,.54,.032,1.48,.045,"Amber")
        muzzles.append((0,1.20,.48))
    elif i==20:
        for x in (-.27,.27):
            body("Launch tube housing",x,0,.24,.49,1.53,.53,"Bone",.86)
            socket("Launch collar",x,.67,.51,.239,.184,.105)
            missile(x,.54,.51,.14);muzzles.append((x,.84,.51))
            panel("Hatch hinge",x,-.16,.74,.30,.52,.07,"Graphite")
    elif i==21:
        for s in (-1,1):
            tube("Bifurcated electrode",(s*.22,-.05,.41),(s*.39,.83,.58),.13,"Copper",.055)
            for j in range(4):socket("Ceramic insulator",s*(.22+j*.028),.02+j*.15,.43+j*.028,.142,.098,.067,"Bone")
            tube("Arc tip",(s*.39,.80,.58),(s*.24,.99,.58),.059,"Ion",.024)
        muzzles.append((0,.99,.58))
    elif i==24:
        for j,(x,l) in enumerate([(-.22,.69),(0,1.06),(.22,.72)]):
            tube("Crystal prism",(x,-.19,.46),(x,l-.25,.49),.18,"Phase" if j==1 else "Canopy",.13,n=5)
            tube("Crystal apex",(x,l-.25,.49),(x,l,.53),.13,"Ion",.01,n=5)
        socket("Cryogenic clamp",0,.05,.47,.37,.30,.10);loom(-1,.36);muzzles.append((0,1.06,.53))
    elif i==25:
        for j in range(3):
            x=(j-1)*.39;panel("Drone cradle",x,.13,.30,.34,1.05,.16,"Seal")
            drone(x,.18,.48,.23);muzzles.append((x,.66,.53))
            panel("Hatch runner",x-.16,.10,.44,.043,.90,.05,"Rescue")
    elif i==26:
        for y,r in ((-.15,.36),(.20,.45),(.53,.49)):
            socket("Field coil",0,y,.53,r,r*.68,.13,"Graphite")
            socket("Excitation band",0,y+.069,.53,r*.94,r*.72,.033,"Phase")
        tube("Suspended singularity",(0,.14,.53),(0,.33,.53),.15,"Canopy",.12,n=10)
        for x in (-.38,.38):tube("Field generator",(x,-.39,.39),(x,.49,.49),.09,"Bone")
        muzzles.append((0,.64,.53))

def equipment(i):
    if i in (27,28,30,31,32):
        body("Armour backing",0,0,0,1.12,1.60,.20,"Graphite",.56)
        if i in (27,28,32):
            for s in (-1,1):
                plate("Deflection plate",[(s*.018,.86),(s*.42,.51),(s*.55,-.52),(s*.37,-.77),(s*.045,-.60)],
                      .16,.26 if i==28 else .11,"Canopy" if i==32 else "Bone",.027)
                tube("Raised chine",(s*.055,.80,.32),(s*.48,-.42,.32),.037,"Phase" if i==32 else "Titanium")
            if i==28:body("Ram wedge",0,-.04,.31,.58,1.82,.33,"Graphite",.045);stripes(0,-.27,.63,.36)
        elif i==30:
            for row in range(5):
                for col in range(3):
                    x=(col-1)*.30+.075*(row%2);y=(row-2)*.25
                    tube("Exposed honeycomb",(x,y,.12),(x,y,.29),.164,"Copper",n=6)
                    if (row+col)%4: tube("Ceramic tile",(x,y,.29),(x,y,.39),.15,"Bone",.14,n=6)
        else:
            for row in range(3):
                for col in (-1,1):
                    x=col*.26;y=(row-1)*.42
                    panel("Reactive tile",x,y,.16,.47,.39,.22,"Bone" if row!=1 else "Graphite")
                    panel("Arming latch",x+.1,y,.38,.085,.18,.04,"Rescue")
        bolts(0,0,.28,.80,1.16);return
    panel("Service plinth",0,0,0,1.12,1.35,.18,"Graphite",.32)
    for s in (-1,1):panel("Outrigger rail",s*.46,0,.15,.16,1.24,.11,"Bone")
    if i in (29,35,40):
        if i==29:
            for j in range(8):
                a=j*pi/4;x=.40*cos(a);y=.40*sin(a)
                tube("Shield projector",(x,y,.18),(x,y,.44),.13,"Bone",.10,n=8)
                tube("Lens",(x,y,.44),(x,y,.49),.083,"Ion")
            socket("Emitter bus",0,0,.33,.47,.39,.075,"Copper",True)
        else:
            tube("Field core",(0,-.46,.48),(0,.49,.48),.23,"Amber" if i==35 else "Phase")
            for j in range(3 if i==35 else 2):
                y=-.34+j*(.33 if i==35 else .68)
                socket("Induction cage",0,y,.50,.48,.32,.12,"Titanium")
                socket("Ring index",0,y+.062,.50,.45,.38,.026,"Rescue" if i==35 else "Phase")
            loom(-1,.33)
    elif i==33:
        tube("Antenna pedestal",(0,0,.18),(0,0,.54),.19,"Titanium")
        # Concave dish, canted upward; the receiver sits ahead of the reflective bowl.
        rings=[(.055,.58),(.21,.60),(.40,.68),(.56,.80)]
        verts=[(r*cos(j*pi/16),r*sin(j*pi/16),z+.24*r*sin(j*pi/16)) for r,z in rings for j in range(32)]
        faces=[(k*32+j,(k+1)*32+j,(k+1)*32+(j+1)%32,k*32+(j+1)%32) for k in range(3) for j in range(32)]
        mesh("Reflector dish",verts,faces,"Bone")
        for s in (-1,1):tube("Feed strut",(s*.42,0,.71),(0,.08,1.02),.025,"Graphite")
        tube("Feed horn",(0,.08,.96),(0,.08,1.08),.078,"Copper",.04)
    elif i==34:
        for x in (-.28,0,.28):
            socket("Service cell",x,.33,.36,.17,.12,.34,"Bone")
        drone(0,-.24,.46,.31)
        for s in (-1,1):tube("Manipulator",(s*.43,-.32,.23),(s*.37,.05,.61),.047,"Rescue")
    elif i==36:
        for j in range(3):
            x=(j-1)*.27;panel("Busbar",x,0,.2,.12,1,.10,"Copper")
            for y in (-.42,.42):tube("Insulated terminal",(x,y,.27),(x,y,.52),.104,"Bone",n=8)
        panel("Junction box",0,0,.30,.92,.35,.22,"Graphite");stripes(0,0,.525,.39)
    elif i==37:
        panel("Freight container",0,0,.16,.95,1.28,.64,"Rescue")
        for y in (-.49,-.29,0,.29,.49):
            panel("Container rib",0,y,.77,.98,.055,.06,"Titanium")
        panel("Door inset",0,.64,.24,.85,.06,.46,"Bone")
        for s in (-1,1):tube("Door latch",(s*.25,.69,.25),(s*.25,.69,.68),.032,"Graphite")
    elif i==38:
        for s in (-1,1):
            tube("Magnetic pole",(s*.30,-.46,.34),(s*.30,.56,.34),.19,"Titanium",.24)
            for j in range(7):socket("Magnet winding",s*.30,-.34+j*.105,.34,.222,.175,.067,"Copper")
            socket("Active pole",s*.30,.56,.34,.24,.15,.055,"Ion")
    elif i==39:
        tube("Deployment well",(0,0,.17),(0,0,.57),.37,"Graphite",.40)
        socket("Well rim",0,0,.55,.44,.32,.095,"Rescue",True)
        body("Beacon capsule",0,0,.45,.52,.63,.35,"Bone")
        for s in (-1,1):tube("Folded aerial",(s*.13,-.08,.65),(s*.39,-.22,.95),.032,"Titanium")
        tube("Beacon light",(0,.04,.74),(0,.04,.9),.088,"Amber")
    bolts(0,0,.22,.83,1.12)

def combined(name, objects, fit, low=False):
    verts=[];faces=[];indices=[];smooth=[];normals=[];used=[]
    deps=bpy.context.evaluated_depsgraph_get()
    for obj in objects:
        if low and obj.get("trim"):continue
        evaluated=obj.evaluated_get(deps);data=evaluated.to_mesh()
        start=len(verts);verts.extend(fit @ v.co for v in data.vertices)
        material=obj.data.materials[0]
        if material not in used:used.append(material)
        index=used.index(material)
        for poly in data.polygons:
            faces.append(tuple(start+i for i in poly.vertices));indices.append(index);smooth.append(poly.use_smooth)
        evaluated.to_mesh_clear()
    data=bpy.data.meshes.new(name);data.from_pydata(verts,[],faces);data.update()
    for mat in used:data.materials.append(mat)
    uv=data.uv_layers.new(name="PanelUV")
    for f,idx,sm in zip(data.polygons,indices,smooth):
        f.material_index=idx;f.use_smooth=sm
        n=f.normal;axis=max(range(3),key=lambda k:abs(n[k]))
        for li in f.loop_indices:
            v=data.vertices[data.loops[li].vertex_index].co
            uv.data[li].uv=[(v.y,v.z),(v.x,v.z),(v.x,v.y)][axis]
    obj=bpy.data.objects.new(name,data);bpy.context.scene.collection.objects.link(obj);return obj

def empty(name,at):
    obj=bpy.data.objects.new(name,None);bpy.context.scene.collection.objects.link(obj);obj.location=at;return obj

only=set(sys.argv[sys.argv.index("--")+1:]) if "--" in sys.argv else set()
for part in catalog:
    pid=part["id"];i=int(pid)
    if only and pid not in only:continue
    collection=bpy.data.collections.new("P"+pid+" "+part["kind"]);bpy.context.scene.collection.children.link(collection)
    muzzles=[]
    if i<=4:cockpit(i)
    elif i<=10:hull(i)
    elif i<=16:engine(i)
    elif i<=26:gun(i)
    else:equipment(i)
    objs=list(collection.objects)
    deps=bpy.context.evaluated_depsgraph_get()
    coords=[v.co.copy() for o in objs for v in o.evaluated_get(deps).data.vertices]
    lo=Vector([min(v[j] for v in coords) for j in range(3)])
    hi=Vector([max(v[j] for v in coords) for j in range(3)])
    dim=part["size"];scale=Vector((dim["x"],dim["z"],dim["y"]))
    for j in range(3):scale[j]/=hi[j]-lo[j]
    origin=(hi+lo)/2
    if part["kind"]!="Hull":origin.z=lo.z
    fit=Matrix.Diagonal((*scale,1)) @ Matrix.Translation(-origin)
    high=combined("Detail",objs,fit);low=combined("Distant",objs,fit,True)
    # Geometric reduction also benefits parts without optional trim.
    dec=low.modifiers.new("Distance reduction","DECIMATE");dec.ratio=.46
    helpers=[empty("AxisFore",(0,1,0)),empty("AxisUp",(0,0,1)),empty("Mount",(0,0,0))]
    helpers += [empty("Muzzle_"+str(j+1).zfill(2),fit@Vector(v)) for j,v in enumerate(muzzles)]
    export=[high,low,*helpers]
    if i in (20,25,34):
        objects=[o for o in objs if o.name.startswith(("Missile body","Seeker nose","Guidance fin") if i==20 else ("Drone fuselage","Drone stabilizer","Drone jet","Drone optic"))]
        # First complete vehicle, before the next cradle.
        count=4 if i==20 else 6
        vehicle=combined("FlightBody",objects[:count],fit);export.append(vehicle)
    if i in (12,15):
        unit=[o for o in objs if o.name.split(".")[0] in ("Compressor","Rear heat shield","Recessed hot throat","Ion aperture","Ceramic petal","Compression band")][:19]
        export.append(combined("NozzleUnit",unit,fit))
    bpy.ops.object.select_all(action="DESELECT")
    for o in export:o.select_set(True)
    bpy.context.view_layer.objects.active=high
    bpy.ops.export_scene.fbx(filepath=str(OUT/("P"+pid+".fbx")),use_selection=True,axis_forward="-Z",axis_up="Y",add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=True)
    for o in export:bpy.data.objects.remove(o,do_unlink=True)
    # Source stays fully editable, arranged in catalog order for workbench inspection.
    base=Vector((((i-1)%8)*3.8,((i-1)//8)*4.2,0))
    for o in objs:o.matrix_world=Matrix.Translation(base)@fit
    for j,v in enumerate(muzzles):
        o=bpy.data.objects.new("P"+pid+"_Muzzle_"+str(j+1).zfill(2),None);collection.objects.link(o);o.location=base+fit@Vector(v)
if not only:
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/"Art/Fleet/Fleet.blend"),compress=True)
