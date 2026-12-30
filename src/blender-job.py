# The one script GODVIEW runs in Blender. It never changes: the job comes from job.json, whose path is in
# GODVIEW_JOB, and every value is checked again here. It writes only into the folder that job.json is in.
import json, math, os, sys
import bpy
from mathutils import Vector


class Trouble(Exception):
    pass


def number(job, name, low, high):
    value = job.get(name)
    if isinstance(value, bool) or not isinstance(value, (int, float)) or not low <= value <= high:
        raise Trouble("job")
    return value


def tame(scene):
    # Blend files can write files while rendering, or carry shader programs.
    trees = [getattr(s, "node_tree", None) for s in bpy.data.scenes] + [getattr(s, "compositing_node_group", None) for s in bpy.data.scenes] + list(bpy.data.node_groups)
    for tree in trees:
        for node in list(tree.nodes) if tree else []:
            if node.bl_idname == "CompositorNodeOutputFile":
                tree.nodes.remove(node)
    for s in bpy.data.scenes:
        s.render.use_sequencer = False
        if hasattr(s, "cycles"):
            s.cycles.shading_system = False
    scene.render.use_border = False
    scene.render.use_persistent_data = False


def engine(scene, wanted, samples=128):
    if wanted == "CYCLES":
        import addon_utils
        addon_utils.enable("cycles")
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = min(scene.cycles.samples, samples)
        if not hasattr(bpy.app.build_options, "openimagedenoise") or not bpy.app.build_options.openimagedenoise:
            scene.cycles.use_denoising = False
    elif wanted == "EEVEE":
        for name in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
            try:
                scene.render.engine = name
                return
            except TypeError:
                pass


def picture(scene, path, alpha=False):
    settings = scene.render.image_settings
    if hasattr(settings, "media_type"):
        settings.media_type = "IMAGE"
    settings.file_format = "PNG"
    settings.color_mode = "RGBA" if alpha else "RGB"
    settings.color_depth = "8"
    scene.render.use_file_extension = False
    scene.render.use_overwrite = True
    scene.render.use_placeholder = False
    scene.render.use_multiview = False
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def size(scene, job):
    if job["width"]:
        scene.render.resolution_x = int(number(job, "width", 16, 8192))
        scene.render.resolution_y = int(number(job, "height", 16, 8192))
        scene.render.resolution_percentage = 100


def shown(scene):
    bpy.context.view_layer.update()
    return [o for o in bpy.context.view_layer.objects if o.type in {"MESH", "CURVE", "SURFACE", "META", "FONT"} and not o.hide_render and o.visible_get()]


def bounds(objects):
    graph = bpy.context.evaluated_depsgraph_get()
    points = [o.matrix_world @ Vector(c) for o in (x.evaluated_get(graph) for x in objects) for c in o.bound_box]
    return Vector([min(p[i] for p in points) for i in range(3)]), Vector([max(p[i] for p in points) for i in range(3)])


def triangles(objects):
    graph, total = bpy.context.evaluated_depsgraph_get(), 0
    for o in (x.evaluated_get(graph) for x in objects):
        mesh = o.to_mesh()
        if mesh:
            mesh.calc_loop_triangles()
            total += len(mesh.loop_triangles)
        o.to_mesh_clear()
    return total


def light(scene, name, turn, strength, parent=None):
    lamp = bpy.data.objects.new(name, bpy.data.lights.new(name, "SUN"))
    lamp.data.energy = strength
    lamp.data.angle = 0.3
    lamp.rotation_euler = turn
    lamp.parent = parent
    scene.collection.objects.link(lamp)


