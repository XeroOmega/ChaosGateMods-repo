#!/usr/bin/env python3
"""Sealed source: folders of this repository kept in it only encrypted, so a copy of the repository can't build them.

Mod Tools and its tests are kept as <folder>.vault files (AES-256-GCM, a key only Xero holds). Their plaintext
folders are ignored by git (.gitignore), so they are never committed; this tool turns one into the other.

  python3 tools/source-vault.py keygen        make the key (once; refuses to replace one)
  python3 tools/source-vault.py seal          plaintext folders -> .vault files (only those whose content changed)
  python3 tools/source-vault.py open          .vault files -> plaintext folders (refuses to overwrite local changes
                                              unless --force)
  python3 tools/source-vault.py check         exit 0: every .vault matches its folder; 1: a folder changed since it
                                              was sealed (run seal); 2: no key or a vault that doesn't open

The key: $XEROMODS_SOURCE_KEY_FILE, else ~/.config/xeromods/source.key (64 hex digits, mode 600). Without it nothing
here opens: the .vault files are noise, and a folder can't be rebuilt from them. Keep a copy of the key somewhere
safe (a password manager): a lost key can't be recovered, and a sealed folder with it.

Vault format: b"XSV1" | 32-byte HMAC-SHA256(key, content) | 12-byte nonce | AES-256-GCM(tar.gz), the folder name and
the HMAC authenticated as associated data. The content HMAC is over each file's path, mode and bytes in order, so a
folder that only changed its times isn't sealed again (its .vault file stays as it is in git).
"""
import argparse, hashlib, hmac, io, os, secrets, stat, sys, tarfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
# The sealed folders, relative to the repository.
TREES = ("source/ModTools-diagnostics/ModTools", "source/ModTools-diagnostics/tests",
         # Older tests of the HUD Layout Editor and UI Suite, from before they moved into Mod Tools' tests.
         "source/HudEditor-tests", "source/UiSuite-tests")
# Never sealed: build output and caches.
SKIP_DIRS = {"bin", "obj", "__pycache__", ".venv", "node_modules"}
MAGIC = b"XSV1"


def key_path() -> Path:
    env = os.environ.get("XEROMODS_SOURCE_KEY_FILE")
    return Path(env).expanduser() if env else Path.home() / ".config/xeromods/source.key"


def load_key() -> bytes:
    path = key_path()
    try:
        text = path.read_text().strip()
    except FileNotFoundError:
        sys.exit(f"source-vault: no key at {path}. Mod Tools' source is sealed: building it needs Xero's source key.")
    try:
        key = bytes.fromhex(text)
    except ValueError:
        key = b""
    if len(key) != 32:
        sys.exit(f"source-vault: {path} isn't a key (64 hex digits)")
    return key


def files_of(tree: Path) -> list[Path]:
    out = []
    for dirpath, dirnames, filenames in os.walk(tree):
        dirnames[:] = sorted(d for d in dirnames if d not in SKIP_DIRS)
        for name in sorted(filenames):
            p = Path(dirpath) / name
            if p.is_symlink():
                sys.exit(f"source-vault: {p} is a link; a sealed folder holds files only")
            out.append(p)
    return out


def content_mac(key: bytes, tree: Path) -> bytes:
    mac = hmac.new(key, b"tree:" + tree.name.encode(), hashlib.sha256)
    for p in files_of(tree):
        rel = p.relative_to(tree).as_posix().encode()
        data = p.read_bytes()
        mode = b"x" if p.stat().st_mode & stat.S_IXUSR else b"-"
        mac.update(len(rel).to_bytes(4, "little") + rel + mode + len(data).to_bytes(8, "little") + data)
    return mac.digest()


def pack(tree: Path) -> bytes:
    buf = io.BytesIO()
    with tarfile.open(fileobj=buf, mode="w:gz", format=tarfile.PAX_FORMAT) as tar:
        for p in files_of(tree):
            info = tar.gettarinfo(str(p), arcname=p.relative_to(tree).as_posix())
            info.uid = info.gid = 0
            info.uname = info.gname = ""
            with open(p, "rb") as handle:
                tar.addfile(info, handle)
    return buf.getvalue()


def aead():
    try:
        from cryptography.hazmat.primitives.ciphers.aead import AESGCM
    except ImportError:
        sys.exit("source-vault: needs Python's cryptography package (python3-cryptography)")
    return AESGCM


def vault_of(rel: str) -> Path:
    return ROOT / (rel + ".vault")


