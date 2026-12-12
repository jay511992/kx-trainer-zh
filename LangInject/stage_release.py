#!/usr/bin/env python3
"""Stage full localization release package into dist/."""
from __future__ import annotations

import hashlib
import json
import shutil
import zipfile
from pathlib import Path

from lang_paths import web_shell_css_name, web_shell_js_path, web_shell_kxj_path, wwwroot_dir

ROOT = Path(__file__).resolve().parent
BUILD = ROOT / "_build"
WWWROOT = wwwroot_dir()
DIST = ROOT / "dist"
ZIP_PATH = DIST / "lang-pack.zip"

ROOT_FILES = [
    "汉化说明.txt",
    "汉化更新指南.md",
]

WWWROOT_FILES = [
    "main-shell.html",
    f"assets/{web_shell_kxj_path(WWWROOT).name}",
    f"assets/{web_shell_css_name(WWWROOT)}",
]


def copy_file(src: Path, rel: str, staged: list[str]) -> None:
    dst = DIST / rel.replace("/", "\\")
    dst.parent.mkdir(parents=True, exist_ok=True)
    dst.write_bytes(src.read_bytes())
    staged.append(rel.replace("\\", "/"))


def main() -> int:
    if DIST.resolve().parent != ROOT.resolve():
        raise ValueError(f"Invalid release staging directory: {DIST}")
    if DIST.exists():
        shutil.rmtree(DIST)
    DIST.mkdir(parents=True)

    staged: list[str] = []

    for rel in WWWROOT_FILES:
        src = WWWROOT / rel
        if not src.exists():
            print(f"ERROR: missing wwwroot file {rel}")
            return 1
        copy_file(src, f"app/wwwroot/{rel}", staged)

    for name in ROOT_FILES:
        src = ROOT / name
        if not src.exists():
            print(f"ERROR: missing root file {name}")
            return 1
        copy_file(src, name, staged)

    original_wwwroot_sha256: dict[str, str] = {}
    original_html_backup = WWWROOT / "main-shell.html.bak"
    if not original_html_backup.is_file():
        print(f"ERROR: missing clean vendor HTML backup: {original_html_backup}")
        return 1
    original_js_backup = web_shell_js_path(WWWROOT).with_suffix(".js.bak")
    if not original_js_backup.is_file():
        print(f"ERROR: missing clean vendor JS backup: {original_js_backup}")
        return 1
    for path in sorted((WWWROOT / "assets").rglob("*")):
        if not path.is_file() or path.suffix.lower() == ".kxj" or path.name.endswith(".js.bak"):
            continue
        relative = path.relative_to(WWWROOT).as_posix()
        original_path = original_js_backup if path == web_shell_js_path(WWWROOT) else path
        original_wwwroot_sha256[relative] = hashlib.sha256(original_path.read_bytes()).hexdigest()

    original_wwwroot_sha256["main-shell.html"] = hashlib.sha256(original_html_backup.read_bytes()).hexdigest()

    manifest = {
        "version": "universal-web",
        "target_version": "any",
        "mode": "web",
        "shell_js": web_shell_kxj_path(WWWROOT).with_suffix(".js").name,
        "original_wwwroot_sha256": original_wwwroot_sha256,
        "files": staged,
        "sha256": {rel: hashlib.sha256((DIST / rel).read_bytes()).hexdigest() for rel in staged},
    }
    manifest_path = DIST / "manifest.json"
    manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    staged.append("manifest.json")

    with zipfile.ZipFile(ZIP_PATH, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        for rel in staged:
            file_path = DIST / rel.replace("/", "\\")
            zf.write(file_path, rel.replace("\\", "/"))

    print(f"Staged {len(staged)} files -> {DIST}")
    print(f"Created {ZIP_PATH} ({ZIP_PATH.stat().st_size:,} bytes)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
