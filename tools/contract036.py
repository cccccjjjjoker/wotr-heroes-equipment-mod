"""Content identity of the published 0.3.5.5 package and its single-root successor."""
import hashlib
import json
from pathlib import Path
from zipfile import ZipFile

BASELINE = Path("tests/baseline-0355.json")
DELTA = Path("tests/delta-0362.json")


def snapshot(files):
    result = {key: {} for key in ("blueprints", "items", "icons", "zhCN", "enGB", "vendors")}

    def add(group, key, value):
        if not key or key in result[group]:
            raise ValueError(f"duplicate or empty {group} key {key}")
        result[group][key] = value

    names = set()
    for name, data in files.items():
        filename = name.rsplit("/", 1)[-1]
        if name.endswith((".jbp", ".png")):
            if filename.casefold() in names:
                raise ValueError("conflicting filename " + name)
            names.add(filename.casefold())
        if name.endswith(".jbp"):
            obj = json.loads(data)
            add("blueprints", obj["AssetId"], [obj["Data"]["$type"], filename])
        elif name.endswith(".png"):
            add("icons", filename, hashlib.sha256(data).hexdigest())
        elif name.endswith("data/manifest.json"):
            for item in json.loads(data)["items"]:
                add("items", item["guid"], item["slug"])
        elif name.endswith("data/vendors.json"):
            for row in json.loads(data):
                add("vendors", row["item"], [row["table"], row["count"], row["cost"]])
        elif name.endswith("data/localization.json"):
            for row in json.loads(data)["LocalizedStrings"]:
                for lang in ("zhCN", "enGB"):
                    if not row[lang]:
                        raise ValueError("empty " + lang + " " + row["Key"])
                    add(lang, row["Key"], hashlib.sha256(row[lang].encode()).hexdigest())
    return result


