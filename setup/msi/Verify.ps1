# Inspect the MSI database and embedded cabinet without registering or launching anything.
param(
    [Parameter(Mandatory)][string]$Package,
    [Parameter(Mandatory)][string]$ExpectedHash,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$LibraryHash,
    [Parameter(Mandatory)][string]$SevenZip,
    [string]$Artwork
)
$ErrorActionPreference = 'Stop'
$packagePath = (Resolve-Path -LiteralPath $Package).Path
$installer = New-Object -ComObject WindowsInstaller.Installer
$db = $installer.OpenDatabase($packagePath, 0)
function Read-MsiColumn([string]$Sql) {
    $view = $db.OpenView($Sql)
    try {
        [void]$view.Execute()
        while ($row = $view.Fetch()) { $row.StringData(1) }
    } finally { [void]$view.Close() }
}
function Confirm-Msi([bool]$Ok, [string]$Name) {
    if (!$Ok) { throw "MSI verification failed: $Name" }
    Write-Host "Verified $Name"
}

$properties = @{}
$view = $db.OpenView('SELECT Property, Value FROM Property')
[void]$view.Execute()
while ($row = $view.Fetch()) { $properties[$row.StringData(1)] = $row.StringData(2) }
[void]$view.Close()
$summary = $db.SummaryInformation(0)
Confirm-Msi ($summary.Property(7) -like 'x64;*' -and $properties.ProductVersion -eq $Version -and
    $properties.ProductName -eq 'Kerosene Setup' -and $properties.Manufacturer -eq 'mokkamokacaffe') 'x64 package and product identity'
Confirm-Msi (!$properties.ALLUSERS -and ($summary.Property(15) -band 8) -eq 8 -and
    (Read-MsiColumn "SELECT Directory_Parent FROM Directory WHERE Directory='INSTALLDIR'") -eq 'LocalAppDataFolder') 'limited per-user installation'
Confirm-Msi ($properties.ProductCode -eq '{59CC4421-CDAC-4813-9CC7-A7B655FA1F49}') '0.1.5 product identity distinct from 0.1.4'
Confirm-Msi ($properties.ARPURLINFOABOUT -ceq 'https://github.com/mokkamokacaffe/Kerosene-Setup') 'standalone project URL'
Confirm-Msi ($properties.ARPHELPLINK -ceq 'https://github.com/mokkamokacaffe/Kerosene-Setup/issues') 'support issues URL'
Confirm-Msi ($properties.UpgradeCode -eq '{80213A2F-95C3-422C-90B5-4A9806F906F4}' -and
    @(Read-MsiColumn 'SELECT UpgradeCode FROM Upgrade').Count -ge 2) 'upgrade and downgrade rules'
Confirm-Msi (@(Read-MsiColumn 'SELECT File FROM File').Count -eq 2 -and
    (Read-MsiColumn "SELECT FileName FROM File WHERE File='VerifierFile'") -match '(^|\|)BouncyCastle\.Cryptography\.dll$' -and
    (Read-MsiColumn "SELECT FileName FROM File WHERE File='WizardFile'") -match '(^|\|)Kerosene-Setup\.exe$' -and
    (Read-MsiColumn 'SELECT Cabinet FROM Media') -eq '#wizard.cab') 'wizard and catalogue verifier'
Confirm-Msi ((Read-MsiColumn 'SELECT Directory_ FROM Shortcut') -eq 'ProgramMenuFolder' -and
    (Read-MsiColumn 'SELECT Component_ FROM Shortcut') -eq (Read-MsiColumn "SELECT Component_ FROM File WHERE File='WizardFile'") -and
    (Read-MsiColumn 'SELECT Target FROM Shortcut') -ceq '[#WizardFile]' -and
    (Read-MsiColumn 'SELECT Name FROM Icon') -eq 'Kerosene.ico') 'Start menu shortcut and icon'
