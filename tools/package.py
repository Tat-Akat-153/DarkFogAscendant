#!/usr/bin/env python3
"""Build the installable DSP mod zip without distributing game assemblies."""
import hashlib
import json
import shutil
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VERSION = "1.0.0"
STAGE = ROOT / "artifacts" / "package"
PLUGIN_REL = Path("BepInEx/plugins/DarkFogAscendant")


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def main():
    dll = ROOT / "bin/Release/net472/DarkFogAscendant.dll"
    if not dll.exists():
        raise SystemExit("Release DLL missing. Run dotnet build -c Release first.")
    info = json.loads((ROOT / "resources/info.json").read_text(encoding="utf-8"))
    manifest = json.loads((ROOT / "resources/manifest.json").read_text(encoding="utf-8"))
    assert info["version"] == manifest["version_number"] == VERSION
    assert info["author"] == "Tat-Akat-153"
    assert info["gameVersion"] == "0.10.35.29659"

    if STAGE.exists():
        shutil.rmtree(STAGE)
    out = STAGE / PLUGIN_REL
    out.mkdir(parents=True)
    files = {
        dll: "DarkFogAscendant.dll",
        ROOT / "resources/info.json": "info.json",
        ROOT / "resources/manifest.json": "manifest.json",
        ROOT / "resources/icon.png": "icon.png",
        ROOT / "README.md": "README.md",
        ROOT / "CHANGELOG.md": "CHANGELOG.md",
    }
    for src, name in files.items():
        shutil.copy2(src, out / name)
    # Thunderstore / r2modman metadata lives at the archive root. The plugin
    # itself stays in the conventional BepInEx manual-install location.
    shutil.copy2(ROOT / "resources/manifest.json", STAGE / "manifest.json")
    shutil.copy2(ROOT / "resources/icon.png", STAGE / "icon.png")
    shutil.copy2(ROOT / "README.md", STAGE / "README.md")
    shutil.copy2(ROOT / "CHANGELOG.md", STAGE / "CHANGELOG.md")
    shutil.copy2(ROOT / "LICENSE", STAGE / "LICENSE")

    artifacts = ROOT / "artifacts"
    artifacts.mkdir(exist_ok=True)
    zip_path = artifacts / f"DarkFogAscendant-v{VERSION}.zip"
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for path in sorted(STAGE.rglob("*")):
            if path.is_file():
                z.write(path, path.relative_to(STAGE).as_posix())

    checksum = artifacts / f"DarkFogAscendant-v{VERSION}.zip.sha256"
    checksum.write_text(f"{sha256(zip_path)}  {zip_path.name}\n", encoding="utf-8")
    print(f"Package: {zip_path} ({zip_path.stat().st_size:,} bytes)")
    print(f"SHA256:  {sha256(zip_path)}")
    with zipfile.ZipFile(zip_path) as z:
        bad = z.testzip()
        assert bad is None, bad
        names = z.namelist()
        assert any(n.endswith("/DarkFogAscendant.dll") for n in names)
        assert any(n.endswith("/info.json") for n in names)
        assert "manifest.json" in names and "icon.png" in names and "README.md" in names
        assert not any("Assembly-CSharp" in n or "UnityEngine" in n for n in names)
        print(f"Zip integrity OK: {len(names)} entries")


if __name__ == "__main__":
    main()
