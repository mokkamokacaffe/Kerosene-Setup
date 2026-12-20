[CmdletBinding()]
param(
    [string]$Packages,
    [switch]$Test,
    [switch]$SkipArtwork,
    [switch]$FetchTools,
    [string]$OutputDir,
    [string]$CatalogFixtures
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$assets = $dist
if ($OutputDir) {
    $dist = [IO.Path]::GetFullPath($OutputDir)
    [void][IO.Directory]::CreateDirectory($dist)
}
if (!$Packages) { $Packages = Join-Path $assets 'packages' }
$Packages = (Resolve-Path -LiteralPath $Packages).Path
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Use Windows x64 with .NET Framework 4.8.' }
if (!$SkipArtwork) {
    & node (Join-Path $PSScriptRoot 'preview\package.cjs')
    if ($LASTEXITCODE -ne 0) { throw 'Preview packaging failed.' }
}
if ($dist -ne $assets) {
    foreach ($asset in 'app.ico','bay.png','icon.png') {
        Copy-Item -LiteralPath (Join-Path $assets $asset) -Destination $dist
    }
    & node (Join-Path $PSScriptRoot 'preview\package.cjs') --html-only $dist
    if ($LASTEXITCODE -ne 0) { throw 'HTML preview generation failed.' }
}
# Verify the public catalogue with the official signed .NET Framework library.
$cache = Join-Path $assets 'msi-tools'
[void][IO.Directory]::CreateDirectory($cache)
$nuget = Join-Path $cache 'bouncycastle.cryptography.2.7.0.nupkg'
if (!(Test-Path -LiteralPath $nuget)) {
    if (!$FetchTools) { throw 'Run Build.ps1 with -FetchTools to fetch the pinned Workshop verifier.' }
    Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/bouncycastle.cryptography/2.7.0/bouncycastle.cryptography.2.7.0.nupkg' -OutFile $nuget
}
if ((Get-FileHash -LiteralPath $nuget -Algorithm SHA256).Hash -ne 'f091ffccab4d03993e660bace277659a79dee0972f54d7f1f4bd46d680966241') {
    throw 'Unexpected Workshop verifier package hash.'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$verifier = Join-Path $dist 'BouncyCastle.Cryptography.dll'
$licence = Join-Path $dist 'BouncyCastle-LICENSE.md'
$archive = [IO.Compression.ZipFile]::OpenRead($nuget)
try {
    if (!(Test-Path -LiteralPath $verifier) -or (Get-FileHash -LiteralPath $verifier).Hash -ne '4f96977e9c67334742c683410b3a361258219f0d3084a5e0bc10fba96cf23a0d') {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('lib/net461/BouncyCastle.Cryptography.dll'), $verifier, $true)
    }
    if (!(Test-Path -LiteralPath $licence) -or (Get-FileHash -LiteralPath $licence).Hash -ne 'be0592a6c76f398356fbf252a4fb43476fb3ca3c45331428c2f4f22c499e8311') {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('LICENSE.md'), $licence, $true)
    }
} finally { $archive.Dispose() }
if ((Get-FileHash -LiteralPath $verifier).Hash -ne '4f96977e9c67334742c683410b3a361258219f0d3084a5e0bc10fba96cf23a0d') { throw 'Incorrect verifier library.' }
$flags = @("/reference:$verifier", "/resource:$licence,BouncyCastle-LICENSE.md",'/nologo','/platform:x64','/optimize+','/codepage:65001','/warn:4',"/win32icon:$dist\app.ico",
           "/resource:$dist\bay.png,bay.png","/resource:$dist\icon.png,icon.png","/resource:$root\data\banner.png,logo.png")
foreach ($dep in 'System.Core','System.Xaml','System.Web.Extensions','System.IO.Compression','System.Windows.Forms',
                 'WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework') {
    $flags += "/reference:$framework\$dep.dll"
}
$digests = @{
    'larp'='96670568da388bc843266c3d0da31a5c756065734b75f6f12d9f8e829375ec5a'
    'victory-darner'='d914787520445b3dfd4941c6a31f159e79517fc7c10b1bd60131d6ee5e0e9fca'
}
foreach ($family in $digests.Keys) {
    $file = Join-Path $Packages "Kerosene-0.14.0-alpha-$family.zip"
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $digests[$family]) {
        throw "Package hash mismatch for $family."
    }
    $flags += "/resource:$file,$family.zip"
}
$sources = @(Get-ChildItem -LiteralPath "$PSScriptRoot\windows" -Filter '*.cs' | Sort-Object Name | Select-Object -ExpandProperty FullName)
& $compiler @flags /target:winexe /main:KeroseneSetup.Program "/out:$dist\Kerosene-Setup.exe" @sources
if ($LASTEXITCODE -ne 0) { throw 'Setup build failed.' }
if ($Test) {
    & $compiler @flags /target:exe /main:KeroseneSetup.Tests "/out:$dist\SetupTests.exe" @sources "$PSScriptRoot\tests\Tests.cs" "$PSScriptRoot\tests\CatalogTests.cs" "$PSScriptRoot\tests\WorkshopPlanTests.cs" "$PSScriptRoot\tests\WorkshopTests.cs" "$PSScriptRoot\tests\SetupLogTests.cs" "$PSScriptRoot\tests\VerificationTests.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    $testArgs = @()
    if ($CatalogFixtures) { $testArgs += (Resolve-Path -LiteralPath $CatalogFixtures).Path }
    & "$dist\SetupTests.exe" @testArgs
    if ($LASTEXITCODE -ne 0) { throw 'Setup tests failed.' }
    & node (Join-Path $PSScriptRoot 'preview\check.cjs') $dist
    if ($LASTEXITCODE -ne 0) { throw 'Preview tests failed.' }
}
$hashes = foreach ($f in 'Kerosene-Setup.exe','Kerosene-Setup.html','BouncyCastle.Cryptography.dll','BouncyCastle-LICENSE.md') {
    $digest = (Get-FileHash -LiteralPath (Join-Path $dist $f) -Algorithm SHA256).Hash
    $digest.ToLowerInvariant() + '  ' + $f
}
Set-Content -LiteralPath "$dist\SHA256SUMS.txt" -Value $hashes -Encoding ASCII
$hashes
