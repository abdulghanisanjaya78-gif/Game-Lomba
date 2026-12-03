import json
import os
import struct
import sys

import bpy
from mathutils import Matrix


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def get_or_create_collection(name, parent_col):
    if name in bpy.data.collections:
        return bpy.data.collections[name]
    col = bpy.data.collections.new(name)
    parent_col.children.link(col)
    return col


def build_materials(mat_entries):
    materials = []
    loaded_images = {}

    for i, m in enumerate(mat_entries):
        mat = bpy.data.materials.new(name=m.get("name") or f"Material_{i}")
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        links = mat.node_tree.links
        nodes.clear()

        out_node = nodes.new("ShaderNodeOutputMaterial")
        out_node.location = (300, 0)

        bsdf = nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.location = (0, 0)
        links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])

        col = m.get("baseColor", [0.8, 0.8, 0.8, 1.0])
        bsdf.inputs["Base Color"].default_value = (col[0], col[1], col[2], 1.0)
        bsdf.inputs["Roughness"].default_value = float(m.get("roughness", 0.7))
        bsdf.inputs["Metallic"].default_value = float(m.get("metallic", 0.0))

        alpha = float(m.get("alpha", 1.0))
        if m.get("isWater", False):
            bsdf.inputs["Roughness"].default_value = 0.08
            if "Alpha" in bsdf.inputs:
                bsdf.inputs["Alpha"].default_value = 0.82
            if "IOR" in bsdf.inputs:
                bsdf.inputs["IOR"].default_value = 1.333
        elif alpha < 0.99:
            if "Alpha" in bsdf.inputs:
                bsdf.inputs["Alpha"].default_value = alpha

        emiss = m.get("emissionColor", [0.0, 0.0, 0.0, 1.0])
        if emiss[0] + emiss[1] + emiss[2] > 0.01:
            if "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = (emiss[0], emiss[1], emiss[2], 1.0)
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = 1.0

        tex_path = m.get("textureFile", "")
        if tex_path and os.path.exists(tex_path):
            img = loaded_images.get(tex_path)
            if img is None:
                img = bpy.data.images.load(tex_path, check_existing=True)
                loaded_images[tex_path] = img

            tex_node = nodes.new("ShaderNodeTexImage")
            tex_node.location = (-520, 120)
            tex_node.image = img

            # Tint texture by _BaseColor (URP multiplies _BaseMap * _BaseColor)
            if abs(col[0] - 1.0) > 0.02 or abs(col[1] - 1.0) > 0.02 or abs(col[2] - 1.0) > 0.02:
                mix_node = nodes.new("ShaderNodeMix")
                mix_node.data_type = "RGBA"
                mix_node.blend_type = "MULTIPLY"
                mix_node.location = (-230, 120)
                mix_node.inputs["Factor"].default_value = 1.0
                mix_node.inputs[7].default_value = (col[0], col[1], col[2], 1.0)
                links.new(tex_node.outputs["Color"], mix_node.inputs[6])
                links.new(mix_node.outputs[2], bsdf.inputs["Base Color"])
            else:
                links.new(tex_node.outputs["Color"], bsdf.inputs["Base Color"])

        materials.append(mat)

    return materials


def build_meshes(mesh_entries, bin_data, materials):
    blender_meshes = []

    for idx, entry in enumerate(mesh_entries):
        vcount = int(entry["vertexCount"])
        pos_off = int(entry["posOffsetBytes"])
        norm_off = int(entry["normOffsetBytes"])
        uv_off = int(entry["uvOffsetBytes"])

        pos_floats = struct.unpack_from(f"<{vcount * 3}f", bin_data, pos_off)
        verts = [(pos_floats[i], pos_floats[i + 1], pos_floats[i + 2]) for i in range(0, vcount * 3, 3)]

        all_faces = []
        face_mat_indices = []
        used_mat_slots = []
        mat_to_slot = {}

        for sub in entry.get("submeshes", []):
            icount = int(sub["indexCount"])
            ioff = int(sub["indexOffsetBytes"])
            mat_idx = int(sub["materialIndex"])
            if mat_idx not in mat_to_slot:
                mat_to_slot[mat_idx] = len(used_mat_slots)
                used_mat_slots.append(mat_idx)
            slot = mat_to_slot[mat_idx]

            tris = struct.unpack_from(f"<{icount}i", bin_data, ioff)
            for t in range(0, icount - 2, 3):
                a, b, c = tris[t], tris[t + 1], tris[t + 2]
                if a != b and b != c and a != c:
                    all_faces.append((a, b, c))
                    face_mat_indices.append(slot)

        me = bpy.data.meshes.new(entry.get("name") or f"Mesh_{idx}")
        me.from_pydata(verts, [], all_faces)

        for m_idx in used_mat_slots:
            if 0 <= m_idx < len(materials):
                me.materials.append(materials[m_idx])
            else:
                me.materials.append(None)

        if face_mat_indices and len(me.polygons) == len(face_mat_indices):
            me.polygons.foreach_set("material_index", face_mat_indices)

        if entry.get("hasUVs", False):
            uv_floats = struct.unpack_from(f"<{vcount * 2}f", bin_data, uv_off)
            uv_layer = me.uv_layers.new(name="UVMap")
            loop_uvs = []
            for loop in me.loops:
                vi = loop.vertex_index
                loop_uvs.append(uv_floats[vi * 2])
                loop_uvs.append(uv_floats[vi * 2 + 1])
            uv_layer.data.foreach_set("uv", loop_uvs)

        if entry.get("hasNormals", False):
            norm_floats = struct.unpack_from(f"<{vcount * 3}f", bin_data, norm_off)
            # Apply smooth shading flag cleanly without brittle corner normal overrides
            me.polygons.foreach_set("use_smooth", [False] * len(me.polygons))

        me.update()
        blender_meshes.append(me)

    return blender_meshes


