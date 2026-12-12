#!/usr/bin/env python3
"""Encrypt localized WebUI JS bundle; launcher decrypts to .js at runtime."""
from __future__ import annotations

import re
import subprocess
import sys
from pathlib import Path

from lang_paths import web_shell_css_name, web_shell_js_name, web_shell_js_path, web_shell_kxj_path, wwwroot_dir

ROOT = Path(__file__).resolve().parent
WWWROOT = wwwroot_dir()
ASSETS = WWWROOT / "assets"
JS_PATH = web_shell_js_path(WWWROOT)
JS_NAME = JS_PATH.name
KXJ_PATH = web_shell_kxj_path(WWWROOT)
KXJ_NAME = KXJ_PATH.name
HTML_PATH = WWWROOT / "main-shell.html"
SECRETS_CS = ROOT / "LangSecrets.Generated.cs"
LANG_PACK_TOOL = ROOT / "LangPackTool" / "LangPackTool.csproj"


def patch_html() -> None:
    html = HTML_PATH.read_text(encoding="utf-8")
    html = re.sub(
        r"script-src 'self'(?: blob:)+",
        "script-src 'self'",
        html,
    )
    html = re.sub(
        r'<script type="module" crossorigin src="/assets/(?:kx-web-boot|main-shell-[^"]+)\.(?:js|kxj)"></script>',
        f'<script type="module" crossorigin src="/assets/{JS_NAME}"></script>',
        html,
        count=1,
    )
    HTML_PATH.write_text(html, encoding="utf-8", newline="\n")


def encrypt_js() -> None:
    cmd = [
        "dotnet",
        "run",
        "--project",
        str(LANG_PACK_TOOL),
        "-c",
        "Release",
        "--",
        str(JS_PATH),
        str(KXJ_PATH),
    ]
    result = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True)
    if result.returncode != 0:
        sys.stderr.write(result.stdout)
        sys.stderr.write(result.stderr)
        raise RuntimeError("LangPackTool failed to encrypt wwwroot JS")


def main() -> int:
    if not SECRETS_CS.exists():
        print(f"ERROR: missing {SECRETS_CS}; run generate_lang_secrets.py first")
        return 1
    if not JS_PATH.exists():
        print(f"ERROR: missing {JS_PATH}; run complete_web_i18n.py first")
        return 1

    encrypt_js()
    patch_html()
    print(f"Encrypted {JS_PATH.name} -> {KXJ_NAME} ({KXJ_PATH.stat().st_size:,} bytes)")
    print(f"Patched {HTML_PATH.name} to load /assets/{JS_NAME} (decrypted by launcher)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
