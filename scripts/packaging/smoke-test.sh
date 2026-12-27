#!/usr/bin/env bash
set -euo pipefail

# Checks that a packaged command line program works on this computer.
# Usage: smoke-test.sh <expected version> <path to stunstick> [arguments before each command]

version="${1:?Usage: smoke-test.sh <expected version> <path to stunstick>}"
shift
stunstick=("$@")

models="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../src/Stunstick.App.Tests/TestModels" && pwd)"
work="$(mktemp -d)"
# Windows can refuse to delete the current folder or a file that was just closed. That is no failed check.
trap 'cd /; rm -rf "$work" || true' EXIT
cd "$work"

fail() { echo "FAILED: $1" >&2; [[ ! -f log.txt ]] || cat log.txt >&2; exit 1; }
run() { "${stunstick[@]}" "$@" > log.txt 2>&1 || fail "stunstick $*"; }

[[ "$("${stunstick[@]}" --version | tr -d '\r')" == "Stunstick $version" ]] || fail "wrong version"

mkdir -p addon/materials/test addon/sound
echo '{ "title": "Smoke test", "type": "tool", "tags": ["fun"], "ignore": [] }' > addon/addon.json
echo '"VertexLitGeneric" { }' > addon/materials/test/a.vmt
head -c 3000000 /dev/urandom > addon/sound/noise.wav

for package in out.gma out.vpk out.fpx; do
  run pack --in addon --out "$package"
  run inspect "$package"
  run unpack --in "$package" --out "from-$package" --verify
  cmp addon/materials/test/a.vmt "from-$package/materials/test/a.vmt" || fail "$package changed a.vmt"
  cmp addon/sound/noise.wav "from-$package/sound/noise.wav" || fail "$package changed noise.wav"
  echo "ok: $package"
done

run pack --in addon --out split_dir.vpk --multi-file --split-mb 1 --vpk-version 2 --with-md5
run unpack --in split_dir.vpk --out from-split --verify --verify-md5
cmp addon/sound/noise.wav from-split/sound/noise.wav || fail "split VPK changed noise.wav"
echo "ok: split VPK"

mkdir model
cp "$models"/robot.* model/
run decompile --mdl model/robot.mdl --out source
grep -q 'skinfamilies' source/robot/model.qc || fail "the QC file is not complete"
echo "ok: decompile"

# Only the macOS packages contain a compiler.
if [[ "$(uname -s)" == Darwin && "${stunstick[0]}" == */cli/stunstick ]]; then
  mkdir game
  echo '"GameInfo" { "FileSystem" { "SteamAppId" "4000" "SearchPaths" { "Game" "|gameinfo_path|." } } }' > game/gameinfo.txt
  run compile --qc source/robot/model.qc --game game
  for extension in mdl vvd dx90.vtx phy; do
    [[ -s "game/models/test/robot.$extension" ]] || fail "compiling did not make robot.$extension"
  done
  # Games expect the bones right after a header of 408 bytes.
  [[ "$(od -An -t d4 -j 160 -N 4 game/models/test/robot.mdl | tr -d ' ')" == 408 ]] || fail "the model has a layout that games cannot read"
  # Without this byte, objects do not come to rest in games.
  [[ "$(od -An -t u1 -j 76 -N 1 game/models/test/robot.phy | tr -d ' ')" != 0 ]] || fail "the collision model is not complete"
  echo "ok: compile"
fi

if "${stunstick[@]}" unpack --in missing.vpk --out nowhere > log.txt 2>&1; then
  fail "a missing file was not an error"
fi
grep -q 'missing.vpk' log.txt || fail "the error does not name the missing file"
echo "ok: errors"

# Steam does not run here, but this message appears only after the Steam library was loaded.
"${stunstick[@]}" workshop quota --appid 4000 > log.txt 2>&1 && fail "Steam should not be available"
grep -q 'Could not connect to Steam' log.txt || fail "the Steam library did not load"
echo "ok: Steam library"

echo "All checks passed for Stunstick $version."
