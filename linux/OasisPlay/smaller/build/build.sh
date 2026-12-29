#!/bin/bash
# chdman alone, from MAME's official source (tag mame0289), without SDL: only the clipboard used it, and chdman has none.
# source: git clone --depth 1 --filter=blob:none --sparse --branch mame0289 https://github.com/mamedev/mame.git (commit f34f0250), with
#   src/lib/util src/osd src/tools/chdman.cpp 3rdparty/{flac,zlib,zstd,lzma,utf8proc,expat}; the .chd it makes are the same bytes as the official one's
# build.sh <mame source folder> <folder with SDL3/SDL.h of this script> <out>; run in an ubuntu:22.04 container with gcc-12 / g++-12
set -eo pipefail; M=$(cd "$1"; pwd); S=$(cd "$2"; pwd); O=$3; T=$(mktemp -d); cd "$M"; P=3rdparty
D="-DPTR64=1 -DLSB_FIRST -DNDEBUG -DCRLF=2 -DSDLMAME_UNIX -DSDLMAME_LINUX -DSDLMAME_SDL3 -DUTF8PROC_STATIC -DFLAC__NO_DLL -DXML_STATIC -DZ7_ST -D_7ZIP_ST -DHAVE_CONFIG_H -DHAVE_LROUND=1 -DHAVE_FSEEKO -DHAVE_INTTYPES_H -DHAVE_STDINT_H -DHAVE_STDBOOL_H -DHAVE_STDIO_H -DHAVE_STDLIB_H -DHAVE_STRING_H -DENABLE_64_BIT_WORDS=1 -DOGG_FOUND=0 -DFLAC__HAS_OGG=0 -DFLAC__SYS_LINUX -DHAVE_BSWAP16 -DHAVE_BSWAP32 -DCPU_IS_BIG_ENDIAN=0 -DCPU_IS_LITTLE_ENDIAN=1 -DWORDS_BIGENDIAN=0 -D_FILE_OFFSET_BITS=64 -D_LARGEFILE_SOURCE -DHAVE_UNISTD_H -DZSTD_DISABLE_ASM"
I="-I$S -Isrc/osd -Isrc/lib/util -Isrc/lib -Isrc/osd/modules/lib -Isrc/osd/modules/file -I$P -I$P/zlib -I$P/zstd/lib -I$P/flac/include -I$P/flac/src/libFLAC/include -I$P/expat/lib -I$P/utf8proc"
F="-O2 -pipe -ffunction-sections -fdata-sections -fno-strict-aliasing -w $D $I"
printf '#define BARE_BUILD_VERSION "0.289"\n#define BARE_VCS_REVISION ""\nextern const char bare_build_version[];\nextern const char bare_vcs_revision[];\nextern const char build_version[];\nconst char bare_build_version[] = BARE_BUILD_VERSION;\nconst char bare_vcs_revision[] = BARE_VCS_REVISION;\nconst char build_version[] = BARE_BUILD_VERSION " (mame0289)";\n' > $T/version.cpp
CPP="src/tools/chdman.cpp $T/version.cpp $(ls src/lib/util/{avhuff,aviio,bitmap,cdrom,chd,chdcodec,corealloc,corefile,corestr,coreutil,dvdrom,flac,harddisk,hash,hashing,huffman,ioprocs,ioprocsfilter,md5,palette,path,strformat,unicode,vbiparse,vecstream,timeconv}.cpp) src/osd/osdcore.cpp src/osd/osdsync.cpp src/osd/strconv.cpp src/osd/modules/lib/osdlib_unix.cpp src/osd/modules/file/posixdir.cpp src/osd/modules/file/posixfile.cpp src/osd/modules/file/posixptty.cpp src/osd/modules/file/posixsocket.cpp"
C="$(ls $P/zlib/{adler32,crc32,deflate,inflate,inftrees,inffast,trees,zutil,compress,uncompr}.c $P/zstd/lib/{common,compress,decompress}/*.c $P/lzma/C/{Alloc,CpuArch,LzFind,LzFindOpt,LzmaDec,LzmaEnc}.c $P/utf8proc/utf8proc.c $P/flac/src/libFLAC/*.c | grep -v ogg)"
for f in $CPP; do echo "g++-12 -std=c++20 $F -c $f -o $T/$(echo $f | tr / _).o"; done > $T/jobs; for f in $C; do echo "gcc-12 -std=gnu99 $F -c $f -o $T/$(echo $f | tr / _).o"; done >> $T/jobs
xargs -P 12 -I{} sh -c '{}' < $T/jobs
g++-12 -o "$O" $T/*.o -Wl,--gc-sections -s -static-libstdc++ -static-libgcc -lpthread -ldl -lutil
rm -rf $T; ls -l "$O"
