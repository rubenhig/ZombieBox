#!/usr/bin/env python3
"""Aligera un personaje GLB: deja solo las animaciones y mallas que se usan.

Los de KayKit traen 75 animaciones cada uno (unos 4 MB). Uso:
  tools/slim_glb.py entrada.glb salida.glb [--animations A,B,...] [--drop MallaA,MallaB] [--bare | --flat] [--lean]
Sin --animations se quedan sin ninguna: las toman de otro modelo con el mismo esqueleto.
"""
import argparse, json, struct

def load(path):
    data = open(path, "rb").read()
    size = struct.unpack("<I", data[12:16])[0]
    return json.loads(data[20:20 + size]), data[28 + size:]

def save(path, doc, blob):
    text = json.dumps(doc, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    blob += b"\0" * (-len(blob) % 4)
    with open(path, "wb") as out:
        out.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(blob)))
        out.write(struct.pack("<I4s", len(text), b"JSON") + text)
        out.write(struct.pack("<I4s", len(blob), b"BIN\0") + blob)

def values(doc, blob, index, width):
    """Los números de un accessor: su formato, dónde empieza y las filas."""
    accessor = doc["accessors"][index]
    view = doc["bufferViews"][accessor["bufferView"]]
    form = f"<{width}{ {5121: 'B', 5123: 'H', 5126: 'f'}[accessor['componentType']]}"
    start, size = view.get("byteOffset", 0) + accessor.get("byteOffset", 0), struct.calcsize(form)
    return form, start, [struct.unpack_from(form, blob, start + i * size) for i in range(accessor["count"])]