def turntable(scene, job, out):
    objects = shown(scene)
    if not objects:
        raise Trouble("empty")
    low, high = bounds(objects)
    middle, reach = (low + high) / 2, max((high - low).length / 2, 1e-4)
    seconds = number(job, "seconds", 1, 20)
    if not job["width"]:
        job["width"], job["height"] = 1280, 720
    job["width"], job["height"] = int(job["width"]) // 2 * 2, int(job["height"]) // 2 * 2
    size(scene, job)
    stand = bpy.data.objects.new("godview stand", None)
    stand.location = middle
    scene.collection.objects.link(stand)
    camera = bpy.data.objects.new("godview camera", bpy.data.cameras.new("godview camera"))
    scene.collection.objects.link(camera)
    camera.parent = stand
    camera.data.lens = 50
    wide = 2 * math.atan(18 / 50)
    narrow = wide * min(1, job["height"] / job["width"]) if job["width"] >= job["height"] else 2 * math.atan(18 / 50 * job["width"] / job["height"])
    away = reach / math.sin(narrow / 2) * 1.05
    tilt = math.radians(20)
    camera.location = (0, -away * math.cos(tilt), away * math.sin(tilt))
    camera.rotation_euler = (math.pi / 2 - tilt, 0, 0)
    camera.data.clip_start, camera.data.clip_end = away / 1000, away * 100
    scene.camera = camera
    # The lamps go round with the camera, so that the object is lit from every side.
    for lamp in [o for o in scene.objects if o.type == "LIGHT"]:
        lamp.hide_render = True
    light(scene, "godview key", (math.radians(50), 0, math.radians(-35)), 3, stand)
    light(scene, "godview fill", (math.radians(65), 0, math.radians(50)), 1, stand)
    frames = int(round(seconds * 24))
    for m in list(scene.timeline_markers):
        m.camera = None
    # One turn, drawn by hand: every frame shows the object as it is now.
    os.mkdir(os.path.join(out, "turn"))
    for i in range(frames):
        stand.rotation_euler = (0, 0, 2 * math.pi * i / frames)
        picture(scene, os.path.join(out, "turn", "%04d.png" % i))
    # Blender makes the video from its own pictures.
    film = bpy.data.scenes.new("godview film")
    film.render.resolution_x, film.render.resolution_y, film.render.resolution_percentage = scene.render.resolution_x, scene.render.resolution_y, 100
    film.render.fps, film.render.fps_base = 24, 1
    film.view_settings.view_transform = "Standard"
    editor = film.sequence_editor_create()
    strips = editor.strips if hasattr(editor, "strips") else editor.sequences
    strip = strips.new_image("turn", os.path.join(out, "turn", "0000.png"), 1, 1)
    for i in range(1, frames):
        strip.elements.append("%04d.png" % i)
    film.frame_start, film.frame_end = 1, frames
    settings = film.render.image_settings
    if hasattr(settings, "media_type"):
        settings.media_type = "VIDEO"
    settings.file_format = "FFMPEG"
    film.render.ffmpeg.format = "MPEG4"
    film.render.ffmpeg.codec = "H264"
    film.render.ffmpeg.constant_rate_factor = "HIGH"
    film.render.ffmpeg.audio_codec = "NONE"
    film.render.use_sequencer = True
    film.render.use_file_extension = False
    film.render.filepath = os.path.join(out, "out.mp4")
    bpy.ops.render.render(animation=True, scene=film.name)
    return {"frames": frames}


def missing(font, text):
    # A letter that the font lacks is left out or drawn as an empty box, without a word.
    def drawn(letter):
        curve = bpy.data.curves.new("try", "FONT")
        curve.font = font
        curve.body = letter
        thing = bpy.data.objects.new("try", curve)
        mesh = thing.to_mesh()
        shape = [tuple(round(x, 4) for x in v.co) for v in mesh.vertices] if mesh else []
        thing.to_mesh_clear()
        bpy.data.objects.remove(thing)
        return shape
    nothing = drawn("\ue123")
    return any(drawn(c) in ([], nothing) for c in set(text) if not c.isspace())


