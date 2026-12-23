#!/bin/bash
# 사용법: tests/run-ui.sh <작업 폴더> <스크립트...>
# bg-*.txt 는 마우스를 쓰지 않으므로 동시에 실행하고, 나머지는 실제 마우스를 쓰므로 차례로 실행한다.
# 실행할 때마다 새 데이터 폴더를 만든다.
work="$1/$(date +%H%M%S)"; shift; mkdir -p "$work/out"
one() {
  s="$1"; mkdir -p "$work/$s"
  [ -d "tests/ui/$s.data" ] && cp -r "tests/ui/$s.data/." "$work/$s/"
  sed "s|out/|$work/out/|" "tests/ui/$s.txt" | TODOMEMO_DIR="$work/$s" TODOMEMO_BG="$2" timeout $((110 + ${TODOMEMO_WAIT:-45})) "${BIN:-build/test}/UiDriver.exe" > "$work/out/$s.log" 2>&1
  echo "=== $s: $(tail -1 "$work/out/$s.log") ($(grep -c ^PASS "$work/out/$s.log") pass)"; grep -E '^FAIL|USER ACTIVE|ABORT' "$work/out/$s.log"; true
}
echo "$work"
for s in "$@"; do case "$s" in bg-*) one "$s" 1 & ;; esac; done; wait
for s in "$@"; do case "$s" in bg-*) ;; *) one "$s" 0 ;; esac; done
