"""Package a Unity WebGL build into a new Vercel Build Output directory."""

import argparse
import gzip
import hashlib
import json
from pathlib import Path
import shutil


def package(build, output):
    html = (build / "index.html").read_text(encoding="utf-8-sig")
    for marker in ('const dataParts = null;', 'const buildUrl = "Build";'):
        if html.count(marker) != 1:
            raise ValueError("Missing RhythmMachine template marker: " + marker)

    build_files = sorted((build / "Build").iterdir())
    data_file, = (p for p in build_files if ".data." in p.name)
    digest = hashlib.sha256(html.encode())
    for file in build_files:
        digest.update(file.name.encode())
        with file.open("rb") as stream:
            digest.update(hashlib.file_digest(stream, "sha256").digest())
    version = digest.hexdigest()[:16]
    static = output / "static"
    assets = static / "Build" / version
    output.mkdir(parents=True, exist_ok=False)
    assets.mkdir(parents=True)
    parts = []
    # Each HTTP response is a complete gzip stream. Browsers decode it before
    # the page verifies the original bytes; Unity receives the raw archive.
    with gzip.open(data_file, "rb") as stream:
        while chunk := stream.read(8 * 1024 * 1024):
            if not parts and not chunk.startswith(b"UnityWebData1.0\0"):
                raise ValueError("Unexpected Unity data format")
            name = f"data-{len(parts)}.bin"
            (assets / name).write_bytes(gzip.compress(chunk, compresslevel=6, mtime=0))
            parts.append({"name": name, "size": len(chunk), "sha256": hashlib.sha256(chunk).hexdigest()})
    if not parts:
        raise ValueError("Empty Unity archive")
    for file in build_files:
        if file != data_file:
            shutil.copy2(file, assets / file.name)
    for item in build.iterdir():
        if item.is_dir() and item.name != "Build":
            shutil.copytree(item, static / item.name)
        elif item.is_file() and item.name != "index.html":
            shutil.copy2(item, static / item.name)
    html = html.replace('const buildUrl = "Build";', f'const buildUrl = "Build/{version}";')
    html = html.replace("const dataParts = null;", "const dataParts = " + json.dumps(parts) + ";")
    (static / "index.html").write_text(html, encoding="utf-8")
    config = {
        "version": 3,
        "routes": [
            {"src": r"/Build/[^/]+/data-[0-9]+\.bin$", "continue": True, "headers": {
                "Content-Encoding": "gzip", "Cache-Control": "public, max-age=31536000, immutable",
            }},
            {"handle": "filesystem"},
        ],
        "overrides": {
            p.relative_to(static).as_posix(): {"contentType": "application/octet-stream"}
            for p in assets.iterdir() if p.suffix != ".js"
        },
    }
    (output / "config.json").write_text(json.dumps(config), encoding="utf-8")
    print(f"Build {version}: {len(parts)} independently compressed and checksummed parts.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("build", type=Path, help="Unity WebGL player directory containing index.html")
    parser.add_argument("output", type=Path, help="New .vercel/output directory")
    args = parser.parse_args()
    package(args.build, args.output)
