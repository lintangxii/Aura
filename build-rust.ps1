# Build the default Windows renderer alongside the normal Aura executable.
[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if ([IntPtr]::Size -ne 8) { throw 'Run in 64-bit PowerShell.' }
    $target = if ($env:CARGO_TARGET_DIR) { $env:CARGO_TARGET_DIR } else { Join-Path $PSScriptRoot 'build\rust' }
    $arguments = @('--manifest-path','native\Cargo.toml','--target-dir',$target,'--release','--locked')
    $hostTriple = (rustc -vV | Select-String '^host: ').Line
    if ($hostTriple -notmatch '^host: x86_64-pc-windows-(msvc|gnu)$') { throw 'Use a Windows x64 Rust toolchain.' }
    cargo build @arguments
    if ($LASTEXITCODE) { throw 'Rust build failed.' }
    Copy-Item -LiteralPath "$target\release\aura_video.dll" -Destination . -Force
    .\build.cmd --host-only
    if ($LASTEXITCODE) { throw 'Aura build failed.' }
    if ($Test) {
        cargo test @arguments
        if ($LASTEXITCODE) { throw 'Rust tests failed.' }
        $oldTemp=$env:TEMP
        $oldTmp=$env:TMP
        try {
            $env:TEMP=Join-Path $oldTemp ('AuraNative-'+[guid]::NewGuid())
            New-Item -Type Directory $env:TEMP | Out-Null
            $env:TMP=$env:TEMP
            $p=Start-Process .\Aura.exe -ArgumentList '--check --startup --native-test --editor-test' -WindowStyle Hidden -PassThru
            if (!$p.WaitForExit(90000)) { Stop-Process -InputObject $p;throw 'Native test timed out.' }
            $log="$env:TEMP\AuraTestView\native.log"
            if ($p.ExitCode -or !(Test-Path $log) -or !(Select-String -Quiet '^PASS native widgets' $log)) {
                Get-Content "$env:TEMP\AuraTestView\error.txt" -ErrorAction SilentlyContinue
                throw "Native test failed. Logs in $env:TEMP\AuraTestView"
            }
            Get-Content $log
        } finally {
            $env:TEMP=$oldTemp
            $env:TMP=$oldTmp
        }
    }
} finally {
    Pop-Location
}
