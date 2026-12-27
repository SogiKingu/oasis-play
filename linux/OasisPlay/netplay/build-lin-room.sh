#!/bin/bash
# Builds liboasisroom.so with an old Qt 6 (6.2, Ubuntu 22.04: it loads in the newer Qt that Lichii and Azahar bring), from this folder:
#   podman run --rm -v "$PWD:/w:Z" ubuntu:22.04 bash -c 'apt-get update && apt-get install -y g++ qt6-base-dev libgl-dev libvulkan-dev && bash /w/build-lin-room.sh'
set -e
cd "$(dirname "$0")"; T=$(mktemp -d); I=/usr/include/x86_64-linux-gnu/qt6
/usr/lib/qt6/libexec/moc -I$I -I$I/QtGui oasisroom.cpp -o "$T/oasisroom.moc"
g++ -std=c++20 -O2 -fPIC -shared -DQT_NO_DEBUG -DQT_PLUGIN -DQT_CORE_LIB -DQT_GUI_LIB -DQT_WIDGETS_LIB -I"$T" -I$I -I$I/QtCore -I$I/QtGui -I$I/QtWidgets oasisroom.cpp -o liboasisroom.so -lQt6Widgets -lQt6Gui -lQt6Core -s
ls -la liboasisroom.so
