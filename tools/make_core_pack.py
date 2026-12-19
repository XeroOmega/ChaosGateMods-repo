#!/usr/bin/env python3
"""Builds an opt-in Core Pack zip: the patched overlay and framework for one ChaosGate version, with the vanilla and
patched SHA-256 of each file so the installer only swaps over the exact version it was built for.

  make_core_pack.py --pack 1.2.2 --chaosgate 0.8.36 --patched <dir with overlay/ framework/> \
      --vanilla <dir with the official overlay/ framework/> --templates <dir with installer files> --out <dir>
      [--plugins <dir of plugin folders>] [--extra <file> ...]   (README, LICENSE, notices, patch: copied to the zip's top level)
Standard library only.
"""
import argparse, hashlib, json, sys, zipfile
from pathlib import Path

FILES = ["overlay/chaosgate_overlay.dll", "framework/ChaosGate.Framework.dll"]
STAMP = (2026, 1, 1, 0, 0, 0)


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def add(z, name, data, exe=False):
    i = zipfile.ZipInfo(name, STAMP)
    i.compress_type = zipfile.ZIP_DEFLATED
    i.external_attr = (0o100755 if exe else 0o100644) << 16
    z.writestr(i, data)


def main():
    ap = argparse.ArgumentParser()
    for k in ("pack", "chaosgate", "patched", "vanilla", "templates", "out"):
        ap.add_argument("--" + k, required=True)
    ap.add_argument("--extra", nargs="*", default=[])
    ap.add_argument("--plugins", default="", help="folder of plugin folders to ship as plugins-available/")
    a = ap.parse_args()
    rows = []
    for f in FILES:
        van, pat = Path(a.vanilla, f), Path(a.patched, f)
        if not van.is_file() or not pat.is_file():
            sys.exit(f"missing {f}")
        rows.append({"Path": f.replace("/", "\\"), "Vanilla": sha(van), "Patched": sha(pat)})
        if rows[-1]["Vanilla"] == rows[-1]["Patched"]:
            sys.exit(f"{f}: the patched file is the same as the vanilla one")
    manifest = {"Format": 1, "CorePack": a.pack, "ChaosGateVersion": a.chaosgate, "ApiLevels": [23, 24], "Files": rows}
    tsv = f"corepack\t{a.pack}\nchaosgate\t{a.chaosgate}\n" + "".join(
        f"file\t{r['Path'].replace(chr(92), '/')}\t{r['Vanilla']}\t{r['Patched']}\n" for r in rows)
    top = f"ChaosGate-CorePack-{a.pack}-for-{a.chaosgate}"
    out = Path(a.out, top + ".zip")
    out.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(out, "w") as z:
        add(z, f"{top}/core-pack.json", json.dumps(manifest, indent=2) + "\n")
        add(z, f"{top}/core-files.tsv", tsv)
        for f in FILES:
            add(z, f"{top}/files/{f}", Path(a.patched, f).read_bytes())
        for t in sorted(Path(a.templates).iterdir()):
            if t.is_file():
                add(z, f"{top}/{t.name}", t.read_bytes(), exe=t.suffix == ".sh")
        if a.plugins:
            for f in sorted(Path(a.plugins).rglob("*")):
                if f.is_file():
                    add(z, f"{top}/plugins-available/{f.relative_to(a.plugins).as_posix()}", f.read_bytes())
        for e in a.extra:
            add(z, f"{top}/{Path(e).name}", Path(e).read_bytes())
    print(out, sha(out))
    # Also leave the manifest beside the zip for core/index.json.
    Path(a.out, top + ".json").write_text(json.dumps({**manifest, "Zip": out.name, "ZipSha256": sha(out)}, indent=2) + "\n")


if __name__ == "__main__":
    main()
