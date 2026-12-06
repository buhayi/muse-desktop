$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot '..\src\MuseDesktop\bin\Release\muse-desktop.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw 'Build the x64 Release executable before running this test.' }
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $exe).Path)
$storeType = $assembly.GetType('MuseDesktop.AccountStore', $true)
$profileType = $assembly.GetType('MuseDesktop.AccountProfile', $true)
$instance = [Reflection.BindingFlags]'Instance, NonPublic'
$root = [IO.Path]::GetFullPath([IO.Path]::Combine($PSScriptRoot, ("..\.cache\account-test-" + [guid]::NewGuid().ToString('N'))))
$constructor = $storeType.GetConstructors($instance)[0]
$store = $constructor.Invoke([object[]]@($root))
$list = $storeType.GetMethod('List', $instance)
$load = $storeType.GetMethod('LoadActive', $instance)
$add = $storeType.GetMethod('Add', $instance)
$save = $storeType.GetMethod('SaveActive', $instance)
$name = $profileType.GetProperty('Name', $instance)
$id = $profileType.GetProperty('Id', $instance)
$webName = $profileType.GetProperty('WebViewProfileName', $instance)

$original = $load.Invoke($store, @())
if ($id.GetValue($original) -ne 'default' -or $null -ne $webName.GetValue($original) -or $list.Invoke($store, @()).Count -ne 1) {
    throw 'A fresh store should keep the original WebView2 profile as its only account.'
}
if (Test-Path -LiteralPath $root) { throw 'Reading the default account unexpectedly wrote to disk.' }

$first = $add.Invoke($store, [object[]]@('  Work & uni  '))
$second = $add.Invoke($store, [object[]]@('Personal'))
$firstWeb = $webName.GetValue($first)
$secondWeb = $webName.GetValue($second)
if ($name.GetValue($first) -ne 'Work & uni' -or $firstWeb -notmatch '^muse-[a-f0-9]{32}$' -or $secondWeb -notmatch '^muse-[a-f0-9]{32}$' -or $firstWeb -eq $secondWeb) {
    throw 'Adding accounts must trim their aliases and allocate distinct named WebView2 profiles.'
}
if ($id.GetValue($load.Invoke($store, @())) -ne 'default') { throw 'Adding an account unexpectedly changed the startup selection.' }

foreach ($invalid in @('', '  ', 'WORK & UNI', ('x' * 33), "bad`nname")) {
    try {
        [void]$add.Invoke($store, [object[]]@($invalid))
        throw "Invalid name was accepted: '$invalid'."
    }
    catch [System.Management.Automation.MethodInvocationException] {
        if ($_.Exception.InnerException -isnot [ArgumentException]) { throw }
    }
}

foreach ($account in @($first, $second, $original, $first)) {
    [void]$save.Invoke($store, [object[]]@($account))
    $reopened = $constructor.Invoke([object[]]@($root))
    if ($id.GetValue($load.Invoke($reopened, @())) -ne $id.GetValue($account) -or $list.Invoke($reopened, @()).Count -ne 3) {
        throw 'The last selected account or the account list did not survive reopening the store.'
    }
}

$selection = Join-Path $root 'MuseAccounts\active.txt'
[IO.File]::WriteAllText($selection, '..\unexpected')
if ($id.GetValue($load.Invoke($store, @())) -ne 'default') { throw 'An invalid profile ID must fall back to the original account.' }
if ((Get-ChildItem -LiteralPath (Split-Path -Parent $selection) -Filter '*.tmp').Count -ne 0) { throw 'Unexpected temporary files left behind.' }
Write-Output 'Passed account list, legacy profile, distinct profile names, alias validation, and active account persistence checks.'
