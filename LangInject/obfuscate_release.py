#!/usr/bin/env python3
"""Obfuscate release binaries with Obfuscar (integrated into build_lang_inject.bat)."""
from __future__ import annotations

import argparse
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent


def run(cmd: list[str], *, cwd: Path | None = None) -> None:
    print("+", " ".join(cmd))
    subprocess.run(cmd, cwd=cwd or ROOT, check=True)


def ensure_obfuscar() -> None:
    run(["dotnet", "tool", "restore"], cwd=ROOT)


def obfuscar_cmd(config_path: Path) -> list[str]:
    return ["dotnet", "tool", "run", "obfuscar.console", "--", str(config_path)]


def write_obfuscar_config(
    *,
    in_path: Path,
    out_path: Path,
    module_name: str,
    hide_strings: bool = True,
) -> Path:
    in_path = in_path.resolve()
    out_path = out_path.resolve()
    out_path.mkdir(parents=True, exist_ok=True)

    config_path = out_path / "obfuscar.xml"
    obfuscator = ET.Element("Obfuscator")

    def add_var(name: str, value: str) -> None:
        ET.SubElement(obfuscator, "Var", name=name, value=value)

    add_var("InPath", str(in_path))
    add_var("OutPath", str(out_path))
    add_var("HideStrings", "true" if hide_strings else "false")
    add_var("KeepPublicApi", "false")
    add_var("HidePrivateApi", "true")
    add_var("RenameProperties", "true")
    add_var("RenameFields", "true")
    add_var("RenameEvents", "true")
    add_var("UseUnicodeNames", "true")

    ET.SubElement(obfuscator, "Module", file=str(in_path / module_name))

    tree = ET.ElementTree(obfuscator)
    ET.indent(tree, space="  ")
    config_path.write_text(
        '<?xml version="1.0"?>\n' + ET.tostring(obfuscator, encoding="unicode") + "\n",
        encoding="utf-8",
    )
    return config_path


def obfuscate_module(*, in_path: Path, module_name: str, work_dir: Path) -> Path:
    work_dir = work_dir.resolve()
    if work_dir.exists():
        shutil.rmtree(work_dir)
    work_dir.mkdir(parents=True)

    source = in_path / module_name
    if not source.is_file():
        raise FileNotFoundError(f"Missing assembly to obfuscate: {source}")

    config_path = write_obfuscar_config(
        in_path=in_path,
        out_path=work_dir / "out",
        module_name=module_name,
    )
    run(obfuscar_cmd(config_path))

    obfuscated = work_dir / "out" / module_name
    if not obfuscated.is_file():
        raise FileNotFoundError(f"Obfuscar did not produce {obfuscated}")

    shutil.copy2(obfuscated, source)
    return source


def obfuscate_startup_hook() -> int:
    in_path = ROOT / "LangStartupHook" / "bin" / "Release" / "net8.0-windows"
    module = "KXTrainerV2.LangStartupHook.dll"
    obfuscate_module(
        in_path=in_path,
        module_name=module,
        work_dir=ROOT / "_obfuscate" / "startup-hook",
    )
    print(f"Obfuscated {module}")
    return 0


def obfuscate_launcher() -> int:
    proj = ROOT / "LangLauncher" / "LangLauncher.csproj"
    tfm = "net8.0"
    rid = "win-x64"
    bin_dir = ROOT / "LangLauncher" / "bin" / "Release" / tfm / rid
    obj_dir = ROOT / "LangLauncher" / "obj" / "Release" / tfm / rid
    module = "KXTrainerV2.LangLauncher.dll"

    run([
        "dotnet", "build", str(proj),
        "-c", "Release",
        "-r", rid,
        "-v", "q",
    ])

    obfuscated_dll = obfuscate_module(
        in_path=bin_dir,
        module_name=module,
        work_dir=ROOT / "_obfuscate" / "launcher",
    )

    obj_target = obj_dir / module
    if obj_target.resolve() != obfuscated_dll.resolve():
        shutil.copy2(obfuscated_dll, obj_target)

    run([
        "dotnet", "publish", str(proj),
        "-c", "Release",
        "-r", rid,
        "--self-contained", "false",
        "/p:PublishSingleFile=true",
        "/p:IncludeNativeLibrariesForSelfExtract=true",
        "--no-build",
        "-v", "q",
    ])

    publish_exe = bin_dir / "publish" / "KXTrainerV2.LangLauncher.exe"
    if not publish_exe.is_file():
        raise FileNotFoundError(f"Missing published launcher: {publish_exe}")

    print(f"Obfuscated and published {publish_exe.name}")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description="Obfuscate LangInject release binaries.")
    parser.add_argument(
        "target",
        choices=("hook", "launcher", "all"),
        nargs="?",
        default="all",
        help="hook = StartupHook.dll, launcher = LangLauncher.exe, all = both",
    )
    args = parser.parse_args()

    ensure_obfuscar()

    if args.target in ("hook", "all"):
        obfuscate_startup_hook()
    if args.target in ("launcher", "all"):
        obfuscate_launcher()
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except subprocess.CalledProcessError as exc:
        print(f"ERROR: command failed with exit code {exc.returncode}", file=sys.stderr)
        raise SystemExit(exc.returncode) from exc
    except FileNotFoundError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        raise SystemExit(1) from exc
