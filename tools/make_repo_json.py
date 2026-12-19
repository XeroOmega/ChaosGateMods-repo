#!/usr/bin/env python3
"""Writes ChaosGate third-party plugin lists from the plugin zips in this repository.

  repo.json       plugins/*/<Name>-<version>.zip        plugin-only mods, for everyone
  repo-core.json  plugins-core/*/<Name>-<version>.zip   mods that need the opt-in Core Pack

Each list gets the newest zip of each plugin. The format is ChaosGate's "Hosting your own plugin repository"
(docs/PLUGINS.md): Size, Sha256 and TreeSha256 are computed here, the rest comes from the zip's plugin.json.

The download address is https://raw.githubusercontent.com/<owner>/<repo>/<branch>/<path>. Pass --repo owner/name and
--branch, or let GitHub Actions fill them in (GITHUB_REPOSITORY, GITHUB_REF_NAME).
TreeSha256 is left out on purpose: it is optional, and Sha256 already pins every byte of the zip.

Standard library only. Usage: python3 tools/make_repo_json.py [--repo owner/name] [--branch main] [--check]
"""
import argparse, hashlib, io, json, os, re, struct, sys, zipfile
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parent.parent
LISTS = {"repo.json": "plugins", "repo-core.json": "plugins-core"}
NAME = re.compile(r"^[A-Za-z0-9_.-]{1,64}$")
VER = re.compile(r"^\d+\.\d+\.\d+$")
MAX_ZIP, MAX_TREE, MAX_FILES = 32 << 20, 64 << 20, 256


def vkey(v):
    return tuple(int(x) for x in v.split("."))


def tree_hash(files):
    """ChaosGate's PluginSignature.TreeHash: ordinal path order; int32 name length, UTF-8 name, int64 size, SHA-256."""
    h = hashlib.sha256()
    for path, size, digest in sorted(files, key=lambda f: f[0].encode("utf-16-be")):
        name = path.encode("utf-8")
        h.update(struct.pack("<i", len(name)) + name + struct.pack("<q", size) + digest)
    return h.hexdigest()


def read_zip(path):
    data = path.read_bytes()
    if len(data) > MAX_ZIP:
        sys.exit(f"{path}: larger than 32 MB")
    files, manifest, total = [], None, 0
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        for info in z.infolist():
            if info.is_dir():
                continue
            name = info.filename.replace("\\", "/")
            parts = name.split("/")
            if name.startswith("/") or ":" in name or any(p in ("", ".", "..") for p in parts):
                sys.exit(f"{path}: unsafe path {name}")
            body = z.read(info)
            total += len(body)
            files.append((name, len(body), hashlib.sha256(body).digest()))
            if name == "plugin.json":
                manifest = json.loads(body.decode("utf-8-sig"))
    if manifest is None:
        sys.exit(f"{path}: no plugin.json at the top of the zip")
    if len(files) > MAX_FILES or total > MAX_TREE:
        sys.exit(f"{path}: over ChaosGate's limits (256 files, 64 MB unpacked)")
    if manifest.get("Assembly") not in [f[0] for f in files]:
        sys.exit(f"{path}: the Assembly named in plugin.json is not in the zip")
    return data, files, manifest


def entry(path, url_base):
    data, files, m = read_zip(path)
    name, ver = m.get("InternalName", ""), m.get("Version", "")
    if not NAME.match(name) or not VER.match(ver):
        sys.exit(f"{path}: invalid InternalName or Version in plugin.json")
    if path.name != f"{name}-{ver}.zip":
        sys.exit(f"{path}: name the zip {name}-{ver}.zip")
    e = {k: m[k] for k in ("InternalName", "Name", "Author", "Version", "ApiLevel", "Description", "Changelog", "Tags", "Clients") if k in m}
    rel = PurePosixPath(path.relative_to(ROOT).as_posix())
    e["DownloadUrl"] = url_base + "/".join(rel.parts)
    e["Size"] = len(data)
    e["Sha256"] = hashlib.sha256(data).hexdigest()
    return e


def build(folder, url_base):
    newest = {}
    for z in sorted((ROOT / folder).glob("*/*.zip")):
        e = entry(z, url_base)
        old = newest.get(e["InternalName"])
        if old is None or vkey(e["Version"]) > vkey(old["Version"]):
            newest[e["InternalName"]] = e
    plugins = [newest[k] for k in sorted(newest)]
    if len(plugins) > 200:
        sys.exit(f"{folder}: more than 200 entries")
    return {"Format": 1, "Plugins": plugins}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=os.environ.get("GITHUB_REPOSITORY", ""))
    ap.add_argument("--branch", default=os.environ.get("GITHUB_REF_NAME", "main"))
    ap.add_argument("--check", action="store_true", help="fail if a list is out of date instead of writing it")
    a = ap.parse_args()
    if not re.match(r"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$", a.repo):
        sys.exit("pass --repo owner/name (your GitHub user or organisation and repository)")
    base = f"https://raw.githubusercontent.com/{a.repo}/{a.branch}/"
    stale = False
    for out, folder in LISTS.items():
        text = json.dumps(build(folder, base), indent=2, ensure_ascii=False) + "\n"
        target = ROOT / out
        if len(text.encode()) > 1 << 20:
            sys.exit(f"{out}: larger than 1 MB")
        if target.exists() and target.read_text(encoding="utf-8") == text:
            print(f"{out}: up to date")
            continue
        stale = True
        if not a.check:
            target.write_text(text, encoding="utf-8", newline="\n")
            print(f"{out}: written")
    readme = ROOT / "README.md"
    if readme.exists() and "OWNER/REPO" in readme.read_text(encoding="utf-8") and not a.check:
        readme.write_text(readme.read_text(encoding="utf-8").replace("OWNER/REPO", a.repo), encoding="utf-8", newline="\n")
        print("README.md: addresses filled in")
    if a.check and stale:
        sys.exit("a list is out of date: run tools/make_repo_json.py")


if __name__ == "__main__":
    main()
