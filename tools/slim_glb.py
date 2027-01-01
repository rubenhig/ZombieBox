#!/usr/bin/env python3
"""Aligera un personaje GLB: deja solo las animaciones y mallas que se usan.

Los de KayKit traen 75 animaciones cada uno (unos 4 MB). Uso:
  tools/slim_glb.py entrada.glb salida.glb [--animations A,B,...] [--drop MallaA,MallaB] [--bare]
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

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("source"); parser.add_argument("target")
    parser.add_argument("--animations", default=""); parser.add_argument("--drop", default="")
    parser.add_argument("--bare", action="store_true", help="sin texturas: se dan aparte")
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
