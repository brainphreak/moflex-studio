#!/bin/sh
# Publish a Moflex Studio version for Windows, macOS and Linux: the clownsec.com update channel (what the
# app's Update button reads) and a GitHub release, both with the same files made by package.sh:
#   Moflex.Studio.zip                 Windows       latest.txt        version, md5
#   Moflex.Studio-macos-arm64.zip     Apple Silicon latest-macos.txt  version, md5 arm64, md5 x64
#   Moflex.Studio-macos-x64.zip       Intel Mac
#   Moflex.Studio-x86_64.AppImage     Linux         latest-linux.txt  version, md5
#   ./release.sh 2.6 notes.md
set -e
cd "$(dirname "$0")"
VER="$1"; NOTES="$2"
[ -n "$VER" ] && [ -f "$NOTES" ] || { echo "usage: ./release.sh VERSION NOTES.md"; exit 1; }
SERVER=brainphreak:/var/www/html/clownsec/studio
URL=https://www.clownsec.com/studio

SRC_VER=$(sed -n 's/.*const string AppVersion = "\([^"]*\)".*/\1/p' gui/*.cs | head -1)
[ "$SRC_VER" = "$VER" ] || { echo "AppVersion in gui/ is $SRC_VER, not $VER"; exit 1; }
[ -z "$(git status --porcelain --untracked-files=no)" ] || { echo "commit first (the packages are made from HEAD)"; exit 1; }
git merge-base --is-ancestor HEAD origin/main 2>/dev/null || git push -q origin HEAD:main

./package.sh                                            # (OUT=... to build elsewhere than dist/)
D=${OUT:-dist}
m() { md5 -q "$1" 2>/dev/null || md5sum "$1" | cut -d' ' -f1; }
W=$(m $D/Moflex.Studio.zip); A=$(m $D/Moflex.Studio-macos-arm64.zip); X=$(m $D/Moflex.Studio-macos-x64.zip); L=$(m $D/Moflex.Studio-x86_64.AppImage)
printf '%s\n%s\n' "$VER" "$W" > $D/latest.txt
printf '%s\n%s\n%s\n' "$VER" "$A" "$X" > $D/latest-macos.txt
printf '%s\n%s\n' "$VER" "$L" > $D/latest-linux.txt
: > $D/index.html                                       # the folder is never listed

# the packages first, the version files last: nobody is offered a version whose files aren't there yet
rsync $D/Moflex.Studio.zip $D/Moflex.Studio-macos-arm64.zip $D/Moflex.Studio-macos-x64.zip $D/Moflex.Studio-x86_64.AppImage $D/index.html "$SERVER/"
ssh "${SERVER%%:*}" "chmod 644 ${SERVER#*:}/Moflex.Studio*"
for f in Moflex.Studio.zip:$W Moflex.Studio-macos-arm64.zip:$A Moflex.Studio-macos-x64.zip:$X Moflex.Studio-x86_64.AppImage:$L; do
    GOT=$(curl -sL "$URL/${f%%:*}?v=$VER" | (md5 -q 2>/dev/null || md5sum | cut -d' ' -f1))
    [ "$GOT" = "${f##*:}" ] || { echo "server ${f%%:*} md5 $GOT != ${f##*:} -- version files NOT updated"; exit 1; }
    sleep 2
done
rsync $D/latest.txt $D/latest-macos.txt $D/latest-linux.txt "$SERVER/"
ssh "${SERVER%%:*}" "chmod 644 ${SERVER#*:}/latest*.txt"
for t in latest.txt latest-macos.txt latest-linux.txt; do echo "$t: $(curl -sL "$URL/$t?t=$(date +%s)" | tr '\n' ' ')"; done

gh release create "v$VER" $D/Moflex.Studio.zip $D/Moflex.Studio-macos-arm64.zip $D/Moflex.Studio-macos-x64.zip \
    $D/Moflex.Studio-x86_64.AppImage --title "Moflex Studio $VER" --target "$(git rev-parse HEAD)" -F "$NOTES"
echo "released $VER"
