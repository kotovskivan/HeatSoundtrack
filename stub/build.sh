#!/bin/bash
# Сборка пустышки libatrac9.dll (без кода Sony): bash build.sh  -> ../libatrac9.dll
# Компилятор: tools/w64devkit (портативный GCC); другой — GCC_BIN=/путь/к/bin bash build.sh
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"
GCC_BIN="${GCC_BIN:-$HERE/../../w64devkit/w64devkit/bin}"
export PATH="$GCC_BIN:$PATH"
cd "$HERE"
windres libatrac9.rc -O coff -o version.o
gcc -shared -Os -s -nostdlib -e DllMain -Wl,--no-insert-timestamp -o ../libatrac9.dll libatrac9.c libatrac9.def version.o
rm -f version.o
sha256sum ../libatrac9.dll