def title(job, out):
    text = job.get("text")
    if not isinstance(text, str) or not 0 < len(text.strip()) <= 80 or any(ord(c) < 32 for c in text):
        raise Trouble("job")
    bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
    scene = bpy.context.scene
    engine(scene, job["engine"])
    letters = bpy.data.curves.new("title", "FONT")
    lines = [""]
    for word in text.split():
        if lines[-1] and len(lines[-1]) + len(word) > 22:
            lines.append(word)
        else:
            lines[-1] = (lines[-1] + " " + word).strip()
    letters.body = "\n".join(lines)
    system = os.path.join(os.environ.get("SystemRoot", "C:\\Windows"), "Fonts", "segoeuib.ttf")
    if os.name == "nt" and os.path.isfile(system):
        letters.font = bpy.data.fonts.load(system)
    if missing(letters.font, letters.body):
        raise Trouble("letters")
    letters.align_x = "CENTER"
    letters.extrude, letters.bevel_depth, letters.bevel_resolution = 0.12, 0.015, 3
    thing = bpy.data.objects.new("title", letters)
    scene.collection.objects.link(thing)
    material = bpy.data.materials.new("letters")
    material.use_nodes = True
    shader = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (0.85, 0.85, 0.85, 1)
    shader.inputs["Roughness"].default_value = 0.35
    letters.materials.append(material)
    thing.rotation_euler = (math.radians(90), 0, 0)
    world = bpy.data.worlds.new("title")
    scene.world = world
    world.use_nodes = True
    back = next((n for n in world.node_tree.nodes if n.type == "BACKGROUND"), None)
    if back:
        back.inputs[0].default_value = (0.35, 0.4, 0.5, 1)
        back.inputs[1].default_value = 0.6
    light(scene, "key", (math.radians(55), 0, math.radians(-30)), 3)
    if not job["width"]:
        job["width"], job["height"] = 1920, 1080
    size(scene, job)
    low, high = bounds(shown(scene))
    middle = (low + high) / 2
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    side, lift = math.radians(-14), math.radians(12)
    toward = Vector((math.sin(side) * math.cos(lift), -math.cos(side) * math.cos(lift), math.sin(lift)))
    camera.rotation_euler = (-toward).to_track_quat("-Z", "Y").to_euler()
    camera.location = middle + toward * 10
    bpy.context.view_layer.update()
    corners = [c for x in (low.x, high.x) for y in (low.y, high.y) for z in (low.z, high.z) for c in (x, y, z)]
    place, _ = camera.camera_fit_coords(bpy.context.evaluated_depsgraph_get(), corners)
    camera.location = middle + (place - middle) * 1.12
    scene.render.film_transparent = True
    scene.view_settings.view_transform = "Standard"
    picture(scene, os.path.join(out, "out.png"), True)
    return {}


def export(kind, out):
    objects = shown(bpy.context.scene)
    if not objects:
        raise Trouble("empty")
    count = triangles(objects)
    path = os.path.join(out, "out." + kind)
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objects)
    bpy.context.view_layer.objects.active = objects[0]
    if kind == "glb":
        bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True)
    elif kind == "stl":
        if bpy.app.version >= (4, 1, 0):
            bpy.ops.wm.stl_export(filepath=path, export_selected_objects=True, apply_modifiers=True, ascii_format=False)
        else:
            bpy.ops.export_mesh.stl(filepath=path, use_selection=True, use_mesh_modifiers=True, ascii=False)
    elif kind == "obj":
        bpy.ops.wm.obj_export(filepath=path, export_selected_objects=True, apply_modifiers=True, export_materials=False)
    else:
        raise Trouble("job")
    return {"triangles": count}


def main():
    place = os.environ["GODVIEW_JOB"]
    out = os.path.dirname(os.path.abspath(place))
    answer = {}
    try:
        with open(place, encoding="utf-8") as f:
            job = json.load(f)
        kind = job["kind"]
        if kind not in {"picture", "turntable", "title", "glb", "stl", "obj"} or job["engine"] not in {"", "EEVEE", "CYCLES"}:
            raise Trouble("job")
        if bpy.app.version < (4, 0, 0):
            raise Trouble("old")
        if bpy.context.preferences.filepaths.use_scripts_auto_execute:
            raise Trouble("scripts")
        if kind == "title":
            answer = title(job, out)
        else:
            try:
                bpy.ops.wm.open_mainfile(filepath=job["file"], load_ui=False, use_scripts=False)
            except RuntimeError:
                raise Trouble("open")
            scene = bpy.context.scene
            tame(scene)
            if kind in {"glb", "stl", "obj"}:
                answer = export(kind, out)
            else:
                if kind == "picture" and scene.camera is None:
                    raise Trouble("camera")
                engine(scene, job["engine"], 32 if kind == "turntable" else 128)
                if kind == "turntable":
                    answer = turntable(scene, job, out)
                else:
                    size(scene, job)
                    picture(scene, os.path.join(out, "out.png"))
                    answer = {"width": int(scene.render.resolution_x * scene.render.resolution_percentage / 100), "height": int(scene.render.resolution_y * scene.render.resolution_percentage / 100)}
        answer["ok"] = True
    except Trouble as e:
        answer = {"ok": False, "why": str(e)}
    with open(os.path.join(out, "answer.json"), "w", encoding="utf-8") as f:
        json.dump(answer, f)


main()
