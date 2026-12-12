"""Package only the two content trees and the unified assembly. Test the archive itself."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile

out = Path("outputs")
out.mkdir(exist_ok=True)
name = "HeroesEquipmentMod"
folder = Path(name)
info = json.loads((folder / "Info.json").read_text("utf-8-sig"))
archive = out / (name + "-" + info["Version"] + ".zip")
assemblies = Path("src/bin/Release/net481")
files = {"Info.json": folder / "Info.json", name + ".dll": assemblies / (name + ".dll")}
for root, prefix in [(folder, ""), (Path("HeroesEquipmentExpansion"), "Expansion/")]:
    for part in ("AssetBundles", "blueprints", "data"):
        for path in (root / part).rglob("*"):
            if path.is_file():
                files[prefix + path.relative_to(root).as_posix()] = path

with tempfile.TemporaryDirectory(dir=out) as tmp:
    tmp = Path(tmp).resolve()
    with zipfile.ZipFile(tmp / archive.name, "w", zipfile.ZIP_DEFLATED) as z:
        for key, path in sorted(files.items()):
            z.writestr(zipfile.ZipInfo(name + "/" + key), path.read_bytes(), zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(tmp / archive.name) as z:
        assert z.testzip() is None
        assert sum(k.endswith(".dll") for k in z.namelist()) == 1
        assert sum(k.endswith("Info.json") for k in z.namelist()) == 1
        z.extractall(tmp / "package")
    pkg = tmp / "package" / name
    bp, loc, gear = {}, {}, set()
    def read(p):
        return json.loads(p.read_text("utf-8-sig"))
    for d in [pkg, pkg / "Expansion"]:
        data = d / "data"
        actual = list((d / "blueprints").glob("*.jbp"))
        assert set((data / "blueprints.lst").read_text("utf-8-sig").splitlines()) == {p.name for p in actual}
        for p in actual:
            o = read(p)
            uid = o["AssetId"]
            assert uid not in bp and uid in p.name
            bp[uid] = o["Data"]
        for row in read(data / "localization.json")["LocalizedStrings"]:
            assert row["Key"] not in loc
            loc[row["Key"]] = row["zhCN"]
        manifest = read(data / "manifest.json")
        items = {i["guid"] for i in manifest["items"]}
        assert items == {i["item"] for i in read(data / "vendors.json")}
        gear.update(items)
        for m in manifest["mechanics"]:
            if m.get("feature"):
                assert m["feature"] in bp, m
            if m["kind"] == "cursed_sword_strike":
                assert m["buff"] == m["debuff"] and m["buff"] in bp
    cfg = read(pkg / "data/resonance.json")
    assert len(bp) == 1469 and len(gear) == 86
    assert gear == {i["id"] for i in cfg["items"]} and gear <= bp.keys()
    assert set(cfg["legacy"]) <= bp.keys()
    assert len({t["id"] for t in cfg["tiers"]}) == 32
    for t in cfg["tiers"]:
        f = bp[t["id"]]
        assert not f["HideInCharacterSheetAndLevelUp"] and not f["HideInUI"]
        assert t["title"] in loc[f["m_DisplayName"]["m_Key"]]
        assert loc[f["m_Description"]["m_Key"]] == t["desc"]
    shutil.copy("tests/tests.json", tmp / "tests.json")
    subprocess.run([str((assemblies / "Check.exe").resolve())], cwd=tmp, check=True)
    shutil.copyfile(tmp / archive.name, archive)
    print(len(bp), "blueprints,", len(loc), "localized entries,", len(gear), "items")
    print(archive, hashlib.sha256(archive.read_bytes()).hexdigest())
