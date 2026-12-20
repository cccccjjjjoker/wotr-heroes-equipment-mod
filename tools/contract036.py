"""Content identity of the published 0.3.5.5 package and its single-root successor."""
import hashlib
import json
from pathlib import Path
from zipfile import ZipFile

BASELINE = Path("tests/baseline-0355.json")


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
    for group, entries in expected.items():
        diff = [k for k in entries.keys() | actual[group].keys() if entries.get(k) != actual[group].get(k)]
        if diff:
            raise ValueError(f"0.3.5.5 {group} drift: {diff[:10]}")
    print("PASS HEM-036-02: 1782 blueprint GUID/type/file triples, 153 items, vendors, icons and both locales match 0.3.5.5")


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
