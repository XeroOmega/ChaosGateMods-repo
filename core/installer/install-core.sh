#!/usr/bin/env bash
# Installs or removes the ChaosGate Mods Core Pack on Linux (ChaosGate under Wine or Proton).
#
#   ./install-core.sh <ChaosGate folder>               install (swap the two core files in)
#   ./install-core.sh <ChaosGate folder> --uninstall   put the original files back
#   ./install-core.sh <ChaosGate folder> --status      only say what is installed
#
# <ChaosGate folder> is the Linux path of the folder with "ChaosGate Launcher.exe", for example
# ~/.wine/drive_c/Games/ChaosGate or ~/.local/share/Steam/steamapps/compatdata/<id>/pfx/drive_c/...
# It only swaps when both files are exactly the ChaosGate version this pack was built for, keeps the originals in
# data/core-pack/backup-<version>, and changes nothing else.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
say() { printf '%s\n' "$*"; }
stop() { printf '\nNothing was changed: %s\n' "$*" >&2; exit 1; }
hash() { if [ -f "$1" ]; then sha256sum -- "$1" | cut -d' ' -f1; else echo ""; fi; }

CG="${1:-}"; MODE="${2:-install}"
case "$CG" in --uninstall|--status) MODE="$CG"; CG="";; esac
if [ -z "$CG" ]; then
  for d in "$HERE/.." "$HERE/../.." "$PWD"; do [ -f "$d/ChaosGate Launcher.exe" ] && { CG="$d"; break; }; done
  [ -n "$CG" ] || read -r -p 'Path of your ChaosGate folder: ' CG
fi
CG="${CG%/}"
[ -f "$CG/ChaosGate Launcher.exe" ] || stop "no ChaosGate Launcher.exe in $CG."
CG="$(cd "$CG" && pwd -P)"
command -v sha256sum >/dev/null || stop "sha256sum is missing (coreutils)."

TSV="$HERE/core-files.tsv"
VER="$(awk -F'\t' '$1=="chaosgate"{print $2}' "$TSV")"
PACK="$(awk -F'\t' '$1=="corepack"{print $2}' "$TSV")"
mapfile -t ROWS < <(awk -F'\t' '$1=="file"{print $2"\t"$3"\t"$4}' "$TSV")
[ -n "$VER" ] && [ ${#ROWS[@]} -gt 0 ] || stop "core-files.tsv is missing or damaged. Download the pack again." 
BACKUP="$CG/data/core-pack/backup-$VER"
all_v=1; all_p=1
for r in "${ROWS[@]}"; do
  IFS=$'\t' read -r path van pat <<<"$r"
  h="$(hash "$CG/$path")"
  [ "$h" = "$van" ] || all_v=0
  [ "$h" = "$pat" ] || all_p=0
done

say "ChaosGate Mods Core Pack $PACK for ChaosGate $VER"
say "ChaosGate folder: $CG"
if [ $all_p = 1 ]; then say "Installed now: this Core Pack."
elif [ $all_v = 1 ]; then say "Installed now: the original ChaosGate $VER files."
else say "Installed now: core files this pack doesn't know (another ChaosGate version, or files changed by something else)."; fi
[ "$MODE" = "--status" ] && exit 0

if pgrep -i 'chaosgate|epitaph' >/dev/null 2>&1; then stop "close the game and ChaosGate first."; fi

if [ "$MODE" = "--uninstall" ]; then
  [ $all_v = 1 ] && { say "The original files are already in place."; exit 0; }
  [ $all_p = 1 ] || stop "the core files are not this Core Pack's, so they are left alone. Reinstalling ChaosGate also restores them."
  for r in "${ROWS[@]}"; do IFS=$'\t' read -r path van pat <<<"$r"
    [ "$(hash "$BACKUP/$path")" = "$van" ] || stop "the backup in $BACKUP is missing or changed. Reinstall the official ChaosGate $VER."; done
  for r in "${ROWS[@]}"; do IFS=$'\t' read -r path van pat <<<"$r"
    cp -f -- "$BACKUP/$path" "$CG/$path"
    [ "$(hash "$CG/$path")" = "$van" ] || { echo "Restoring $path failed. The backup is still in $BACKUP." >&2; exit 2; }; done
  say "Done. The original ChaosGate files are back."
  exit 0
fi

[ $all_p = 1 ] && { say "Already installed."; exit 0; }
[ $all_v = 1 ] || stop "this pack is for ChaosGate $VER and your core files don't match it. If ChaosGate updated, get the Core Pack built for your version (see the README); until then HUD Layout Editor and Smooth Fields wait, and nothing else is affected."
for r in "${ROWS[@]}"; do IFS=$'\t' read -r path van pat <<<"$r"
  [ "$(hash "$HERE/files/$path")" = "$pat" ] || stop "$path in this pack is damaged. Download the pack again."; done
for r in "${ROWS[@]}"; do IFS=$'\t' read -r path van pat <<<"$r"
  mkdir -p -- "$(dirname "$BACKUP/$path")"
  [ "$(hash "$BACKUP/$path")" = "$van" ] || cp -f -- "$CG/$path" "$BACKUP/$path"
  [ "$(hash "$BACKUP/$path")" = "$van" ] || stop "the backup of $path could not be written."; done
done_list=()
for r in "${ROWS[@]}"; do IFS=$'\t' read -r path van pat <<<"$r"
  if cp -f -- "$HERE/files/$path" "$CG/$path" && [ "$(hash "$CG/$path")" = "$pat" ]; then done_list+=("$path"); else
    for d in "${done_list[@]}" "$path"; do cp -f -- "$BACKUP/$d" "$CG/$d" || true; done
    stop "$path did not copy correctly. The original files were put back."
  fi
done
if [ -d "$HERE/plugins-available" ]; then mkdir -p "$CG/plugins-available" && cp -rf -- "$HERE/plugins-available/." "$CG/plugins-available/"; fi
say "Done. Start ChaosGate, press Insert, open All plugins and install HUD Layout Editor or Smooth Fields."
say "To undo: ./install-core.sh \"$CG\" --uninstall. Originals are kept in $BACKUP."
