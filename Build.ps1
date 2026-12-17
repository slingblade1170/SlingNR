$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
foreach($project in @('src\Sling.csproj','rescue\Rescue.csproj')){
 dotnet publish $project -c Portable -r win-x64 --self-contained true -p:Optimize=true -p:DebugType=none -p:DebugSymbols=false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o .\portable
 if($LASTEXITCODE){throw "Publish failed for $project"}
}
Write-Host "Open portable\Start.cmd. Keep both executables beside SlingData."
