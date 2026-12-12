#!/usr/bin/env python3
"""Resolve build inputs for portable LangInject (no KX install required to compile)."""
from __future__ import annotations

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent


def read_kx_root() -> Path | None:
    target = ROOT / "kx_target.txt"
    if not target.is_file():
        return None
    line = target.read_text(encoding="utf-8").splitlines()[0].strip()
    if not line:
        return None
    path = Path(line)
    return path if path.is_dir() else None


def _wwwroot_candidates() -> list[Path]:
    candidates = [
        ROOT / "wwwroot",
        ROOT.parent / "app" / "wwwroot",
    ]
    kx_root = read_kx_root()
    if kx_root is not None:
        candidates.append(kx_root / "app" / "wwwroot")
    release = ROOT.parent.parent / "KXTrainerV2-Release-v4.3.1" / "app" / "wwwroot"
    if release.is_dir():
        candidates.append(release)
    return candidates


def _has_wwwroot(path: Path) -> bool:
    if not (path / "main-shell.html").is_file():
        return False
    assets = path / "assets"
    if not assets.is_dir():
        return False
    return any(assets.glob("main-shell-*.js")) or any(assets.glob("main-shell-*.js.bak")) or any(
        assets.glob("main-shell-*.kxj")
    )


def _first_existing_dir(candidates: list[Path]) -> Path | None:
    for path in candidates:
        if path.is_dir():
            return path
    return None


def wwwroot_dir() -> Path:
    for path in _wwwroot_candidates():
        if _has_wwwroot(path):
            return path

    raise SystemExit(
        "ERROR: WebUI wwwroot not found for build.\n"
        "Place files under LangInject\\wwwroot (recommended), ..\\app\\wwwroot,\n"
        "or ..\\KXTrainerV2-Release-v4.3.1\\app\\wwwroot.\n"
        "Need main-shell.html and assets\\main-shell-*.js (or .js.bak / .kxj)."
    )


def web_shell_js_path(wwwroot: Path | None = None) -> Path:
    root = wwwroot or wwwroot_dir()
    assets = root / "assets"
    html_path = root / "main-shell.html"
    if html_path.is_file():
        html = html_path.read_text(encoding="utf-8")
        match = re.search(r'src="/assets/(main-shell-[^"]+\.js)"', html)
        if match:
            candidate = assets / match.group(1)
            if candidate.is_file():
                return candidate
    matches = sorted(assets.glob("main-shell-*.js"), key=lambda p: p.stat().st_mtime, reverse=True)
    if matches:
        return matches[0]
    bak = sorted(assets.glob("main-shell-*.js.bak"), key=lambda p: p.stat().st_mtime, reverse=True)
    if bak:
        return bak[0]
    raise SystemExit(f"ERROR: no main-shell-*.js under {assets}")


def web_shell_css_path(wwwroot: Path | None = None) -> Path:
    root = wwwroot or wwwroot_dir()
    assets = root / "assets"
    html_path = root / "main-shell.html"
    if html_path.is_file():
        html = html_path.read_text(encoding="utf-8")
        match = re.search(r'href="/assets/(main-shell-[^"]+\.css)"', html)
        if match:
            candidate = assets / match.group(1)
            if candidate.is_file():
                return candidate
    matches = sorted(assets.glob("main-shell-*.css"), key=lambda p: p.stat().st_mtime, reverse=True)
    if matches:
        return matches[0]
    raise SystemExit(f"ERROR: no main-shell-*.css under {assets}")


def web_shell_js_name(wwwroot: Path | None = None) -> str:
    return web_shell_js_path(wwwroot).name


def web_shell_kxj_path(wwwroot: Path | None = None) -> Path:
    js = web_shell_js_path(wwwroot)
    return js.with_suffix(".kxj")


def web_shell_css_name(wwwroot: Path | None = None) -> str:
    return web_shell_css_path(wwwroot).name


def locales_dir() -> Path:
    candidates = [
        ROOT / "locales" / "zh-CN",
        ROOT.parent / "app" / "locales" / "zh-CN",
    ]
    kx_root = read_kx_root()
    if kx_root is not None:
        candidates.append(kx_root / "app" / "locales" / "zh-CN")

    found = _first_existing_dir(candidates)
    if found is not None:
        return found

    fallback = ROOT / "locales" / "zh-CN"
    fallback.mkdir(parents=True, exist_ok=True)
    return fallback


def deploy_app_dir() -> Path | None:
    """Optional install target; only used by deploy_to_kx.ps1."""
    kx_root = read_kx_root()
    if kx_root is None:
        return None
    app = kx_root / "app"
    if (app / "KXTrainerV2.exe").is_file():
        return app
    return None


if __name__ == "__main__":
    www = wwwroot_dir()
    loc = locales_dir()
    print(f"OK: wwwroot -> {www}")
    print(f"OK: locales -> {loc}")
    deploy = deploy_app_dir()
    if deploy is not None:
        print(f"OK: deploy target -> {deploy}")
    else:
        print("OK: no deploy target (compile-only; set kx_target.txt to enable deploy)")
