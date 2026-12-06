[CmdletBinding()]
param([switch]$Package)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'src\MuseDesktop'
$cache = (New-Item -ItemType Directory -Force -Path (Join-Path $root '.cache\packages')).FullName
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$csc = if (Test-Path -LiteralPath $vswhere) {
    & $vswhere -all -products '*' -find 'MSBuild\Current\Bin\Roslyn\csc.exe' | Select-Object -First 1
}
if (-not $csc) { throw 'Visual Studio 2022 or Visual Studio Build Tools with the C# compiler is required.' }

function Get-OfficialPackage($id, $version, $expectedHash, $marker) {
    $name = "$id.$version"
    $package = Join-Path $cache "$name.nupkg"
    if (-not (Test-Path -LiteralPath $package)) {
        $partial = "$package.download"
        Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/$id/$version/$name.nupkg" -OutFile $partial -TimeoutSec 90
        if ((Get-FileHash -LiteralPath $partial).Hash -ne $expectedHash) { throw "Checksum mismatch for $name." }
        Move-Item -LiteralPath $partial -Destination $package -Force
    }
    if ((Get-FileHash -LiteralPath $package).Hash -ne $expectedHash) { throw "Checksum mismatch for $package." }
    $extracted = Join-Path $cache $name
    if (-not (Test-Path -LiteralPath (Join-Path $extracted $marker))) {
        $null = New-Item -ItemType Directory -Path $extracted -Force
        [IO.Compression.ZipFile]::ExtractToDirectory($package, $extracted)
        $null = New-Item -ItemType File -Path (Join-Path $extracted $marker) -Force
    }
    return $extracted
}

$webView = Get-OfficialPackage 'microsoft.web.webview2' '1.0.4129.50' 'D3934F482D484B89FB4825DF720C710664E1143A1E90F7B3A60794EF33F473D2' '.extracted'
$framework = Get-OfficialPackage 'microsoft.netframework.referenceassemblies.net48' '1.0.3' '8A7E348538E7EB91351696911689F49E3D4F63F8BAB517432BBE159B8B1104A2' '.extracted'
$refs = Join-Path $framework 'build\.NETFramework\v4.8'
$webCore = Join-Path $webView 'lib\net462\Microsoft.Web.WebView2.Core.dll'
$webForms = Join-Path $webView 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'
$loader = Join-Path $webView 'runtimes\win-x64\native\WebView2Loader.dll'
$output = (New-Item -ItemType Directory -Force -Path (Join-Path $source 'bin\Release')).FullName
$exe = Join-Path $output 'muse-desktop.exe'
$references = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll') | ForEach-Object { "/reference:$refs\$_" }
$inputs = @('Program.cs', 'MainForm.cs', 'NavigationPolicy.cs', 'AccountStore.cs', 'AccountSwitcher.cs', 'AccountPopover.cs') | ForEach-Object { Join-Path $source $_ }
& $csc /nologo /noconfig /nostdlib+ /target:winexe /platform:x64 /optimize+ /deterministic+ /utf8output /codepage:65001 "/out:$exe" "/win32manifest:$source\app.manifest" "/win32icon:$source\MuseDesktop.ico" $references "/reference:$webCore" "/reference:$webForms" $inputs
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE." }

$license = Join-Path $output 'Microsoft.Web.WebView2-LICENSE.txt'
$notice = Join-Path $output 'Microsoft.Web.WebView2-NOTICE.txt'
$config = "$exe.config"
$readme = Join-Path $output 'README.md'
Copy-Item -LiteralPath $webCore, $webForms, $loader -Destination $output -Force
Copy-Item -LiteralPath (Join-Path $webView 'LICENSE.txt') -Destination $license -Force
Copy-Item -LiteralPath (Join-Path $webView 'NOTICE.txt') -Destination $notice -Force
Copy-Item -LiteralPath (Join-Path $source 'App.config') -Destination $config -Force
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $readme -Force
$projectLicense = Join-Path $output 'LICENSE'
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $projectLicense -Force
if ($Package) {
    $dist = (New-Item -ItemType Directory -Force -Path (Join-Path $root 'dist')).FullName
    $zip = Join-Path $dist 'muse-desktop-win-x64.zip'
    $dependencies = @($webCore, $webForms, $loader) | ForEach-Object { Join-Path $output (Split-Path -Leaf $_) }
    Compress-Archive -LiteralPath (@($exe, $config, $license, $notice, $readme, $projectLicense) + $dependencies) -DestinationPath $zip -Force
    Write-Output "Package: $zip"
}
Write-Output "Executable: $exe"
