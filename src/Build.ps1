[CmdletBinding()]
param(
    [string]$Destination=(Join-Path $PSScriptRoot '..\dist'),
    [string]$BuildDir=(Join-Path ([IO.Path]::GetTempPath()) ('CspBuild-'+[guid]::NewGuid().ToString('N').Substring(0,8))),
    [string]$TestEnglish,
    [string]$Test512,
    [string]$Test515,
    [string]$Test521,
    [switch]$Pack
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$csc=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc -PathType Leaf)){throw 'Нужен компилятор .NET Framework x64.'}
function Invoke-CspCompiler([string[]]$Params){
    & $csc /nologo /codepage:65001 /platform:x64 /optimize+ /warn:4 /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll @Params
    if($LASTEXITCODE -ne 0){throw 'Ошибка компиляции.'}
}
$stage=[IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($BuildDir)).FullName
$out=[IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)).FullName
if($TestEnglish){$TestEnglish=(Resolve-Path -LiteralPath $TestEnglish).Path}
if($Test512){
    if(!$TestEnglish){throw 'Для полного теста укажите также TestEnglish.'}
    $Test512=(Resolve-Path -LiteralPath $Test512).Path
}
if($Test515){
    if(!$Test512){throw 'Для полного теста укажите также Test512.'}
    $Test515=(Resolve-Path -LiteralPath $Test515).Path
}
if($Test521){
    if(!$Test515){throw 'Для полного теста укажите также Test515.'}
    $Test521=(Resolve-Path -LiteralPath $Test521).Path
}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
Push-Location -LiteralPath $PSScriptRoot
try{
    $plain=Join-Path $PSScriptRoot 'profile.tsv'
    $hash=(Get-FileHash -LiteralPath $plain -Algorithm SHA256).Hash.ToLowerInvariant()
    $stamp=Join-Path $stage 'Stamp.cs'
    $payload=Join-Path $stage 'payload.gz'
    [IO.File]::WriteAllText($stamp,('namespace CspRussian { internal static class Stamp { internal const string Hash="'+$hash+'"; } }'),[Text.Encoding]::ASCII)
    $stream=[IO.File]::Create($payload)
    try{
        $gz=[IO.Compression.GZipStream]::new($stream,[IO.Compression.CompressionLevel]::Optimal)
        try{$b=[IO.File]::ReadAllBytes($plain);$gz.Write($b,0,$b.Length)}finally{$gz.Dispose()}
    }finally{$stream.Dispose()}
    $art=Join-Path $stage 'DrawIcon.exe'
    $icon=Join-Path $stage 'CspRussian.ico'
    Invoke-CspCompiler @('/target:exe','/define:ART','/resource:KaVer.png,CSP.KaVer',"/out:$art",'Mark.cs')
    & $art $icon
    if($LASTEXITCODE -ne 0){throw 'Ошибка создания значка.'}
    $name='CSP-Russian-Setup.exe'
    $exe=Join-Path $stage $name
    $common=@("/resource:$payload,CSP.RU","/win32icon:$icon",'/win32manifest:setup.manifest','/resource:KaVer.png,CSP.KaVer','Profile.cs','Context.cs','Layout.cs','Discovery.cs','Detect.cs','Store.cs','Mark.cs','Author.cs','Wizard.cs',$stamp)
    Invoke-CspCompiler (@('/target:winexe',"/out:$exe")+$common)
    if($TestEnglish){
        $test=Join-Path $stage 'Tests.exe'
        $check=Join-Path $stage 'Inspect.exe'
        $fixtures=[IO.Directory]::CreateDirectory((Join-Path $stage 'mock')).FullName
        $mock=Join-Path $fixtures 'CLIPStudioPaint.exe'
        Invoke-CspCompiler @('/target:exe',"/out:$mock",'tests\Mock.cs')
        $newDir=[IO.Directory]::CreateDirectory((Join-Path $stage 'mock51')).FullName
        $mock51=Join-Path $newDir 'CLIPStudioPaint.exe'
        Invoke-CspCompiler @('/target:exe','/define:V51',"/out:$mock51",'tests\Mock.cs')
        Invoke-CspCompiler (@('/target:exe','/define:TEST','/main:CspRussian.Tests',"/out:$test",'tests\Tests.cs','tests\Compatibility.cs')+$common)
        Invoke-CspCompiler @('/target:exe','/win32manifest:setup.manifest',"/out:$check",'tests\Inspect.cs')
        $versions=foreach($v in 'PATCH','V52','V60'){
            $dir=[IO.Directory]::CreateDirectory((Join-Path $stage $v)).FullName
            $fixture=Join-Path $dir 'CLIPStudioPaint.exe'
            Invoke-CspCompiler @('/target:exe',"/define:$v","/out:$fixture",'tests\Mock.cs')
            $fixture
        }
        if($Test512){
            $dir512=[IO.Directory]::CreateDirectory((Join-Path $stage 'mock512')).FullName
            $mock512=Join-Path $dir512 'CLIPStudioPaint.exe'
            Invoke-CspCompiler @('/target:exe','/define:V512',"/out:$mock512",'tests\Mock.cs')
            $versions+=@($mock512,$Test512)
        }
        if($Test515){
            $dir515=[IO.Directory]::CreateDirectory((Join-Path $stage 'mock515')).FullName
            $mock515=Join-Path $dir515 'CLIPStudioPaint.exe'
            Invoke-CspCompiler @('/target:exe','/define:V515',"/out:$mock515",'tests\Mock.cs')
            $synthdir=[IO.Directory]::CreateDirectory((Join-Path $stage 'synthetic')).FullName
            $synth=Join-Path $synthdir 'CLIPStudioPaint.exe'
            Invoke-CspCompiler @('/target:exe','/define:SYNTHETIC',"/out:$synth",'tests\Mock.cs')
            $versions+=@($mock515,$Test515,$synth)
        }
        if($Test521){
            $dir521=[IO.Directory]::CreateDirectory((Join-Path $stage 'mock521')).FullName
            $mock521=Join-Path $dir521 'CLIPStudioPaint.exe'
            Invoke-CspCompiler @('/target:exe','/define:V521',"/out:$mock521",'tests\Mock.cs')
            $versions+=@($mock521,$Test521)
        }
        & $test $TestEnglish $stage $mock $mock51 @versions
        if($LASTEXITCODE -ne 0){throw 'Ошибка проверки установки на копиях.'}
        if($Test515){
            $cross=Join-Path $stage 'Cross.exe'
            Invoke-CspCompiler @('/target:exe',"/out:$cross","/resource:$payload,CSP.RU",'Profile.cs','Context.cs','tests\Cross.cs',$stamp)
            $corpora=@($TestEnglish,$Test512,$Test515)
            if($Test521){$corpora+=$Test521}
            & $cross @corpora
            if($LASTEXITCODE -ne 0){throw 'Найдены расхождения при проверке переноса перевода.'}
        }
        & $check $exe $stage
        if($LASTEXITCODE -ne 0){throw 'Ошибка проверки готового EXE.'}
    }
    $export=Join-Path $out $name
    if($exe -ne $export){[IO.File]::Copy($exe,$export,$true)}
    if($Pack){
        $texts=@('1 Установка.txt','2 Удаление.txt','3 О версии.txt','4 Совместимость и ограничения.txt','5 Правовая информация.txt')
        $zipName='CSP-Russian-1.2.zip'
        $destZip=Join-Path $out $zipName
        $fresh=Join-Path $stage ('package-'+[guid]::NewGuid().ToString('N').Substring(0,8)+'.zip')
        $digest=(Get-FileHash -LiteralPath $export -Algorithm SHA256).Hash.ToLowerInvariant()
        $sum=Join-Path $stage 'SHA256.txt'
        [IO.File]::WriteAllText($sum,($digest+'  '+$name+[Environment]::NewLine),[Text.Encoding]::ASCII)
        $zip=[IO.Compression.ZipFile]::Open($fresh,[IO.Compression.ZipArchiveMode]::Create,[Text.Encoding]::UTF8)
        try{
            foreach($file in @($export,$sum)+@($texts | ForEach-Object {Join-Path $PSScriptRoot "docs\$_"})){
                $leaf=[IO.Path]::GetFileName($file)
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file,$leaf,[IO.Compression.CompressionLevel]::Optimal)
            }
        }finally{$zip.Dispose()}
        $zip=[IO.Compression.ZipFile]::OpenRead($fresh)
        try{
            if($zip.Entries.Count -ne ($texts.Count+2)){throw 'Состав ZIP не прошёл проверку.'}
            foreach($item in $zip.Entries){
                if($item.Length -lt 1 -or $item.FullName -notin ($texts+@($name,'SHA256.txt'))){throw 'Неожиданное содержимое ZIP.'}
                $source=if($item.FullName -eq $name){$export}elseif($item.FullName -eq 'SHA256.txt'){$sum}else{Join-Path $PSScriptRoot ('docs\'+$item.FullName)}
                $stream=$item.Open()
                try{$got=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash}finally{$stream.Dispose()}
                if($got -ne (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash){throw 'Несовпадение содержимого архива.'}
            }
        }finally{$zip.Dispose()}
        [IO.File]::Copy($fresh,$destZip,$true)
        $zipHash=(Get-FileHash -LiteralPath $destZip -Algorithm SHA256).Hash.ToLowerInvariant()
        $sums=Join-Path $out 'SHA256SUMS.txt'
        [IO.File]::WriteAllLines($sums,[string[]]@(($digest+'  '+$name),($zipHash+'  '+$zipName)),[Text.Encoding]::ASCII)
        Write-Output $sums
        Write-Output $destZip
    }
    Write-Output $export
}finally{Pop-Location}