"""
Headless Blender converter for Virtual Museum backend (Windows & Linux Docker).
Usage:
  blender -b input.blend --python scripts/convert_blend_room.py -- --out-glb /path/to/room.glb --presets-json /path/to/lighting_presets.json --key room_key

What it does:
  1. Extracts all AREA / SPOT / POINT / SUN lights in exact Unity glTFast local coordinates (-bx, bz, -by)
     and HDR Emission Strength of all emissive materials.
  2. Estimates Sky / Equator / Ground ambient colors from the World shader & dominant light tones.
  3. Merges the extracted room lighting preset into lighting_presets.json atomically.
  4. Optimizes oversized textures (> 2048 px) cleanly so large scenes (castles, halls, courtyards)
     export into compact, fast-loading .glb files.
  5. Exports clean glTF 2.0 binary (.glb) with Y-up and applied modifiers.
"""

import bpy
import json
import math
import os
import sys
from mathutils import Vector

MAX_TEX_DIM = 2048


def parse_args():
    argv = sys.argv
    if "--" not in argv:
        raise RuntimeError("Missing '--' separator for Blender script arguments")
    args = argv[argv.index("--") + 1 :]
    out = {}
    i = 0
    while i < len(args):
        if args[i].startswith("--") and i + 1 < len(args):
            out[args[i][2:]] = args[i + 1]
            i += 2
        else:
            i += 1
    for req in ("out-glb", "presets-json", "key"):
        if req not in out:
            raise RuntimeError(f"Missing required argument --{req}")
    return out


def bl_to_unity_vec(v):
    # Verified Blender -> glTF -> Unity glTFast coordinate transform: (-bx, bz, -by)
    return [round(-float(v[0]), 4), round(float(v[2]), 4), round(-float(v[1]), 4)]


def extract_lighting():
    lights = []
    has_sun = False
    r_sum = g_sum = b_sum = w_sum = 0.0

    for obj in bpy.data.objects:
        if obj.type != "LIGHT" or obj.data is None:
            continue
        ld = obj.data
        ltype = ld.type  # AREA, SPOT, POINT, SUN
        if ltype not in ("AREA", "SPOT", "POINT", "SUN"):
            continue
        if ltype == "SUN":
            has_sun = True

        mat = obj.matrix_world
        loc = mat.to_translation()
        # Blender lights shine along local -Z
        fwd = (mat.to_3x3() @ Vector((0.0, 0.0, -1.0))).normalized()
        col = [round(float(ld.color[0]), 3), round(float(ld.color[1]), 3), round(float(ld.color[2]), 3)]
        energy = float(getattr(ld, "energy", 10.0))

        entry = {
            "name": obj.name,
            "type": ltype,
            "energy": round(energy, 2),
            "color": col,
            "pos": bl_to_unity_vec(loc),
            "dir": bl_to_unity_vec(fwd),
        }
        if ltype == "SPOT":
            entry["spotDeg"] = round(math.degrees(float(getattr(ld, "spot_size", math.radians(60.0)))), 1)
        elif ltype == "AREA":
            sz = float(getattr(ld, "size", 1.0))
            szy = float(getattr(ld, "size_y", sz)) if getattr(ld, "shape", "SQUARE") in ("RECTANGLE", "ELLIPSE") else sz
            entry["size"] = round(sz, 3)
            entry["sizeY"] = round(szy, 3)

        lights.append(entry)

        weight = max(1.0, min(energy, 500.0))
        r_sum += col[0] * weight
        g_sum += col[1] * weight
        b_sum += col[2] * weight
        w_sum += weight

    # Extract HDR emissive strengths lost by glTF 2.0 (which clamps emissiveFactor to 1.0)
    emissives = []
    for mat in bpy.data.materials:
        if not mat.use_nodes or mat.node_tree is None:
            continue
        for node in mat.node_tree.nodes:
            if node.type == "BSDF_PRINCIPLED":
                em_str_inp = node.inputs.get("Emission Strength")
                em_col_inp = node.inputs.get("Emission Color") or node.inputs.get("Emission")
                if em_str_inp is not None:
                    strength = float(em_str_inp.default_value)
                    if strength > 0.15:
                        c = em_col_inp.default_value if em_col_inp is not None else (1.0, 1.0, 1.0, 1.0)
                        emissives.append({
                            "name": mat.name,
                            "strength": round(strength, 3),
                            "color": [round(float(c[0]), 3), round(float(c[1]), 3), round(float(c[2]), 3)],
                        })
                        break
            elif node.type == "EMISSION":
                strength = float(node.inputs["Strength"].default_value)
                if strength > 0.15:
                    c = node.inputs["Color"].default_value
                    emissives.append({
                        "name": mat.name,
                        "strength": round(strength, 3),
                        "color": [round(float(c[0]), 3), round(float(c[1]), 3), round(float(c[2]), 3)],
                    })
                    break

    # Compute balanced Trilight ambient from dominant light tone & world background
    avg_r, avg_g, avg_b = (r_sum / w_sum, g_sum / w_sum, b_sum / w_sum) if w_sum > 0 else (0.96, 0.94, 0.90)

    # Blend gently with World background color if present
    world = bpy.context.scene.world
    if world and world.use_nodes and world.node_tree:
        for n in world.node_tree.nodes:
            if n.type == "BACKGROUND":
                wc = n.inputs["Color"].default_value
                ws = float(n.inputs["Strength"].default_value)
                if ws > 0.05 and (wc[0] + wc[1] + wc[2]) > 0.05:
                    avg_r = avg_r * 0.72 + float(wc[0]) * 0.28
                    avg_g = avg_g * 0.72 + float(wc[1]) * 0.28
                    avg_b = avg_b * 0.72 + float(wc[2]) * 0.28
                break

    base_sky = 0.46 if has_sun else 0.42
    sky = [round(min(0.62, max(0.18, avg_r * base_sky)), 3),
           round(min(0.62, max(0.18, avg_g * base_sky)), 3),
           round(min(0.62, max(0.18, avg_b * base_sky)), 3)]
    equator = [round(c * 0.72, 3) for c in sky]
    ground = [round(c * 0.42, 3) for c in sky]

    return {
        "sky": sky,
        "equator": equator,
        "ground": ground,
        "exposure": 0.90 if not has_sun else 0.88,
        "reflectionIntensity": 1.28,
        "hasSun": has_sun,
        "lights": lights,
        "emissives": emissives,
    }


