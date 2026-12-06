"""One-time scan: map every AssetId in blueprints.zip to its path (cache in tools/index/all_guids.json)."""
import json, os, zipfile

ZIP = "D:/Steam/steamapps/common/Pathfinder Second Adventure/blueprints.zip"
OUT = "tools/index/all_guids.json"

def main():
    if os.path.exists(OUT):
        print("cached", OUT)
        return
    result = {}
    with zipfile.ZipFile(ZIP) as z:
        for name in z.namelist():
            if not name.endswith(".jbp"):
                continue
            try:
                raw = z.read(name)
                head = raw[:200]
                i = raw.find(b'"AssetId"')
                if i < 0:
                    continue
                j = raw.find(b'"', i + 9)
                k = raw.find(b'"', j + 1)
                guid = raw[j + 1:k].decode("ascii", "ignore")
                result[guid] = name
            except Exception:
                continue
    os.makedirs("tools/index", exist_ok=True)
    json.dump(result, open(OUT, "w", encoding="utf-8"), indent=0)
    print("guids:", len(result))

if __name__ == "__main__":
    main()
