# Makes made-up Blender files for the tests, one of them with code and an output node that must never act.
import bpy, os
out = os.environ["SCENES"]
marker = os.path.join(out, "marker").replace("\\", "/")


def save(name, **more):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, name), check_existing=False, **more)


bpy.ops.wm.read_factory_settings(use_empty=False)
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 8
scene.cycles.use_denoising = False
scene.render.resolution_x, scene.render.resolution_y = 640, 360
red = bpy.data.materials.new("red")
red.use_nodes = True
red.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (1, .02, .02, 1)
cube = bpy.data.objects["Cube"]
cube.data.materials.clear()
cube.data.materials.append(red)
save("red cube.blend", compress=True)
save("red cube plain.blend", compress=False)

text = bpy.data.texts.new("start.py")
text.write("import bpy\nopen(%r,'w').write('text')\n" % (marker + "-text"))
text.use_module = True
code = "open(%r,'w').write('driver') and 1" % (marker + "-driver")
curve = cube.driver_add("location", 0)
curve.driver.type = "SCRIPTED"
curve.driver.expression = code
nodes = None
if hasattr(scene, "compositing_node_group"):
    nodes = scene.compositing_node_group = bpy.data.node_groups.new("comp", "CompositorNodeTree")
    nodes.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    end = nodes.nodes.new("NodeGroupOutput")
else:
    scene.use_nodes = True
    nodes = scene.node_tree
    nodes.nodes.clear()
    end = nodes.nodes.new("CompositorNodeComposite")
layers = nodes.nodes.new("CompositorNodeRLayers")
nodes.links.new(layers.outputs[0], end.inputs[0])
writer = nodes.nodes.new("CompositorNodeOutputFile")
if hasattr(writer, "base_path"):
    writer.base_path = marker + "-node"
else:
    writer.directory = marker + "-node"
    writer.file_output_items.new("RGBA", "Image")
nodes.links.new(layers.outputs[0], writer.inputs[0])
save("carries code.blend", compress=True)

bpy.ops.wm.open_mainfile(filepath=os.path.join(out, "red cube.blend"), use_scripts=False)
bpy.data.objects.remove(bpy.data.objects["Camera"])
save("no camera.blend")
picture = bpy.data.images.new("far", 8, 8)
picture.source = "FILE"
picture.filepath = "\\\\far-away\\share\\picture.png"
picture.use_fake_user = True
save("network.blend", compress=True)
