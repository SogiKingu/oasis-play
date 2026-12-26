#!/bin/bash
# Builds liboasisnetplay.so inside the KDE runtime that Flathub's Dolphin uses (org.kde.Platform 6.11), from this folder:
#   flatpak install --user flathub org.kde.Sdk//6.11
#   flatpak run --user --filesystem=home --command=bash org.kde.Sdk//6.11 "$PWD/build-lin.sh"
set -e
cd "$(dirname "$0")"; T=$(mktemp -d)
MOC=$(ls /usr/lib/libexec/moc /usr/lib/x86_64-linux-gnu/libexec/moc /usr/libexec/moc /usr/lib/qt6/moc 2>/dev/null | head -1); [ -n "$MOC" ] || MOC=$(qtpaths6 --query QT_INSTALL_LIBEXECS)/moc
G=$(dirname "$(find /usr/include -name qgenericplugin.h | head -1)"); "$MOC" -I"$G/.." -I"$G" oasisnetplay.cpp -o "$T/oasisnetplay.moc"
g++ -std=c++20 -O2 -fPIC -shared -DQT_NO_DEBUG -DQT_PLUGIN -I"$T" $(pkg-config --cflags Qt6Widgets) oasisnetplay.cpp -o liboasisnetplay.so $(pkg-config --libs Qt6Widgets) -s
ls -la liboasisnetplay.so
