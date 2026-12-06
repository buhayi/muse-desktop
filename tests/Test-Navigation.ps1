$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot '..\src\MuseDesktop\bin\Release\muse-desktop.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw 'Build the x64 Release executable before running this test.' }
$assembly = [System.Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $exe).Path)
$type = $assembly.GetType('MuseDesktop.NavigationPolicy', $true)
$route = $type.GetMethod('Route', [System.Reflection.BindingFlags]'Static, NonPublic')

$cases = @(
    @{ Url = 'https://www.facebook.com/dialog/oauth?state=test'; User = $false; Redirect = $true; Expected = 'App' },
    @{ Url = 'https://www.facebook.com/'; User = $false; Redirect = $true; Expected = 'Block' },
    @{ Url = 'https://www.instagram.com/aymh/redirect-cycle/'; User = $false; Redirect = $true; Expected = 'App' },
    @{ Url = 'https://agent.meta.ai/oidc/start'; User = $false; Redirect = $true; Expected = 'App' },
    @{ Url = 'https://agent.meta.ai/oidc-extras/start'; User = $false; Redirect = $true; Expected = 'Block' },
    @{ Url = 'https://accounts.google.com/o/oauth2/v2/auth'; User = $false; Redirect = $true; Expected = 'App' },
    @{ Url = 'https://accounts.google.com:8080/'; User = $false; Redirect = $true; Expected = 'Block' },
    @{ Url = 'https://appleid.apple.com/auth/authorize'; User = $false; Redirect = $true; Expected = 'App' },
    @{ Url = 'http://appleid.apple.com/auth/authorize'; User = $false; Redirect = $true; Expected = 'Block' },
    @{ Url = 'https://muse.ai/'; User = $false; Redirect = $false; Expected = 'App' },
    @{ Url = 'https://www.muse.ai/'; User = $false; Redirect = $true; Expected = 'App' },
    @{ Url = 'https://AUTH.MUSE.AI/authorize?state=test'; User = $false; Redirect = $true; Expected = 'App' },
    @{ Url = 'https://auth.muse.ai.evil.example/'; User = $false; Redirect = $true; Expected = 'Block' },
    @{ Url = 'https://unlisted.muse.ai/'; User = $false; Redirect = $true; Expected = 'Block' },
    @{ Url = 'https://www.facebook.com/aymh/redirect-cycle/?state=test'; User = $false; Redirect = $true; Expected = 'App' },
    @{ Url = 'https://www.facebook.com/aymh/redirect-cycle/extra'; User = $false; Redirect = $true; Expected = 'Block' },
    @{ Url = 'https://www.facebook.com/privacy/policies/cookies/'; User = $true; Redirect = $false; Expected = 'Browser' },
    @{ Url = 'https://MUSE.AI:443/blog'; User = $true; Redirect = $true; Expected = 'App' },
    @{ Url = 'https://muse.ai/chat?next=https://other.example/'; User = $false; Redirect = $false; Expected = 'App' },
    @{ Url = 'https://www.meta.com/help/'; User = $true; Redirect = $false; Expected = 'Browser' },
    @{ Url = 'https://www.meta.com/help/'; User = $false; Redirect = $false; Expected = 'Block' },
    @{ Url = 'https://www.meta.com/help/'; User = $true; Redirect = $true; Expected = 'Block' },
    @{ Url = 'https://muse.ai.other.example/'; User = $true; Redirect = $false; Expected = 'Browser' },
    @{ Url = 'https://other.example@muse.ai/'; User = $true; Redirect = $false; Expected = 'Block' },
    @{ Url = 'https://muse.ai@other.example/'; User = $true; Redirect = $false; Expected = 'Block' },
    @{ Url = 'https://muse.ai:444/'; User = $false; Redirect = $false; Expected = 'Block' },
    @{ Url = 'http://muse.ai/'; User = $false; Redirect = $false; Expected = 'Block' },
    @{ Url = 'file:///C:/Windows/'; User = $true; Redirect = $false; Expected = 'Block' },
    @{ Url = 'mailto:muse@example.com'; User = $true; Redirect = $false; Expected = 'Block' },
    @{ Url = 'data:text/html,Example'; User = $true; Redirect = $false; Expected = 'Block' },
    @{ Url = '/relative'; User = $true; Redirect = $false; Expected = 'Block' }
)
foreach ($case in $cases) {
    $actual = [string]$route.Invoke($null, [object[]]@($case.Url, [bool]$case.User, [bool]$case.Redirect))
    if ($actual -ne $case.Expected) {
        throw "Unexpected route for $($case.Url) (user=$($case.User), redirect=$($case.Redirect)): $actual; expected $($case.Expected)."
    }
}
$fallback = $type.GetMethod('BrowserFallback', [System.Reflection.BindingFlags]'Static, NonPublic')
$fallbackCases = @{
    'https://auth.muse.ai/authorize?state=test' = 'https://muse.ai/'
    'https://www.facebook.com/aymh/redirect-cycle/?state=test' = 'https://muse.ai/'
    'https://muse.ai/blog' = 'https://muse.ai/blog'
    'https://outside.example/' = 'https://muse.ai/'
}
foreach ($url in $fallbackCases.Keys) {
    if ($fallback.Invoke($null, [object[]]@($url)) -ne $fallbackCases[$url]) {
        throw "Unexpected browser fallback for $url."
    }
}
$allowPopup = $type.GetMethod('AllowAppPopup', [System.Reflection.BindingFlags]'Static, NonPublic')
$popupCases = @(
    @{ Opener = 'https://muse.ai/'; Url = 'about:blank'; User = $true; Expected = $true },
    @{ Opener = 'https://muse.ai/'; Url = 'about:blank'; User = $false; Expected = $false },
    @{ Opener = 'https://muse.ai/'; Url = 'https://muse.ai/blog'; User = $true; Expected = $true },
    @{ Opener = 'https://muse.ai/'; Url = 'https://muse.ai/blog'; User = $false; Expected = $false },
    @{ Opener = 'https://auth.muse.ai/'; Url = 'https://agent.meta.ai/oidc/start'; User = $false; Expected = $true },
    @{ Opener = 'https://other.example/'; Url = 'https://agent.meta.ai/oidc/start'; User = $false; Expected = $false },
    @{ Opener = 'https://auth.muse.ai/'; Url = 'https://other.example/'; User = $true; Expected = $false },
    @{ Opener = 'https://muse.ai/'; Url = 'javascript:alert(1)'; User = $true; Expected = $false }
)
foreach ($case in $popupCases) {
    if ($allowPopup.Invoke($null, [object[]]@($case.Opener, $case.Url, [bool]$case.User)) -ne $case.Expected) {
        throw "Unexpected popup policy for $($case.Opener) -> $($case.Url) (user=$($case.User))."
    }
}
Write-Output "Passed $($cases.Length + $fallbackCases.Count + $popupCases.Length) navigation and popup policy checks."