def read_vault(path: Path) -> tuple[bytes, bytes, bytes]:
    blob = path.read_bytes()
    if blob[:4] != MAGIC or len(blob) < 4 + 32 + 12 + 16:
        raise ValueError(f"{path} isn't a vault file")
    return blob[4:36], blob[36:48], blob[48:]


def open_vault(key: bytes, rel: str) -> tuple[bytes, bytes]:
    """(content MAC, tar.gz) of a vault; ValueError when it doesn't open with this key."""
    path = vault_of(rel)
    mac, nonce, sealed = read_vault(path)
    try:
        data = aead()(key).decrypt(nonce, sealed, MAGIC + Path(rel).name.encode() + mac)
    except Exception:
        raise ValueError(f"{path.name} doesn't open with this key (a different key, or the file is damaged)") from None
    return mac, data


def cmd_keygen(_args) -> int:
    path = key_path()
    if path.exists():
        print(f"A key is already at {path}; not replaced (vaults sealed with it would no longer open).")
        return 1
    path.parent.mkdir(parents=True, exist_ok=True)
    fd = os.open(path, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o600)
    with os.fdopen(fd, "w") as handle:
        handle.write(secrets.token_hex(32) + "\n")
    print(f"Key written to {path} (mode 600). Keep a copy somewhere safe: without it the sealed source can't be opened.")
    return 0


def cmd_seal(_args) -> int:
    key = load_key()
    for rel in TREES:
        tree, vault = ROOT / rel, vault_of(rel)
        if not tree.is_dir():
            print(f"{rel}: no plaintext folder here (open it first); {vault.name} left as it is")
            continue
        mac = content_mac(key, tree)
        if vault.exists():
            try:
                old, _ = open_vault(key, rel)
                if hmac.compare_digest(old, mac):
                    print(f"{rel}: unchanged")
                    continue
            except ValueError as exc:
                sys.exit(f"source-vault: {exc}; not overwritten")
        nonce = secrets.token_bytes(12)
        sealed = aead()(key).encrypt(nonce, pack(tree), MAGIC + Path(rel).name.encode() + mac)
        tmp = vault.with_name(vault.name + ".tmp")
        tmp.write_bytes(MAGIC + mac + nonce + sealed)
        os.replace(tmp, vault)
        print(f"{rel}: sealed into {vault.relative_to(ROOT)} ({len(files_of(tree))} files)")
    return 0


def cmd_open(args) -> int:
    key = load_key()
    for rel in TREES:
        tree, vault = ROOT / rel, vault_of(rel)
        if not vault.exists():
            print(f"{rel}: no {vault.name}")
            continue
        try:
            mac, data = open_vault(key, rel)
        except ValueError as exc:
            sys.exit(f"source-vault: {exc}")
        if tree.is_dir() and files_of(tree):
            if hmac.compare_digest(content_mac(key, tree), mac):
                print(f"{rel}: already open and the same")
                continue
            if not args.force:
                sys.exit(f"source-vault: {rel} has changes the vault doesn't (seal them, or open --force to replace "
                         "the folder's files with the vault's)")
        tree.mkdir(parents=True, exist_ok=True)
        with tarfile.open(fileobj=io.BytesIO(data), mode="r:gz") as tar:
            tar.extractall(tree, filter="data")
        print(f"{rel}: opened from {vault.name}")
    return 0


def cmd_check(_args) -> int:
    path = key_path()
    if not path.exists():
        print(f"no key at {path}")
        return 2
    key = load_key()
    stale = 0
    for rel in TREES:
        tree = ROOT / rel
        if not vault_of(rel).exists():
            print(f"{rel}: not sealed yet")
            stale = 1
            continue
        try:
            mac, _ = open_vault(key, rel)
        except ValueError as exc:
            print(exc)
            return 2
        if not tree.is_dir():
            print(f"{rel}: sealed (no plaintext folder here)")
        elif hmac.compare_digest(content_mac(key, tree), mac):
            print(f"{rel}: sealed, up to date")
        else:
            print(f"{rel}: changed since it was sealed (run: python3 tools/source-vault.py seal)")
            stale = 1
    return stale


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    sub.add_parser("keygen").set_defaults(run=cmd_keygen)
    sub.add_parser("seal").set_defaults(run=cmd_seal)
    o = sub.add_parser("open")
    o.add_argument("--force", action="store_true", help="replace local changes with the vault's files")
    o.set_defaults(run=cmd_open)
    sub.add_parser("check").set_defaults(run=cmd_check)
    args = ap.parse_args()
    return args.run(args)


if __name__ == "__main__":
    sys.exit(main())