def optimize_textures():
    resized = 0
    for img in list(bpy.data.images):
        try:
            w, h = img.size[0], img.size[1]
            if w <= 0 or h <= 0:
                continue
            if w > MAX_TEX_DIM or h > MAX_TEX_DIM:
                scale = MAX_TEX_DIM / float(max(w, h))
                nw = max(64, int(round(w * scale)))
                nh = max(64, int(round(h * scale)))
                img.scale(nw, nh)
                resized += 1
        except Exception as exc:
            print(f"[convert_blend_room] Skip texture resize '{img.name}': {exc}")
    if resized:
        print(f"[convert_blend_room] Resized {resized} oversized textures to <= {MAX_TEX_DIM}px")


def merge_preset(presets_json_path, key, preset):
    data = {}
    if os.path.exists(presets_json_path):
        try:
            with open(presets_json_path, "r", encoding="utf-8") as f:
                raw = json.load(f)
                if isinstance(raw, dict):
                    data = raw
        except Exception as exc:
            print(f"[convert_blend_room] Warning reading existing presets: {exc}")

    data[key.lower()] = preset
    os.makedirs(os.path.dirname(presets_json_path), exist_ok=True)
    tmp_path = presets_json_path + f".{os.getpid()}.tmp"
    with open(tmp_path, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
    os.replace(tmp_path, presets_json_path)


def main():
    args = parse_args()
    out_glb = os.path.abspath(args["out-glb"])
    presets_json = os.path.abspath(args["presets-json"])
    key = args["key"].strip().lower()

    preset = extract_lighting()
    merge_preset(presets_json, key, preset)
    optimize_textures()

    os.makedirs(os.path.dirname(out_glb), exist_ok=True)
    export_kwargs = dict(
        filepath=out_glb,
        export_format="GLB",
        export_yup=True,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
        export_cameras=False,
        export_lights=False,
        export_image_format="JPEG",
        export_jpeg_quality=85,
    )
    try:
        valid_props = set(bpy.ops.export_scene.gltf.get_rna_type().properties.keys())
        filtered_kwargs = {k: v for k, v in export_kwargs.items() if k in valid_props}
        bpy.ops.export_scene.gltf(**filtered_kwargs)
    except Exception:
        export_kwargs.pop("export_jpeg_quality", None)
        bpy.ops.export_scene.gltf(**export_kwargs)

    size_bytes = os.path.getsize(out_glb) if os.path.exists(out_glb) else 0
    summary = {
        "ok": True,
        "key": key,
        "sizeBytes": size_bytes,
        "lightsCount": len(preset["lights"]),
        "emissivesCount": len(preset["emissives"]),
        "hasSun": preset["hasSun"],
    }
    print("CONVERT_RESULT_JSON:" + json.dumps(summary, ensure_ascii=False))


if __name__ == "__main__":
    main()
