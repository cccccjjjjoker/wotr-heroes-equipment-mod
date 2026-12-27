"""Package only the main content tree and the unified assembly. Test the archive itself."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile
import sys
from tools.content import generate, check
from tools.weapon_fx import verify_weapon_fx
from tools.contract036 import BASELINE, DELTA, verify

if not __debug__:
    sys.exit("Package verification requires assertions enabled")
game = Path(sys.argv[1]).resolve().parents[1]

out = Path("dist")
out.mkdir(exist_ok=True)
name = "HeroesEquipmentMod"
folder = Path(name)
info = json.loads((folder / "Info.json").read_text("utf-8-sig"))
archive = out / (name + "-" + info["Version"] + ".zip")
assemblies = Path("src/bin/Release/net481")
files = {}
for part in ("AssetBundles", "data/icons"):
    for path in (folder / part).rglob("*"):
        if path.is_file():
            check(part == "AssetBundles" or path.name == "manifest.json" or path.suffix == ".png", path)
            files[path.relative_to(folder).as_posix()] = (
                path.read_text('utf-8').encode() if path.suffix == '.json' else path.read_bytes())

files["Info.json"] = folder.joinpath("Info.json").read_text("utf-8-sig").encode()
files[name + ".dll"] = (assemblies / (name + ".dll")).read_bytes()
generate(files, game)
verify(files)
check(not any(k.casefold().startswith("expansion/") for k in files), "legacy directory in package")
check(info['Id'] == name and '<Version>' + info['Version'] + '</Version>' in
      Path('src/HeroesEquipmentMod.csproj').read_text(), 'version mismatch')

for doc in ('README.md', 'README_EN.md', 'CHANGELOG.md'):
    check(info['Version'] in Path(doc).read_text('utf-8')[:400], doc + ' version mismatch')

with tempfile.TemporaryDirectory(dir=out) as tmp:
    tmp = Path(tmp).resolve()
    with zipfile.ZipFile(tmp / archive.name, "w", zipfile.ZIP_DEFLATED) as z:
        for key, path in sorted(files.items()):
            z.writestr(zipfile.ZipInfo(name + "/" + key), path, zipfile.ZIP_DEFLATED)
    with zipfile.ZipFile(tmp / archive.name) as z:
        assert all(k.startswith(name + "/") and not k.endswith((".cs", ".csproj", ".py", ".pdb", ".log", ".cache")) for k in z.namelist())
        assert z.testzip() is None
        assert sum(k.endswith(".dll") for k in z.namelist()) == 1
        assert sum(k.endswith("Info.json") for k in z.namelist()) == 1
        z.extractall(tmp / "package")
    pkg = tmp / "package" / name
    bp, loc, gear = {}, {}, set()
    def read(p):
        return json.loads(p.read_text("utf-8-sig"))
    data = pkg / "data"
    actual = list((pkg / "blueprints").glob("*.jbp"))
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
    with zipfile.ZipFile(game / "blueprints.zip") as vanilla:
        verify_weapon_fx(manifest, bp, vanilla)
        royal = json.loads(vanilla.read("EquipmentEntities/Armor/KEE_Armor_FullplateRoyal.jbp"))
        assert royal["AssetId"] == "e2be62d89aa0b144daa398cb8e53ef2f"
        for sex, guid in (("Male", "ae97e7cb49fadc844bfcd893b3d7cd34"),
                          ("Female", "0aec12428d87d014687589ca57559395")):
            assert [link["AssetId"] for link in royal["Data"]["m_" + sex + "Array"]] == [guid], sex
        assert not royal["Data"]["m_RaceDependent"]
        original = json.loads(vanilla.read("Weapons/Items/UniquePF2/Chapter5/FabledHerosLanceItem.jbp"))
        lance = bp["e4cb7420441d5bf2981a5abff5f04981"]
        assert lance["m_VisualParameters"]["m_WeaponModel"] == original["Data"]["m_VisualParameters"]["m_WeaponModel"]
    icons = read(data / "icons/manifest.json")["icons"]
    assert icons == {i["slug"]: "data/icons/" + i["slug"] + ".png" for i in manifest["items"]}
    assert set(icons.values()) == {p.relative_to(pkg).as_posix() for p in (data / "icons").glob("*.png")}
    items = {i["guid"] for i in manifest["items"]}
    assert items == {i["item"] for i in read(data / "vendors.json")}
    gear.update(items)
    for m in manifest["mechanics"]:
        if m.get("feature"):
            assert m["feature"] in bp, m
        if m["kind"] == "cursed_sword_strike":
            assert m["buff"] == m["debuff"] and m["buff"] in bp
    cfg = read(pkg / "data/resonance.json")
    assert len(bp) == 1861 and len(gear) == 158
    assert gear == {i["id"] for i in cfg["items"]} and gear <= bp.keys()
    assert set(cfg["legacy"]) <= bp.keys()
    assert len({t["id"] for t in cfg["tiers"]}) == 61
    for t in cfg["tiers"]:
        f = bp[t["id"]]
        assert not f["HideInCharacterSheetAndLevelUp"] and not f["HideInUI"]
        assert t["title"] in loc[f["m_DisplayName"]["m_Key"]]
        assert loc[f["m_Description"]["m_Key"]] == t["desc"]
    shutil.copy("tests/tests.json", tmp / "tests.json")
    shutil.copy("tests/contracts.json", tmp)
    shutil.copy("tests/delta-037.json", tmp)
    shutil.copy(BASELINE, tmp / BASELINE.name)
    shutil.copy(DELTA, tmp / DELTA.name)
    checker = str((assemblies / "Check.exe").resolve())
    subprocess.run([checker], cwd=tmp, check=True)
    # Actually overlay the two ZIPs in a temporary installation, leaving old files intact.
    old = Path("dist/HeroesEquipmentMod-0.3.5.5.zip")
    overlay = tmp / "upgrade"
    overlay.mkdir()
    shutil.copy(tmp / "tests.json", overlay)
    shutil.copy("tests/contracts.json", overlay)
    shutil.copy("tests/delta-037.json", overlay)
    shutil.copy(BASELINE, overlay)
    shutil.copy(DELTA, overlay)
    with zipfile.ZipFile(old) as z:
        z.extractall(overlay / "package")
    with zipfile.ZipFile(tmp / archive.name) as z:
        z.extractall(overlay / "package")
    assert len(list((overlay / "package" / name / "Expansion/blueprints").glob("*.jbp"))) == 506
    subprocess.run([checker], cwd=overlay, check=True)
    print(f"PASS upgrade: loaded {info['Version']} over 0.3.5.5 with 506 stale expansion files present.")
    (tmp / archive.name).replace(archive)
    print(len(bp), "blueprints,", len(loc), "localized entries,", len(gear), "items")
    print(archive, hashlib.sha256(archive.read_bytes()).hexdigest())