def lean(doc, blob):
    """Quita los huesos que no mueven ninguna malla ni sujetan nada, y las pistas que siempre valen lo de reposo."""
    blob, nodes, skin = bytearray(blob), doc["nodes"], doc["skins"][0]
    useless = {i for i in skin["joints"] if "IK" in nodes[i]["name"] or nodes[i]["name"].startswith("control-")}
    for node in nodes:
        if "children" in node: node["children"] = [c for c in node["children"] if c not in useless]
    old, skin["joints"] = skin["joints"], [j for j in skin["joints"] if j not in useless]
    form, start, rows = values(doc, blob, skin["inverseBindMatrices"], 16)
    for i, joint in enumerate(skin["joints"]): struct.pack_into(form, blob, start + i * 64, *rows[old.index(joint)])
    doc["accessors"][skin["inverseBindMatrices"]]["count"] = len(skin["joints"])
    for mesh in doc["meshes"]:
        for p in mesh["primitives"]:
            weights = values(doc, blob, p["attributes"]["WEIGHTS_0"], 4)[2]
            form, start, rows = values(doc, blob, p["attributes"]["JOINTS_0"], 4)
            for i, (row, weight) in enumerate(zip(rows, weights)):
                moved = []
                for j, w in zip(row, weight):
                    if w > 0 and old[j] in useless: raise SystemExit(f"{nodes[old[j]]['name']} mueve la malla")
                    moved.append(skin["joints"].index(old[j]) if w > 0 else 0)
                struct.pack_into(form, blob, start + i * struct.calcsize(form), *moved)

    rest = {"translation": [0, 0, 0], "rotation": [0, 0, 0, 1], "scale": [1, 1, 1]}
    moving = set()
    for a in doc.get("animations", []):
        for c in a["channels"]:
            bone, path = c["target"]["node"], c["target"]["path"]
            still = nodes[bone].get(path, rest[path])
            rows = values(doc, blob, a["samplers"][c["sampler"]]["output"], len(still))[2]
            if any(min(max(abs(x - y) for x, y in zip(row, still)), max(abs(x + y) for x, y in zip(row, still)) if path == "rotation" else 9) > 5e-4 for row in rows): moving.add((bone, path))
    for a in doc.get("animations", []):
        a["channels"] = [c for c in a["channels"] if c["target"]["node"] not in useless and (c["target"]["node"], c["target"]["path"]) in moving]
        used = sorted({c["sampler"] for c in a["channels"]})
        a["samplers"] = [a["samplers"][i] for i in used]
        for c in a["channels"]: c["sampler"] = used.index(c["sampler"])
    # Los nodos quitados, fuera también, y los números de los que quedan.
    left = [i for i in range(len(nodes)) if i not in useless]
    doc["nodes"] = [nodes[i] for i in left]
    for node in doc["nodes"]:
        if "children" in node:
            node["children"] = [left.index(c) for c in node["children"]]
            if not node["children"]: del node["children"]
    skin["joints"] = [left.index(j) for j in skin["joints"]]
    if "skeleton" in skin: skin["skeleton"] = left.index(skin["skeleton"])
    for scene in doc["scenes"]: scene["nodes"] = [left.index(n) for n in scene["nodes"]]
    for a in doc.get("animations", []):
        for c in a["channels"]: c["target"]["node"] = left.index(c["target"]["node"])
    print(f"{doc['meshes'][0]['name']}: {len(skin['joints'])} huesos, {len(moving)} pistas por animación")
    return bytes(blob)

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("source"); parser.add_argument("target")
    parser.add_argument("--animations", default=""); parser.add_argument("--drop", default="")
    parser.add_argument("--bare", action="store_true", help="sin texturas: se dan aparte")
    parser.add_argument("--flat", action="store_true", help="solo la textura de color")
    parser.add_argument("--lean", action="store_true", help="sin huesos de control ni pistas que no se mueven: animar cuesta la cuarta parte")
    args = parser.parse_args()
    doc, blob = load(args.source)
    keep, drop = set(filter(None, args.animations.split(","))), set(filter(None, args.drop.split(",")))
    missing = keep - {a["name"] for a in doc.get("animations", [])} | drop - {n["name"] for n in doc["nodes"]}
    if missing: raise SystemExit(f"no están en {args.source}: {missing}")

    doc["animations"] = [a for a in doc.get("animations", []) if a["name"] in keep]
    if not doc["animations"]: del doc["animations"]
    for node in doc["nodes"]:
        if node["name"] in drop: node.pop("mesh", None)
    if args.bare:
        for key in ("images", "textures", "samplers"): doc.pop(key, None)
        for m in doc["materials"]: m["pbrMetallicRoughness"] = {k: v for k, v in m.get("pbrMetallicRoughness", {}).items() if not k.endswith("Texture")}
    if args.flat:
        for m in doc["materials"]: m.get("pbrMetallicRoughness", {}).pop("metallicRoughnessTexture", None)
        colors = [m["pbrMetallicRoughness"]["baseColorTexture"] for m in doc["materials"] if "baseColorTexture" in m.get("pbrMetallicRoughness", {})]
        images = sorted({doc["textures"][c["index"]]["source"] for c in colors})
        for c in colors: c["index"] = images.index(doc["textures"][c["index"]]["source"])
        doc["images"], doc["textures"] = [doc["images"][i] for i in images], [{"source": i} for i in range(len(images))]
        doc.pop("samplers", None)
    if args.lean: blob = lean(doc, blob)
    # Las mallas que ya nadie usa, y los números de las que quedan.
    used = sorted({n["mesh"] for n in doc["nodes"] if "mesh" in n})
    doc["meshes"] = [doc["meshes"][i] for i in used]
    for node in doc["nodes"]:
        if "mesh" in node: node["mesh"] = used.index(node["mesh"])

    # Cada sitio que apunta a un bloque de datos: (diccionario, clave).
    refs = []
    for mesh in doc["meshes"]:
        for p in mesh["primitives"]:
            refs += [(p["attributes"], k) for k in p["attributes"]] + ([(p, "indices")] if "indices" in p else [])
    refs += [(s, "inverseBindMatrices") for s in doc.get("skins", [])]
    for a in doc.get("animations", []):
        refs += [(s, k) for s in a["samplers"] for k in ("input", "output")]
    accessors = sorted({d[k] for d, k in refs})
    for d, k in refs: d[k] = accessors.index(d[k])
    doc["accessors"] = [doc["accessors"][i] for i in accessors]

    owners = doc["accessors"] + [i for i in doc.get("images", []) if "bufferView" in i]
    views = sorted({o["bufferView"] for o in owners})
    for o in owners: o["bufferView"] = views.index(o["bufferView"])
    packed, kept = b"", []
    for i in views:
        view = doc["bufferViews"][i]
        start = view.get("byteOffset", 0)
        packed += b"\0" * (-len(packed) % 4)
        kept.append({**view, "byteOffset": len(packed)})
        packed += blob[start:start + view["byteLength"]]
    doc["bufferViews"], doc["buffers"] = kept, [{"byteLength": len(packed)}]
    save(args.target, doc, packed)

main()
