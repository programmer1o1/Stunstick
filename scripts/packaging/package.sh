#!/usr/bin/env bash
set -euo pipefail

# Builds one release ZIP. Run it on macOS, which can build the packages for every platform.
# Users do not need .NET, because each program contains it.

usage="Usage: package.sh <osx-arm64|osx-x64|linux-x64|win-x64> <version> [output directory]"
rid="${1:?$usage}"
version="${2:?$usage}"
repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
dist="${3:-$repo_root/dist}"

case "$rid" in
  osx-arm64|osx-x64) steam_library="libsteam_api.dylib" ;;
  linux-x64) steam_library="libsteam_api.so" ;;
  win-x64) steam_library="steam_api64.dll" ;;
  *) echo "$usage" >&2; exit 1 ;;
esac
if [[ ! "$version" =~ ^([0-9]+\.[0-9]+\.[0-9]+)(-[0-9A-Za-z.-]+)?$ ]]; then
  echo "The version must look like 1.2.3 or 1.2.3-experimental, not \"$version\"." >&2
  exit 1
fi
number="${BASH_REMATCH[1]}"

if [[ "$(uname -s)" != "Darwin" ]]; then
  echo "Run this script on macOS." >&2
  exit 1
fi

studiomdl="$repo_root/tools/studiomdl/bin"
if [[ "$rid" == osx-* ]]; then
  for file in studiomdl libvphysics.dylib vphysics-LICENSE.txt; do
    if [[ ! -f "$studiomdl/$file" ]]; then
      echo "Missing $studiomdl/$file. Run scripts/toolchain/build_studiomdl.sh first." >&2
      exit 1
    fi
  done
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
name="Stunstick-v$version-$rid"
package="$work/$name"
mkdir -p "$package" "$dist"

publish() {
  dotnet publish "$repo_root/src/$1" -c Release -r "$rid" --self-contained -o "$2" --nologo -v quiet \
    -p:PublishSingleFile=true -p:DebugType=embedded -p:ContinuousIntegrationBuild=true \
    -p:Version="$version" -p:AssemblyVersion="$number.0" -p:FileVersion="$number.0"
  # The build also copies a StudioMDL that was built on this computer. Only the macOS packages include it.
  rm -rf "$2/tools"

  # Without the Steam library, everything works except the Workshop.
  if [[ ! -f "$2/$steam_library" ]]; then
    echo "Missing $steam_library in $1." >&2
    exit 1
  fi
}

packages_root="$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')"

# Copies a file from the newest version of a NuGet package.
package_file() {
  local folder
  folder="$(find "$packages_root/$1" -mindepth 1 -maxdepth 1 -type d | sort -V | tail -1)"
  cp "$folder/$2" "$3"
}

add_licenses() {
  mkdir -p "$1/licenses"
  cp "$repo_root/LICENSE.txt" "$repo_root/THIRD-PARTY-NOTICES.md" "$1/"
  cp "$repo_root/src/ThirdParty/Steamworks.NET/LICENSE.txt" "$1/licenses/Steamworks.NET.txt"
  package_file "microsoft.netcore.app.runtime.$rid" LICENSE.TXT "$1/licenses/dotnet.txt"
  package_file "microsoft.netcore.app.runtime.$rid" THIRD-PARTY-NOTICES.TXT "$1/licenses/dotnet-third-party.txt"
  if [[ "$rid" == osx-* ]]; then
    cp "$repo_root/tools/MDLForge/LICENSE" "$1/licenses/studiomdl-source-sdk.txt"
    cp "$repo_root/tools/MDLForge/thirdpartylegalnotices.txt" "$1/licenses/studiomdl-source-sdk-third-party.txt"
    cp "$studiomdl/vphysics-LICENSE.txt" "$1/licenses/studiomdl-vphysics.txt"
  fi
}

add_desktop_files() {
  add_licenses "$1"
  package_file skiasharp LICENSE.txt "$1/licenses/SkiaSharp.txt"
  package_file skiasharp THIRD-PARTY-NOTICES.txt "$1/licenses/SkiaSharp-third-party.txt"
  if [[ "$rid" == win-* ]]; then
    package_file avalonia.angle.windows.natives LICENSE "$1/licenses/ANGLE.txt"
  fi
  # The Help tab opens these.
  cp "$repo_root"/{README,CROSS_PLATFORM,FAQ,CHANGELOG,parity}.md "$1/"
  mkdir -p "$1/docs/images" "$1/tools/studiomdl"
  cp "$repo_root"/docs/images/* "$1/docs/images/"
  cp "$repo_root/tools/studiomdl/README.md" "$1/tools/studiomdl/"
}

# Gives programs a signature that names no developer. macOS calls an app without any signature damaged.
# Signatures from the makers of the libraries stay as they are.
sign() {
  local file
  for file in "$@"; do
    codesign --verify "$file" 2>/dev/null || codesign --force --sign - "$file"
  done
}

add_studiomdl() {
  local file needs promised
  promised="$(sed -n '/LSMinimumSystemVersion/{n;s/.*<string>\(.*\)<\/string>.*/\1/p;}' "$repo_root/scripts/packaging/Info.plist")"
  for file in "$studiomdl"/{studiomdl,libvphysics.dylib}; do
    needs="$(otool -l "$file" | awk '$1 == "minos" { print $2; exit }')"
    if [[ "$needs" != "$promised" ]]; then
      echo "$file needs macOS $needs, but the app promises macOS $promised. Run scripts/toolchain/build_studiomdl.sh again." >&2
      exit 1
    fi
  done
  mkdir -p "$1/tools/studiomdl/bin"
  cp "$studiomdl"/{studiomdl,libvphysics.dylib,vphysics-LICENSE.txt} "$1/tools/studiomdl/bin/"
  sign "$1"/tools/studiomdl/bin/{studiomdl,libvphysics.dylib}
}

publish Stunstick.Cli "$package/cli"
add_licenses "$package/cli"

if [[ "$rid" == osx-* ]]; then
  add_studiomdl "$package/cli"

  app="$package/Stunstick.app/Contents"
  publish Stunstick.Desktop "$app/MacOS"
  mkdir -p "$app/Resources"
  add_desktop_files "$app/Resources"
  add_studiomdl "$app/Resources"
  cp "$repo_root/src/Stunstick.Desktop/Assets/stunstick.icns" "$app/Resources/"
  sed "s/@VERSION@/$number/g" "$repo_root/scripts/packaging/Info.plist" > "$app/Info.plist"

  sign "$app"/MacOS/*.dylib "$package"/cli/{stunstick,*.dylib}
  codesign --force --sign - "$package/Stunstick.app" 2>/dev/null
  codesign --verify --deep --strict "$package/Stunstick.app"
else
  publish Stunstick.Desktop "$package/desktop"
  add_desktop_files "$package/desktop"
fi

cp "$repo_root/scripts/packaging/start-here-${rid%%-*}.txt" "$package/Start here.txt"
if [[ "$rid" == win-* ]]; then
  sed -i '' $'s/$/\r/' "$package/Start here.txt"
fi

zip_path="$dist/$name.zip"
rm -f "$zip_path"
if [[ "$rid" == osx-* ]]; then
  ditto -c -k --norsrc --noextattr --noacl --keepParent "$package" "$zip_path"
else
  (cd "$work" && zip -qrX "$zip_path" "$name")
fi
echo "$zip_path"
