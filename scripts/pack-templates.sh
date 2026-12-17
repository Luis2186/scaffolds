#!/usr/bin/env bash
# Creates one installable package per .NET template, and one file with the skills. The release uploads them.
# The file names have no version, so that the install commands never change.
# Usage: scripts/pack-templates.sh <output folder> [version, default 0.0.0]
set -euo pipefail
[ $# -gt 0 ] || { echo "Usage: $0 <output folder> [version]" >&2; exit 1; }
mkdir -p "$1"
output="$(cd "$1" && pwd)" # before changing folder, so that a relative path works
version="${2:-0.0.0}"
cd "$(dirname "${BASH_SOURCE[0]}")/.."

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
# Windows programs need a drive path.
native() { if command -v cygpath >/dev/null; then cygpath -m "$1"; else echo "$1"; fi; }

for config in templates/dotnet/*/.template.config/template.json; do
  folder="$(basename "$(dirname "$(dirname "$config")")")"
  name="$(sed -n 's/.*"shortName": "\(.*\)".*/\1/p' "$config")"
  dotnet pack packaging/Template.csproj --nologo -v quiet -o "$(native "$work/packages")" \
    -p:TemplateFolder="$folder" -p:PackageId="$name" -p:Version="$version" \
    -p:BaseIntermediateOutputPath="$(native "$work")/obj/$folder/"
  mv "$work/packages/$name.$version.nupkg" "$output/$name.nupkg"
done

mkdir -p "$work/scaffold-skills/scripts"
cp -r skills "$work/scaffold-skills/"
cp scripts/install-skills.sh "$work/scaffold-skills/scripts/"
(cd "$work" && tar -czf skills.tar.gz scaffold-skills)
mv "$work/skills.tar.gz" "$output/scaffold-skills.tar.gz"
ls "$output"
