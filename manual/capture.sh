#!/bin/bash
# 실제 앱(테스트 빌드)을 예시 데이터로 실행해 설명서용 화면을 찍는다. 사용자의 할 일은 읽지도 쓰지도 않는다.
# 사용법: manual/capture.sh [이름...]   결과: manual/shots/*.png
cd "$(dirname "$0")/.." || exit 1
PWD_W="$(cygpath -m "$PWD")/manual/shots"; tmp="$(cygpath -m "$(mktemp -d)")"; mkdir -p manual/shots
[ $# -eq 0 ] && set -- $(cd manual/capture && ls *.txt | sed 's/\.txt$//')
for s in "$@"; do (
  mkdir -p "$tmp/$s"; d=manual/capture/$s.data; [ -d "$d" ] || d=manual/capture/base.data; cp "$d"/* "$tmp/$s/"
  sed "s|out/|$PWD_W/|" manual/capture/$s.txt | TODOMEMO_DIR="$tmp/$s" TODOMEMO_BG=1 timeout 100 build/test/UiDriver.exe | sed "s/^/[$s] /"
) & done; wait
