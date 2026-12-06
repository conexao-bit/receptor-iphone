#!/usr/bin/env bash
# Compila o uxplay.exe. Rodar num shell MSYS2 UCRT64, na raiz do repositorio.
set -euo pipefail

pacman -S --needed --noconfirm \
  mingw-w64-ucrt-x86_64-cmake \
  mingw-w64-ucrt-x86_64-gcc \
  mingw-w64-ucrt-x86_64-ninja \
  mingw-w64-ucrt-x86_64-pkgconf \
  mingw-w64-ucrt-x86_64-libplist \
  mingw-w64-ucrt-x86_64-openssl \
  mingw-w64-ucrt-x86_64-gstreamer \
  mingw-w64-ucrt-x86_64-gst-plugins-base \
  mingw-w64-ucrt-x86_64-gst-plugins-good \
  mingw-w64-ucrt-x86_64-gst-plugins-bad \
  mingw-w64-ucrt-x86_64-gst-libav \
  mingw-w64-ucrt-x86_64-ntldd

# NO_MARCH_NATIVE: sem ele o UxPlay compila com -march=native, otimizado para
# o processador do servidor do CI; num PC sem as mesmas instrucoes (AVX-512,
# por exemplo) o uxplay.exe cai com instrucao ilegal (0xc000001d), como na 0.2.1.
cmake -G Ninja -S uxplay -B uxplay/build -DNO_MARCH_NATIVE=ON
ninja -C uxplay/build

# Conferencia: codigo x86-64 generico nao usa registradores AVX (ymm/zmm).
if objdump -d uxplay/build/uxplay.exe | grep -qE '%[yz]mm[0-9]'; then
  echo "uxplay.exe usa instrucoes AVX: compilado para um processador especifico" >&2
  exit 1
fi
