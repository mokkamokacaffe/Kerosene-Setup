[CmdletBinding()]
param(
    [switch]$FetchTools,
    [switch]$KeepStage,
    [string]$OutputDir,
    [string]$SevenZip = "$env:ProgramFiles\7-Zip\7z.exe"
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$source = Join-Path $PSScriptRoot 'msi'
$cache = Join-Path $dist 'msi-tools'
if ($OutputDir) { $dist = (Resolve-Path -LiteralPath $OutputDir).Path }
$verifier = Join-Path $dist 'BouncyCastle.Cryptography.dll'
$libraryHash = '4f96977e9c67334742c683410b3a361258219f0d3084a5e0bc10fba96cf23a0d'
$exe = Join-Path $dist 'Kerosene-Setup.exe'
# Package the exact output of Build.ps1, which validates the two upstream ZIPs.
# A new version also needs a new ProductCode in product.wxs.
$version = '0.1.5'
$line = @(Get-Content -LiteralPath "$dist\SHA256SUMS.txt" | Where-Object { $_ -cmatch '^[a-f0-9]{64}  Kerosene-Setup\.exe$' })
if ($line.Count -ne 1) { throw 'Build the desktop wizard and its checksum manifest first.' }
$exeHash = $line[0].Substring(0,64)

function Assert-PackageHash([string]$Path, [string]$Expected) {
    if ((Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash -ne $Expected) {
        throw "Unexpected SHA-256 for $Path. Check the release inputs before packaging."
    }
}
function Get-PackagingTool([string]$Repo, [string]$Tag, [string]$Name, [string]$Digest) {
    $file = Join-Path $cache $Name
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) {
        if (!$FetchTools) { throw "Missing $Name. Run again with -FetchTools to download the pinned tools." }
        & gh release download $Tag --repo $Repo --pattern $Name --dir $cache
        if ($LASTEXITCODE -ne 0) { throw "Could not download $Name." }
    }
    Assert-PackageHash $file $Digest
    return $file
}

Assert-PackageHash $exe $exeHash
Assert-PackageHash $verifier $libraryHash
if ((Get-Item -LiteralPath $exe).VersionInfo.FileVersion -ne "$version.0") { throw 'Wizard version mismatch.' }
if (!(Test-Path -LiteralPath $SevenZip -PathType Leaf)) { throw 'Specify the full path to 7z.exe with -SevenZip.' }
[void][IO.Directory]::CreateDirectory($cache)
$wix = Get-PackagingTool 'wixtoolset/wix3' 'wix3141rtm' 'wix314-binaries.zip' '6ac824e1642d6f7277d0ed7ea09411a508f6116ba6fae0aa5f2c7daa2ff43d31'
$go = Get-PackagingTool 'mh-cbon/go-msi' '1.0.2' 'go-msi-amd64.msi' '95332fb8342644e9c6136a6c4fd6e52ac90c0a4dc8aae07b44ff2955a334404d'

# go-msi owns its build directory. Give each run an isolated path with no prior files.
$stage = Join-Path $dist ('msi-' + [guid]::NewGuid().ToString('N').Substring(0,10))
[void](New-Item -ItemType Directory -Path $stage)
Write-Host "Staging in $stage"
Push-Location -LiteralPath $stage
try {
    $tools = Join-Path $stage 'tools'
    & $SevenZip x $wix "-o$tools\wix\bin" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Cannot extract WiX.' }
    & $SevenZip e $go ApplicationFile0 "-o$tools\go" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Cannot extract go-msi.' }
    Assert-PackageHash "$tools\go\ApplicationFile0" 'af0cf9c110ae6fa626623cc0ca424d84053f3ae23e193255860f7a4ed8589147'
    Rename-Item -LiteralPath "$tools\go\ApplicationFile0" -NewName 'go-msi.exe'
    [void](New-Item -ItemType Directory -Path 'application','templates')
    Copy-Item -LiteralPath $exe -Destination 'application'
    Copy-Item -LiteralPath $verifier -Destination $stage
    Copy-Item -LiteralPath "$dist\BouncyCastle-LICENSE.md" -Destination $stage
    Copy-Item -LiteralPath "$dist\app.ico" -Destination 'app.ico'
    Copy-Item -LiteralPath "$source\wix.json" -Destination 'wix.json'
    Copy-Item -LiteralPath "$source\product.wxs" -Destination 'templates'
    & "$source\Artwork.ps1" -Root $root -Stage $stage
    # WiX DTF's supported Windows Installer embedded UI entry point. The host
    # references the verified WPF assembly directly, like the Start menu does.
    $sdk = Join-Path $tools 'wix\bin\sdk'
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    Copy-Item -LiteralPath "$source\EmbeddedUI.config" -Destination $stage
    Copy-Item -LiteralPath "$sdk\Microsoft.Deployment.WindowsInstaller.dll" -Destination $stage
    # Keep the package identity available even after Windows releases its staging files.
    $identity = 'namespace KeroseneSetup {{ static class PackageIdentity {{ public const string Wizard = "{0}", Library = "{1}"; }} }}' -f $exeHash,$libraryHash
    Set-Content -LiteralPath "$stage\PackageIdentity.cs" -Value $identity -Encoding ASCII
    & $compiler /nologo /target:library /platform:x64 /optimize+ /codepage:65001 /warn:4 /out:Kerosene.MsiUI.dll /reference:Microsoft.Deployment.WindowsInstaller.dll /reference:application\Kerosene-Setup.exe "$source\EmbeddedUI.cs" "$stage\PackageIdentity.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Embedded wizard host compilation failed.' }
    & "$sdk\MakeSfxCA.exe" "$stage\Kerosene.UI.dll" "$sdk\x64\sfxca.dll" "$stage\Kerosene.MsiUI.dll" "$stage\Microsoft.Deployment.WindowsInstaller.dll" "$stage\EmbeddedUI.config" "$stage\application\Kerosene-Setup.exe" "$stage\BouncyCastle.Cryptography.dll"
    if ($LASTEXITCODE -ne 0) { throw 'WiX could not package the embedded UI.' }
    & node "$source\index.cjs" $tools $version
    if ($LASTEXITCODE -ne 0) { throw 'MSI build failed.' }
    $package = Join-Path $stage 'Kerosene-Setup.msi'
    # Windows Installer keeps the database open while any COM child (e.g. a row) is alive.
    # Finish the inspector process before copying the result and retiring the staging directory.
    $shell = if ($PSVersionTable.PSEdition -eq 'Core') { 'pwsh.exe' } else { 'powershell.exe' }
    & (Join-Path $PSHOME $shell) -NoProfile -NonInteractive -File "$source\Verify.ps1" -Package $package -ExpectedHash $exeHash -LibraryHash $libraryHash -Version $version -SevenZip $SevenZip -Artwork $stage
    if ($LASTEXITCODE -ne 0) { throw 'MSI verification failed.' }
    # The database check verified that this is the host we just built. Only test
    # our own local output. Never execute resources in the general MSI inspector.
    $extracted = Join-Path $stage 'checkui'
    & $SevenZip e "$stage\Kerosene.UI.dll" -tCab "-o$extracted" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect the desktop UI dependencies.' }
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $references = @('System.Xaml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework','WPF\UIAutomationTypes','WPF\UIAutomationProvider') | ForEach-Object { "/reference:$framework\$_.dll" }
    & "$framework\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /warn:4 "/out:$extracted\MsiHostTest.exe" "/reference:$extracted\Microsoft.Deployment.WindowsInstaller.dll" @references "$PSScriptRoot\tests\MsiHost.cs"
    if ($LASTEXITCODE -ne 0) {throw 'Cannot compile the MSI UI test.'}
    & "$extracted\MsiHostTest.exe"
    if ($LASTEXITCODE -ne 0) {throw 'Packaged UI test failed.'}
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $package).Hash.ToLowerInvariant()
    Copy-Item -LiteralPath $package -Destination $dist
    Assert-PackageHash "$dist\Kerosene-Setup.msi" $hash
    Set-Content -LiteralPath "$dist\Kerosene-Setup.msi.sha256" -Value "$hash  Kerosene-Setup.msi" -Encoding ASCII
    Write-Host "$hash  $dist\Kerosene-Setup.msi"
} finally {
    Pop-Location
    if (!$KeepStage) {
        $work = Get-Item -LiteralPath $stage
        if ($work.Parent.FullName -ne (Resolve-Path -LiteralPath $dist).Path -or
            $work.Name -notmatch '^msi-[a-f0-9]{10}$' -or $work.LinkType) { throw 'Unexpected staging path.' }
        Remove-Item -LiteralPath $work.FullName -Recurse -Force
    }
}