$registry = @(Read-MsiColumn 'SELECT Root FROM Registry')
Confirm-Msi ($registry.Count -eq 1 -and $registry[0] -eq '1') 'only current-user registry entries'
$tables = @(Read-MsiColumn 'SELECT Name FROM _Tables')
foreach ($table in 'Environment','ServiceInstall','ServiceControl','MoveFiles','DuplicateFile') {
    if ($tables -contains $table) {
        Confirm-Msi (@(Read-MsiColumn ("SELECT * FROM " + $table)).Count -eq 0) "no $table entries"
    }
}
$actions = @(Read-MsiColumn 'SELECT Action FROM CustomAction')
Confirm-Msi (!($actions | Where-Object { $_ -notin 'WixUIPrintEula','WixUIValidatePath' })) "only WiX UI actions ($actions)"
$view = $db.OpenView('SELECT FileName, Attributes, Data FROM MsiEmbeddedUI')
[void]$view.Execute()
$resources = @{}
while ($row = $view.Fetch()) {
    $name = $row.StringData(1)
    $resources[$name] = $row.StringData(2)
    $content = [Text.Encoding]::GetEncoding(28591).GetBytes($row.ReadStream(3, $row.DataSize(3), 1))
    $stream = [IO.MemoryStream]::new($content)
    try { $digest = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash } finally { $stream.Dispose() }
    if ($Artwork -and $name -eq 'Kerosene.UI.dll') {
        Confirm-Msi ($digest -eq (Get-FileHash -LiteralPath (Join-Path $Artwork $name)).Hash) 'WiX UI host'
    }
}
[void]$view.Close()
Confirm-Msi ($resources.Count -eq 1 -and $resources['Kerosene.UI.dll'] -eq '1') 'one embedded UI, full UI only'
$hostBytes = $content
$filter = [int](Read-MsiColumn 'SELECT MessageFilter FROM MsiEmbeddedUI')
Confirm-Msi (($filter -band 0x08000003) -eq 0x08000003) 'Windows Installer reports final results and errors to the wizard'
$dialogs = @(Read-MsiColumn 'SELECT Dialog FROM Dialog')
Confirm-Msi ($dialogs -contains 'WelcomeEulaDlg' -and $dialogs -contains 'ExitDialog' -and
    $dialogs -contains 'MaintenanceTypeDlg' -and $properties.WIXUI_EXITDIALOGOPTIONALTEXT -like '*Start menu*') 'welcome, maintenance and finish dialogs'
$rtf = Read-MsiColumn "SELECT Text FROM Control WHERE Dialog_='WelcomeEulaDlg' AND Control='LicenseText'"
Confirm-Msi ($rtf -like '*Kerosene Setup for Windows*' -and $rtf -like '*ACDevkit*' -and
    $rtf -like '*Ethan Aldrich*' -and $rtf -like '*Third-party material*' -and $rtf -like '*Bouncy Castle*' -and
    $rtf -like '*Microsoft Reciprocal License*') 'licence text and third-party notices'

if ($Artwork) {
    foreach ($bitmap in @(@('WixUI_Bmp_Dialog','welcome.bmp'), @('WixUI_Bmp_Banner','banner.bmp'))) {
        $view = $db.OpenView("SELECT Data FROM Binary WHERE Name='$($bitmap[0])'")
        [void]$view.Execute()
        $row = $view.Fetch()
        # msiReadStreamBytes returns one character per byte via COM.
        $data = [Text.Encoding]::GetEncoding(28591).GetBytes($row.ReadStream(1, $row.DataSize(1), 1))
        [void]$view.Close()
        $expected = [IO.File]::ReadAllBytes((Join-Path $Artwork $bitmap[1]))
        Confirm-Msi ([Linq.Enumerable]::SequenceEqual($expected, $data)) "embedded $($bitmap[1])"
    }
}
$extracted = Join-Path (Split-Path -Parent $packagePath) ('verify-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $extracted)
try {
    [IO.File]::WriteAllBytes("$extracted\Kerosene.UI.dll", $hostBytes)
    & $SevenZip e "$extracted\Kerosene.UI.dll" -tCab Kerosene-Setup.exe BouncyCastle.Cryptography.dll "-o$extracted" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Cannot read the WiX desktop resource.' }
    Confirm-Msi ((Get-FileHash -LiteralPath "$extracted\Kerosene-Setup.exe").Hash -eq $ExpectedHash) 'same wizard inside Windows Installer and standalone'
    Confirm-Msi ((Get-FileHash -LiteralPath "$extracted\BouncyCastle.Cryptography.dll").Hash -eq $LibraryHash) 'embedded Workshop verifier'
    & $SevenZip e $packagePath WizardFile VerifierFile "-o$extracted" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the embedded cabinet.' }
    Confirm-Msi ((Get-FileHash -LiteralPath "$extracted\VerifierFile").Hash -eq $LibraryHash) 'installed Workshop verifier'
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath "$extracted\WizardFile").Hash
    Confirm-Msi ($actual -eq $ExpectedHash) "wizard SHA-256 $actual"
} finally {
    foreach ($file in 'WizardFile','VerifierFile','BouncyCastle.Cryptography.dll','Kerosene.UI.dll','Kerosene-Setup.exe') {
        if (Test-Path -LiteralPath "$extracted\$file") { Remove-Item -LiteralPath "$extracted\$file" }
    }
    [IO.Directory]::Delete($extracted, $false)
    [void][Runtime.InteropServices.Marshal]::ReleaseComObject($db)
}
