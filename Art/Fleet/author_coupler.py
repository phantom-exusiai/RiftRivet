"""Author the salvage dock's quick-release fixture in Blender, in metres."""
from pathlib import Path
import bpy

root = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = 'METRIC'
colors = {'Graphite': (.07,.10,.12), 'Titanium': (.49,.53,.53), 'Rescue': (.92,.24,.05),
          'Seal': (.03,.04,.04), 'Copper': (.67,.34,.15)}
materials = {}
for name, rgb in colors.items():
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    materials[name] = m

def plate(name, x, y, z, w, l, h, cut, surface):
    a,b=w/2,l/2
    outline=[(-a+cut,-b),(a-cut,-b),(a,-b+cut),(a,b-cut),(a-cut,b),(-a+cut,b),(-a,b-cut),(-a,-b+cut)]
    vertices=[(x+i,y+j,z+k) for k in (0,h) for i,j in outline]
    faces=[tuple(reversed(range(8))),tuple(range(8,16))]+[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)]
    data=bpy.data.meshes.new(name)
    data.from_pydata(vertices,[],faces)
    obj=bpy.data.objects.new(name,data)
    bpy.context.collection.objects.link(obj)
    data.materials.append(materials[surface])
    bevel=obj.modifiers.new('Machined chamfers','BEVEL')
    bevel.width=min(.009,h/5);bevel.segments=2

plate('Cast flange',0,0,-.12,.74,.80,.10,.12,'Graphite')
plate('Exposed flange lip',0,0,-.035,.72,.76,.032,.13,'Titanium')
plate('Insulated contact bed',0,0,-.005,.59,.64,.04,.08,'Seal')
for sign in (-1,1):
    x=sign*.27
    plate('Jaw guide',x,0,.033,.105,.57,.045,.024,'Titanium')
    for end in (-1,1):
        y=end*.185
        plate('Lock jaw',x,y,.067,.14,.15,.08,.027,'Graphite')
        plate('Enamel latch',x-sign*.032,y,.142,.094,.12,.025,.015,'Rescue')
        plate('Keeper bolt',sign*.27,end*.307,.003,.052,.052,.029,.015,'Titanium')
for y in (-.125,-.043,.043,.125):
    plate('Spring contact',0,y,.032,.215,.031,.027,.009,'Copper')
plate('Polarizing key',0,-.264,.032,.11,.067,.069,.015,'Titanium')
out=root/'Assets/RiftRivet/Resources/Dock'
out.mkdir(exist_ok=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Art/Fleet/DockCoupler.blend'),compress=True)
bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active=bpy.context.selected_objects[0]
bpy.ops.object.convert(target='MESH')
bpy.ops.object.join()
bpy.context.object.name='Coupler'
bpy.ops.export_scene.fbx(filepath=str(out/'DockCoupler.fbx'),use_selection=True,bake_anim=False,add_leaf_bones=False)
