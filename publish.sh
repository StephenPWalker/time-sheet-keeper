#!/usr/bin/env bash
# Builds a self-contained, single-file executable (no .NET install needed to run it).
# Usage:  ./publish.sh            -> publish/win-x64/TimeSheetKeeper.exe
#         ./publish.sh linux-x64  -> other runtimes: win-arm64, linux-x64, osx-arm64, osx-x64
set -euo pipefail
RID="${1:-win-x64}"
DIR="$(cd "$(dirname "$0")" && pwd)"
dotnet publish "$DIR/src/TimeSheetKeeper.App/TimeSheetKeeper.App.csproj" \
    -c Release -r "$RID" -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "$DIR/publish/$RID"
echo "Done: $DIR/publish/$RID"