def to_matrix4x4(flat16):
    return Matrix((
        (flat16[0], flat16[1], flat16[2], flat16[3]),
        (flat16[4], flat16[5], flat16[6], flat16[7]),
        (flat16[8], flat16[9], flat16[10], flat16[11]),
        (flat16[12], flat16[13], flat16[14], flat16[15]),
    ))


def setup_camera_and_lighting(manifest, root_col):
    light_col = get_or_create_collection("Lighting_And_Camera", root_col)

    sun_entries = manifest.get("lights", [])
    if sun_entries:
        for le in sun_entries:
            ldata = bpy.data.lights.new(name=le.get("name", "Sun"), type="SUN")
            c = le.get("color", [1.0, 0.95, 0.85])
            ldata.color = (c[0], c[1], c[2])
            ldata.energy = max(1.5, float(le.get("intensity", 1.2)) * 2.2)
            lobj = bpy.data.objects.new(name=le.get("name", "Sun"), object_data=ldata)
            lobj.matrix_world = to_matrix4x4(le["matrix4x4"])
            light_col.objects.link(lobj)
    else:
        ldata = bpy.data.lights.new(name="GoldenHour_Sun", type="SUN")
        ldata.energy = 3.0
        lobj = bpy.data.objects.new(name="GoldenHour_Sun", object_data=ldata)
        lobj.rotation_euler = (0.85, 0.2, 0.55)
        light_col.objects.link(lobj)

    # Warm sky world shader
    world = bpy.data.worlds.new("Peatland_Sky")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.36, 0.44, 0.52, 1.0)
        bg.inputs[1].default_value = 0.8

    # Isometric overview camera aimed at 32x32 center (32, 32, 0 in Blender)
    cam_data = bpy.data.cameras.new(name="Overview_Camera")
    cam_data.clip_start = 0.2
    cam_data.clip_end = 500.0
    cam_obj = bpy.data.objects.new(name="Overview_Camera", object_data=cam_data)
    cam_obj.location = (32.0, -24.0, 44.0)
    direction = (Matrix.Translation((32.0, 32.0, 0.0)).to_translation() - cam_obj.location).normalized()
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    light_col.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj


def main():
    argv = sys.argv
    if "--" not in argv:
        raise RuntimeError("Missing '--' arguments")
    args = argv[argv.index("--") + 1:]
    manifest_path, blend_out, glb_out, preview_out = args[0], args[1], args[2], args[3]

    with open(manifest_path, "r", encoding="utf-8-sig") as f:
        manifest = json.load(f)
    with open(manifest["binFile"], "rb") as f:
        bin_data = f.read()

    clear_scene()
    scene = bpy.context.scene
    root_col = scene.collection

    materials = build_materials(manifest.get("materials", []))
    meshes = build_meshes(manifest.get("meshes", []), bin_data, materials)

    for idx, obj_entry in enumerate(manifest.get("objects", [])):
        mesh_idx = int(obj_entry["meshIndex"])
        if mesh_idx < 0 or mesh_idx >= len(meshes):
            continue

        col_name = obj_entry.get("collection") or "Environment_Other"
        col = get_or_create_collection(col_name, root_col)

        obj = bpy.data.objects.new(obj_entry.get("name") or f"Obj_{idx}", meshes[mesh_idx])
        obj.matrix_world = to_matrix4x4(obj_entry["matrix4x4"])
        col.objects.link(obj)

        # Ensure per-object material overrides if different from base mesh slot order
        overrides = obj_entry.get("overrideMaterials", [])
        if overrides and len(overrides) == len(obj.material_slots):
            for slot_i, mat_i in enumerate(overrides):
                if 0 <= mat_i < len(materials) and obj.material_slots[slot_i].material != materials[mat_i]:
                    obj.material_slots[slot_i].link = "OBJECT"
                    obj.material_slots[slot_i].material = materials[mat_i]

    setup_camera_and_lighting(manifest, root_col)

    # Pack all textures so the .blend file is 100% self-contained
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=blend_out)
    print(f"[BLENDER_EXPORT] Saved .blend: {blend_out} | Objects={len(bpy.data.objects)} | Meshes={len(bpy.data.meshes)}")

    # Also export .glb
    try:
        bpy.ops.export_scene.gltf(filepath=glb_out, export_format="GLB")
        print(f"[BLENDER_EXPORT] Saved .glb: {glb_out}")
    except Exception as ex:
        print(f"[BLENDER_EXPORT] GLB export warning: {ex}")

    # Render quick EEVEE verification preview
    try:
        scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
    except Exception:
        scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.filepath = preview_out
    bpy.ops.render.render(write_still=True)
    print(f"[BLENDER_EXPORT] Rendered preview: {preview_out}")


if __name__ == "__main__":
    main()
