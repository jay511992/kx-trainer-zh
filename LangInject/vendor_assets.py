#!/usr/bin/env python3
"""Bootstrap LangInject/wwwroot from sibling release app folder when needed."""
from __future__ import annotations

import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent
LOCAL_WWW = ROOT / "wwwroot"
SIBLING_WWW = ROOT.parent / "app" / "wwwroot"
RELEASE_WWW = ROOT.parent.parent / "KXTrainerV2-Release-v4.3.1" / "app" / "wwwroot"
LOCAL_LOCALES = ROOT / "locales" / "zh-CN"
SIBLING_LOCALES = ROOT.parent / "app" / "locales" / "zh-CN"


def copy_tree(src: Path, dst: Path) -> None:
    dst = dst.resolve()
    if dst == ROOT or not dst.is_relative_to(ROOT):
        raise ValueError(f"Refusing to replace a directory outside LangInject: {dst}")
    if dst.exists():
        shutil.rmtree(dst)
    shutil.copytree(src, dst)


def _wwwroot_is_patched(path: Path) -> bool:
    assets = path / "assets"
    if not assets.is_dir():
        return False
    for js in assets.glob("main-shell-*.js"):
        try:
            text = js.read_text(encoding="utf-8", errors="ignore")
        except OSError:
            continue
        if "function kxZh(" in text or "window.__KX_ZH=" in text:
            return True
    return False


def main() -> int:
    sources = [RELEASE_WWW, SIBLING_WWW]
    if LOCAL_WWW.is_dir() and _wwwroot_is_patched(LOCAL_WWW):
        print("Keep existing patched LangInject/wwwroot")
    elif RELEASE_WWW.is_dir() and not _wwwroot_is_patched(RELEASE_WWW):
        copy_tree(RELEASE_WWW, LOCAL_WWW)
        print(f"Synced wwwroot from {RELEASE_WWW}")
    elif not LOCAL_WWW.is_dir():
        for src in sources:
            if src.is_dir():
                copy_tree(src, LOCAL_WWW)
                print(f"Copied wwwroot from {src}")
                break

    if not LOCAL_LOCALES.is_dir() and SIBLING_LOCALES.is_dir():
        LOCAL_LOCALES.parent.mkdir(parents=True, exist_ok=True)
        copy_tree(SIBLING_LOCALES, LOCAL_LOCALES)
        print(f"Copied locales from {SIBLING_LOCALES}")

    from lang_paths import locales_dir, wwwroot_dir

    wwwroot_dir()
    locales_dir()
    print("Vendor assets ready.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