def verify(files):
    expected = json.loads(BASELINE.read_text("utf8"))
    actual = snapshot(files)
    if len(expected["blueprints"]) != 1782 or len(expected["items"]) != 153:
        raise ValueError("incomplete 0.3.5.5 baseline")
    actual["ashan"] = dict.fromkeys(json.loads(files["data/manifest.json"])["ashan"]["blueprint_guids"], True)
    # The baseline stays immutable. Pin each new asset and the exact bilingual sign-off.
    delta = json.loads(DELTA.read_text("utf8"))
    if len(delta["blueprints"]) != 4 or delta["blueprints"].keys() & expected["blueprints"].keys():
        raise ValueError("unexpected Withering Domain blueprints")
    expected["blueprints"].update(delta["blueprints"])
    descriptions = {"0a5464ca-6825-59a3-bfcc-2fccf02fd30e", "ab6c70dd-e06d-5661-bcc6-7e31798c6745",
                    "48a9560e-7eb1-5ece-8950-68a6aeda8a15"}
    for lang in ("zhCN", "enGB"):
        if len(delta[lang]) != 6 or delta[lang].keys() & expected[lang].keys() != descriptions:
            raise ValueError("unexpected locale changes " + lang)
        expected[lang].update(delta[lang])
    release = json.loads(Path('tests/delta-037.json').read_text('utf8'))
    # Undo only the approved armor and scythe deltas before checking the frozen 0.3.7 digest.
    cfg = json.loads(files["data/resonance.json"])
    scythe = next(i for i in cfg["items"] if i["id"] == "1343a739bc87526d9ad31f8b77be0af3")
    if scythe["p"] != [1, 4, 0, 0, 1, 0, 0, 0, 0, 0]:
        raise ValueError("unexpected 0.3.8.1 Hollow Reaper's Scythe points")
    scythe["p"][4] = 0
    rib = next(i for i in cfg["items"] if i["id"] == "7ea41481381954c987814e460842ec94")
    if rib.get("cores") != [0, 1] or "core" in rib or rib["p"][:2] != [1, 4]:
        raise ValueError("unexpected 0.3.8 Ribcage Armor cores or points")
    rib["p"][1] = 1
    # Keep the original key order for the byte-level comparison.
    fields = list(rib.items())
    rib.clear()
    rib.update(("core", 0) if key == "cores" else (key, value) for key, value in fields)
    original = (json.dumps(cfg, ensure_ascii=False, indent=1) + '\n').encode()
    if hashlib.sha256(original).hexdigest() != release["resonance"]:
        raise ValueError("unexpected resonance change outside the approved armor and scythe deltas")
    approved = json.loads(Path('tests/delta-0383.json').read_text('utf8'))
    abilities = {b["ability"] for item in json.loads(files["data/manifest.json"])["items"]
                 for rule in item.get("resonances") or [item.get("resonance")]
                 if rule and rule["kind"] == "active" for b in rule["buckets"]}
    keys = {json.loads(value)["Data"][field]["m_Key"] for path, value in files.items()
            if path.endswith(".jbp") and path.split(".")[-2] in abilities
            for field in ("m_DisplayName", "m_Description")}
    if len(abilities) != 54 or len(keys) != 108 or any(set(approved[k]) != keys for k in ("zhCN", "enGB")):
        raise ValueError("Unexpected active path localization scope")
    for group, entries in expected.items():
        additions = release[group]
        if group not in ("zhCN", "enGB") and additions.keys() & entries.keys():
            raise ValueError("old identity replaced: " + group)
        entries.update(additions)
        if group in ("zhCN", "enGB"):
            entries.update(approved[group])
        diff = [k for k in entries.keys() | actual[group].keys() if entries.get(k) != actual[group].get(k)]
        if diff:
            raise ValueError(f"0.3.6.2 {group} drift: {diff[:10]}")
    # Compare the actual 0fabe62 release, including asset contents beyond GUIDs.
    base = Path("dist/HeroesEquipmentMod-0.3.6.1.zip")
    if hashlib.sha256(base.read_bytes()).hexdigest() != "4e15c5075e0c84428288c7616080f7b1911b6be292aff97ee8dd1a9acc638121":
        raise ValueError("unexpected 0.3.6.1 archive")
    with ZipFile(base) as old:
        for name in old.namelist():
            path = name.split("/", 1)[1]
            if not path.endswith(".jbp"):
                continue
            before, after = old.read(name), files[path]
            guid = path.split(".")[-2]
            if guid in release["changed"]:
                if hashlib.sha256((json.dumps(json.loads(after)['Data'], ensure_ascii=False, indent=1) + '\n').encode()).hexdigest() != release["changed"][guid]:
                    raise ValueError("unexpected component changes " + path)
                continue
            if "7e39bc5bfe2b56ed826802c4c61eb9cd" in path:
                original, updated = json.loads(before), json.loads(after)
                del updated["Data"]["Components"][-2:]
                if original != updated:
                    raise ValueError("existing Eternal effects changed")
            elif path == "blueprints/armor-of-legendary-hero.d8aea9b25e105d6d9e182635541b8fa2.jbp":
                # Only the external model reference may change in 0.3.6.3.
                old_model = b'"m_EquipmentEntity": "!bp_549b7ea35bb9d36468cc6591f4bcca05"'
                royal = b'"m_EquipmentEntity": "!bp_e2be62d89aa0b144daa398cb8e53ef2f"'
                if before.count(old_model) != 1 or before.replace(old_model, royal) != after:
                    raise ValueError("unexpected Legendary Hero armor change")
            elif path == "blueprints/guardians-helm.8fccbc83ee6153ad8f8e5457b8519ce9.jbp":
                preset = b'"m_ForcedRampColorPresetIndex": 3'
                if before.count(preset) != 1 or before.replace(preset, b'"m_ForcedRampColorPresetIndex": 0') != after:
                    raise ValueError("unexpected Guardian's Helm change")
            elif before != after:
                raise ValueError("0.3.6.1 blueprint changed " + path)
    print("PASS HEM-036-02: 1786 original blueprints + 75 additions, 158 items, vendors, icons and both locales")


if __name__ == "__main__":
    package = Path("dist/HeroesEquipmentMod-0.3.5.5.zip")
    if hashlib.sha256(package.read_bytes()).hexdigest() != "9375a7b4ad40ec363bc84ef770602509a38dd34d336ac692d12eff35b1f796b8":
        raise ValueError("unexpected baseline archive")
    with ZipFile(package) as z:
        original = snapshot({key: z.read(key) for key in z.namelist()})
    with ZipFile(package) as z:
        original["ashan"] = {json.loads(z.read(n))["AssetId"]: True for n in z.namelist()
                             if "/Expansion/blueprints/" in n and n.endswith(".jbp")}
    print({k: len(v) for k, v in original.items()})
    BASELINE.write_text(json.dumps(original, sort_keys=True, indent=1) + "\n", encoding="utf8")
