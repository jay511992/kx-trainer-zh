#!/usr/bin/env python3
"""Verify encrypted artifacts decrypt with the current build secrets."""
from __future__ import annotations

import subprocess
import sys
from pathlib import Path

from lang_paths import web_shell_js_path, web_shell_kxj_path, wwwroot_dir

ROOT = Path(__file__).resolve().parent
BUILD = ROOT / "_build"
WWWROOT = wwwroot_dir()
LANG_PACK_TOOL = ROOT / "LangPackTool" / "LangPackTool.csproj"


def verify(path: Path, expected: Path) -> bool:
    decoded = BUILD / ("verified-" + expected.name)
    cmd = [
        "dotnet",
        "run",
        "--project",
        str(LANG_PACK_TOOL),
        "-c",
        "Release",
        "--",
        str(path),
        str(decoded),
    ]
    result = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, encoding="utf-8")
    if result.returncode != 0:
        sys.stderr.write(result.stdout)
        sys.stderr.write(result.stderr)
        print(f"ERROR: decrypt failed for {path.name}")
        return False
    if decoded.read_bytes() != expected.read_bytes():
        print(f"ERROR: decrypted contents differ from {expected.name}")
        return False
    print(f"Verified round-trip: {path.name} ({decoded.stat().st_size:,} bytes)")
    return True


def main() -> int:
    checks = [
        (BUILD / "ui_translations.kxl", ROOT / "ui_translations.json"),
        (web_shell_kxj_path(WWWROOT), web_shell_js_path(WWWROOT)),
    ]
    ok = True
    for path, expected in checks:
        if not path.exists():
            print(f"ERROR: missing {path}")
            ok = False
            continue
        ok = verify(path, expected) and ok
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
