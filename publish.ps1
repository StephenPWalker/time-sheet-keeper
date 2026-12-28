# Builds a self-contained, single-file TimeSheetKeeper.exe (no .NET install needed to run it).
# Usage:  .\publish.ps1            -> publish\win-x64\TimeSheetKeeper.exe
#         .\publish.ps1 win-arm64  -> other runtimes: win-arm64, linux-x64, osx-arm64, osx-x64
param([string]$Runtime = "win-x64")
$ErrorActionPreference = "Stop"
dotnet publish "$PSScriptRoot/src/TimeSheetKeeper.App/TimeSheetKeeper.App.csproj" `
    -c Release -r $Runtime -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o "$PSScriptRoot/publish/$Runtime"
Write-Host "Done: $PSScriptRoot/publish/$Runtime"
