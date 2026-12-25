# Run from a clean checkout with PowerShell 7, Node.js, x64 Rust and WebView2.
[CmdletBinding()]
param([string]$Compiler, [switch]$TestInstall)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
Push-Location $root
$oldTemp=$env:TEMP
$oldTmp=$env:TMP
try {
    $version=[regex]::Match((Get-Content Updates.cs -Raw),'Release=new Version\("(\d+\.\d+\.\d+)"\)').Groups[1].Value
    if(!$version -or !(Select-String -Quiet -SimpleMatch "Version $version" ui/app.js)){throw 'Release versions disagree'}
    git diff --exit-code --quiet
    if($LASTEXITCODE){throw 'Stage or commit all tracked changes first'}
    $tree=git write-tree
    if($LASTEXITCODE){throw 'Could not read Git index'}
    $work=Join-Path $oldTemp ('Aura-release-'+[guid]::NewGuid())
    New-Item -Type Directory -Path $work | Out-Null
    if(!$Compiler){
        $package=Join-Path $work 'inno.zip'
        Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg' -OutFile $package
        if((Get-FileHash $package).Hash -ne 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4'){throw 'Compiler package digest mismatch'}
        Expand-Archive $package "$work\inno"
        $Compiler="$work\inno\tools\ISCC.exe"
    }
    $Compiler=(Resolve-Path $Compiler).Path
    if((Get-AuthenticodeSignature $Compiler).Status -ne 'Valid'){throw 'Invalid compiler signature'}
    $zip="$work\Aura-$version-Windows.zip"
    $setup="$work\Aura-$version-Setup.exe"
    $payload="$work\payload\Aura"
    .\build-rust.ps1
    if($LASTEXITCODE){throw 'Build failed'}
    git archive --format=zip --prefix=Aura/ --add-file=Aura.exe --add-file=aura_video.dll -o $zip $tree
    if($LASTEXITCODE){throw 'Archive failed'}
    Expand-Archive $zip "$work\payload"
    foreach($required in 'Aura.exe','aura_video.dll','Aura.exe.config','ui\app.js','ui\engine.js','ui\video.js','WebView2Loader.dll'){
        if($required -match '\.(exe|dll)$'){
            if((Get-FileHash "$payload\$required").Hash -ne (Get-FileHash $required).Hash){throw "Package mismatch $required"}
        }elseif(((Get-Content "$payload\$required" -Raw) -replace "\r","") -cne ((Get-Content $required -Raw) -replace "\r","")){
            throw "Package mismatch $required"
        }
    }
    if(!(Select-String -Quiet -SimpleMatch 'DontEnableSystemDefaultTlsVersions=false' "$payload\Aura.exe.config")){throw 'Missing TLS settings'}
    & $Compiler /Q "/DReleaseVersion=$version" "/DPayload=$payload" "/DOutput=$work" "$PSScriptRoot\Aura.iss"
    if($LASTEXITCODE -or !(Test-Path $setup)){throw 'Installer failed'}
    $testTemp=Join-Path $oldTemp ('AuraQA-'+[guid]::NewGuid())
    New-Item -Type Directory -Path $testTemp | Out-Null
    $env:TEMP=$testTemp
    $env:TMP=$testTemp
    function Invoke-ReleaseCheck($exe,$options){
        $started=[DateTime]::UtcNow
        $process=Start-Process -FilePath $exe -ArgumentList $options -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden -PassThru
        if(!$process.WaitForExit(180000)){Stop-Process -InputObject $process;throw "Timeout $options"}
        if($process.ExitCode){
            Get-Content "$testTemp\AuraTestView\error.txt" -ErrorAction SilentlyContinue
            throw "Exit $($process.ExitCode) from $exe $options"
        }
        if($options.StartsWith('--check')){
            $proof=Get-Item "$testTemp\AuraTestView\startup.txt"
            if($proof.LastWriteTimeUtc -lt $started -or !(Select-String -Quiet 'registration, move, update' $proof.FullName)){throw 'Startup check did not complete'}
        }
        "PASS $options"
    }
    foreach($file in (Get-ChildItem "$payload\ui" -Filter *.js)){
        node --check $file.FullName
        if($LASTEXITCODE){throw "Syntax error $file"}
    }
    node "$payload\workshop\test.mjs"
    if($LASTEXITCODE){throw 'Workshop failed'}
    foreach($mode in '--check','--check --startup','--check --startup --native-test --editor-test','--check --startup --legacy --fallback-test','--test --gaming-test'){
        Invoke-ReleaseCheck "$payload\Aura.exe" $mode
        if($mode.StartsWith('--check')){Get-Content "$testTemp\AuraTestView\startup.txt"}
        else{Get-Content "$testTemp\AuraTestView\pass.txt","$testTemp\AuraTestView\performance.txt"}
    }
    if($TestInstall){
        $uninstall='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\lintangxii.Aura_is1'
        if(Test-Path $uninstall){throw 'Use a clean Windows account to test installation. Aura is already installed.'}
        $installed=Join-Path $oldTemp ('Aura installer test '+[guid]::NewGuid())
        $silent='/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
        Invoke-ReleaseCheck $setup ($silent+' /NOICONS /DIR="'+$installed+'"')
        if(!(Test-Path "$installed\unins000.exe") -or !(Test-Path $uninstall)){throw 'Installer registration missing'}
        try{
            foreach($file in (Get-ChildItem $payload -File -Recurse)){
                $relative=$file.FullName.Substring($payload.Length+1)
                if((Get-FileHash $file.FullName).Hash -ne (Get-FileHash "$installed\$relative").Hash){throw "Install mismatch $relative"}
            }
            Invoke-ReleaseCheck "$installed\Aura.exe" '--check --startup'
        }finally{
            Invoke-ReleaseCheck "$installed\unins000.exe" $silent
        }
        if((Test-Path "$installed\Aura.exe") -or (Test-Path $uninstall)){throw 'Uninstall incomplete'}
        'PASS installer, file parity, startup and uninstall'
    }
    Get-FileHash $zip,$setup | ForEach-Object {$_.Hash.ToLowerInvariant()+'  '+(Split-Path $_.Path -Leaf)} | Set-Content "$work\SHA256SUMS.txt" -Encoding ascii
    Get-Content "$work\SHA256SUMS.txt"
    "Verified output $work"
} finally {
    $env:TEMP=$oldTemp
    $env:TMP=$oldTmp
    Pop-Location
}
