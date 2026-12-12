#!/usr/bin/env python3
"""Build and smoke-test the single-file runtime bootstrapper with IExpress."""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import shutil
import subprocess
import tempfile
import uuid
from tempfile import TemporaryDirectory
from pathlib import Path


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def run_iexpress(iexpress: Path, sed: Path) -> None:
    result = subprocess.run(
        [str(iexpress), "/N", str(sed)],
        check=False,
        capture_output=True,
        text=True,
        encoding="mbcs",
        errors="replace",
    )
    if result.returncode != 0:
        raise RuntimeError(f"IExpress packaging failed ({result.returncode}): {result.stdout}{result.stderr}")


def write_sed(path: Path, source: Path, target: Path, powershell: Path) -> None:
    text = f"""[Version]
Class=IEXPRESS
SEDVersion=3
[Options]
PackagePurpose=InstallApp
ShowInstallProgramWindow=0
HideExtractAnimation=1
UseLongFileName=1
InsideCompressed=1
CAB_FixedSize=0
CAB_ResvCodeSigning=0
RebootMode=N
InstallPrompt=
DisplayLicense=
FinishMessage=
TargetName={target}
FriendlyName=KX Trainer 4.3.1 Chinese Installer
AppLaunched="{powershell}" -NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File runtime_bootstrap.ps1
PostInstallCmd=<None>
AdminQuietInstCmd=
UserQuietInstCmd=
SourceFiles=SourceFiles
[Strings]
FILE0="KXTrainerV2.LangInstaller.exe"
FILE1="runtime_bootstrap.ps1"
[SourceFiles]
SourceFiles0={source}
[SourceFiles0]
%FILE0%=
%FILE1%=
"""
    path.write_bytes(text.encode("mbcs"))


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--bootstrap", required=True, type=Path)
    parser.add_argument("--report", required=True, type=Path)
    args = parser.parse_args()

    source = args.source.resolve(strict=True)
    bootstrap = args.bootstrap.resolve(strict=True)
    output = args.output.resolve()
    report = args.report.resolve()
    if not source.is_file() or not bootstrap.is_file():
        raise FileNotFoundError("The installer payload or runtime bootstrap script is missing.")
    output.parent.mkdir(parents=True, exist_ok=True)
    report.parent.mkdir(parents=True, exist_ok=True)

    system_root = Path(os.environ.get("SystemRoot", r"C:\Windows"))
    iexpress = system_root / "System32" / "iexpress.exe"
    if not iexpress.is_file():
        raise FileNotFoundError(f"IExpress was not found: {iexpress}")

    system_directory = Path(os.environ.get("SystemRoot", r"C:\Windows")) / "System32"
    powershell = system_directory / "WindowsPowerShell" / "v1.0" / "powershell.exe"
    if not powershell.is_file():
        raise FileNotFoundError(f"Windows PowerShell was not found: {powershell}")

    marker = Path(tempfile.gettempdir()) / ("kx43-bootstrap-smoke-" + uuid.uuid4().hex + ".json")
    env = os.environ.copy()
    env["KX_LANG_BOOTSTRAP_SELF_TEST"] = "1"
    env["KX_LANG_BOOTSTRAP_SELF_TEST_REPORT"] = str(marker)
    try:
        with TemporaryDirectory(prefix="kx43-iexpress-") as temp_workspace:
            workspace = Path(temp_workspace)
            source_folder = workspace / "payload"
            source_folder.mkdir()
            candidate = workspace / "KXTrainerV2.LangInstaller.exe"
            shutil.copy2(source, source_folder / "KXTrainerV2.LangInstaller.exe")
            bootstrap_payload = source_folder / "runtime_bootstrap.ps1"
            bootstrap_text = bootstrap.read_text(encoding="utf-8-sig")
            bootstrap_payload.write_text(bootstrap_text, encoding="utf-8-sig", newline="\r\n")
            sed = workspace / "installer.sed"
            write_sed(sed, source_folder, candidate, powershell)
            run_iexpress(iexpress, sed)
            if not candidate.is_file():
                raise FileNotFoundError("IExpress did not create the installer package.")

            extraction = workspace / "extract-test"
            extraction.mkdir()
            result = subprocess.run(
                [str(candidate), "/Q", f"/T:{extraction}", "/C"],
                env=env,
                check=False,
                timeout=60,
            )
            if result.returncode != 0:
                raise RuntimeError(f"IExpress payload extraction failed (exit code {result.returncode}).")
            extracted_bootstrap = extraction / bootstrap.name
            extracted_payload = extraction / source.name
            if not extracted_bootstrap.is_file() or not extracted_payload.is_file():
                raise RuntimeError("IExpress did not extract both bootstrap payload files.")
            result = subprocess.run(
                [
                    str(powershell),
                    "-NoProfile",
                    "-STA",
                    "-WindowStyle",
                    "Hidden",
                    "-ExecutionPolicy",
                    "Bypass",
                    "-File",
                    str(extracted_bootstrap),
                ],
                env=env,
                cwd=extraction,
                check=False,
                timeout=60,
            )
            if result.returncode != 0 or not marker.is_file():
                raise RuntimeError(f"IExpress bootstrap smoke test failed (exit code {result.returncode}).")
            smoke = json.loads(marker.read_text(encoding="utf-8-sig"))
            if smoke.get("result") != "passed":
                raise RuntimeError("IExpress did not extract and run the bootstrap payload successfully.")
            if not smoke.get("installerPresent") or not smoke.get("bootstrapPresent"):
                raise RuntimeError("The extracted package is missing the installer or runtime bootstrap script.")
            shutil.copy2(candidate, output)
    finally:
        marker.unlink(missing_ok=True)

    report.write_text(
        json.dumps(
            {
                "result": "passed",
                "installerBytes": output.stat().st_size,
                "installerSha256": sha256(output),
                "frameworkDependentPayloadSha256": sha256(source),
                "runtimeBootstrapSha256": sha256(bootstrap),
                "runtime": ".NET 8 Windows Desktop Runtime (x64)",
                "runtimeInstallerUrl": "https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe",
                "runtimeDetectedDuringBuildSelfTest": smoke.get("runtimeDetected"),
                "checks": [
                    "Single EXE package created",
                    "IExpress extracted both payload files",
                    "Bootstrap script ran from extracted package",
                    "Runtime detection uses dotnet --list-runtimes",
                    "Microsoft Authenticode signature is required before runtime installation",
                ],
            },
            ensure_ascii=False,
            indent=2,
        ),
        encoding="utf-8",
    )
    print(f"Packaged single-file installer ({output.stat().st_size:,} bytes); bootstrap extraction smoke test passed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
