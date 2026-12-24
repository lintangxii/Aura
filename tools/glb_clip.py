#!/usr/bin/env python3
"""List or extract one animation from a self-contained, core glTF 2.0 GLB."""
import argparse
import json
import os
from pathlib import Path
import struct


def read_glb(src):
    magic, version, size, length, kind = struct.unpack("<4sIII4s", src.read(20))
    if (magic, version, kind) != (b"glTF", 2, b"JSON") or size != os.fstat(src.fileno()).st_size:
        raise ValueError("Expected a complete GLB 2.0 file")
    if length > size - 28:
        raise ValueError("Invalid JSON chunk length")
    doc = json.loads(src.read(length))
    length, kind = struct.unpack("<I4s", src.read(8))
    if kind != b"BIN\0" or src.tell() + length != size:
        raise ValueError("Expected one embedded binary chunk")
    buffers = doc["buffers"]
    if len(buffers) != 1 or "uri" in buffers[0] or not 0 <= length - buffers[0]["byteLength"] <= 3:
        raise ValueError("Expected one embedded buffer")
    return doc, src.tell()


def references(doc):
    """Yield (container, key) for each core accessor reference."""
    for mesh in doc.get("meshes", []):
        for p in mesh["primitives"]:
            if "indices" in p:
                yield p, "indices"
            for attrs in [p["attributes"], *p.get("targets", [])]:
                for key in attrs:
                    yield attrs, key
    for skin in doc.get("skins", []):
        if "inverseBindMatrices" in skin:
            yield skin, "inverseBindMatrices"
    for sampler in doc["animations"][0]["samplers"]:
        yield sampler, "input"
        yield sampler, "output"


def compact(doc, name):
    # Extensions can store additional accessor or bufferView indices.
    if doc.get("extensionsUsed") or doc.get("extensionsRequired"):
        raise ValueError("Cannot safely remap extension data. Use an extension-free GLB.")
    matches = [a for a in doc["animations"] if a.get("name") == name]
    if len(matches) != 1:
        raise ValueError(f"Found {len(matches)} clips named {name!r}. Use --list for exact names.")
    doc["animations"] = matches

    refs = list(references(doc))
    kept = sorted({obj[key] for obj, key in refs})
    mapping = {old: new for new, old in enumerate(kept)}
    doc["accessors"] = [doc["accessors"][i] for i in kept]
    for obj, key in refs:
        obj[key] = mapping[obj[key]]

    views = []
    for acc in doc["accessors"]:
        if "bufferView" in acc:
            views.append(acc)
        if "sparse" in acc:
            views.extend([acc["sparse"]["indices"], acc["sparse"]["values"]])
    for image in doc.get("images", []):
        if "bufferView" in image:
            views.append(image)
        elif not image.get("uri", "").startswith("data:"):
            raise ValueError("External image files are not supported")

    kept = sorted({obj["bufferView"] for obj in views})
    mapping = {old: new for new, old in enumerate(kept)}
    doc["bufferViews"] = [doc["bufferViews"][i] for i in kept]
    for obj in views:
        obj["bufferView"] = mapping[obj["bufferView"]]

    # Keep each entire view, including strided attributes shared by accessors.
    ranges = []
    total = 0
    for view in doc["bufferViews"]:
        start, length = view.get("byteOffset", 0), view["byteLength"]
        if view["buffer"] != 0 or start < 0 or length <= 0 or start + length > doc["buffers"][0]["byteLength"]:
            raise ValueError("Invalid buffer view range")
        ranges.append((start, length))
        view["byteOffset"] = total
        total += length + (-length % 4)
    doc["buffers"][0]["byteLength"] = total
    return ranges


def write_glb(src, offset, doc, ranges, output):
    data = json.dumps(doc, separators=(",", ":"), ensure_ascii=False).encode()
    data += b" " * (-len(data) % 4)
    size = doc["buffers"][0]["byteLength"]
    # Exclusive creation protects the original and any previous exports.
    dst = output.open("xb")
    try:
        with dst:
            dst.write(struct.pack("<4sIII4s", b"glTF", 2, 28 + len(data) + size, len(data), b"JSON"))
            dst.write(data)
            dst.write(struct.pack("<I4s", size, b"BIN\0"))
            for start, length in ranges:
                src.seek(offset + start)
                remaining = length
                while remaining:
                    block = src.read(min(remaining, 1024 * 1024))
                    if not block:
                        raise ValueError("Truncated input")
                    dst.write(block)
                    remaining -= len(block)
                dst.write(b"\0" * (-length % 4))
    except BaseException:
        output.unlink(missing_ok=True)
        raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--list", action="store_true", help="print embedded clip names")
    mode.add_argument("--clip", help="exact embedded animation name")
    parser.add_argument("-o", "--output", type=Path, help="new .glb file")
    args = parser.parse_args()
    if args.list == bool(args.output):
        parser.error("Supply --output only when extracting with --clip")
    try:
        with args.source.open("rb") as src:
            doc, offset = read_glb(src)
            if not doc.get("animations"):
                raise ValueError("No embedded animations")
            if args.list:
                for i, anim in enumerate(doc["animations"], 1):
                    print(i, anim.get("name", "(unnamed)"))
                return
            ranges = compact(doc, args.clip)
            write_glb(src, offset, doc, ranges, args.output)
        print(f"{args.output} ({args.output.stat().st_size:,} bytes) — {args.clip}")
    except (OSError, ValueError, KeyError, IndexError, struct.error) as error:
        parser.error(str(error))


if __name__ == "__main__":
    main()
