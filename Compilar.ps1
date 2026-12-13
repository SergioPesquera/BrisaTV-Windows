# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 5.1
param([string]$Destino=(Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$null=New-Item -ItemType Directory -Force -Path $Destino
$Destino=(Resolve-Path -LiteralPath $Destino).Path
$work=Join-Path $Destino ('build-'+[guid]::NewGuid().ToString('N'))
$source=Join-Path $work 'fuentes'
$null=New-Item -ItemType Directory -Path "$source\Distribucion" -Force
$version=([xml](Get-Content -Raw -LiteralPath "$PSScriptRoot\BrisaTV.csproj")).Project.PropertyGroup.Version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Version no valida'}
$docs=@('mpv-LICENSE.GPL.txt','mpv-LICENSE.LGPL.txt','mpv-Copyright.txt')
$files=@('Catalog.cs','Design.cs','MainWindow.cs','MpvPlayer.cs','Playback.cs','Player.cs','Program.cs','Settings.cs','Updates.cs','BrisaTV.csproj','brisa.ico','Compilar.ps1','README.md','DEPENDENCIAS.md','LICENSE')
foreach($f in $files){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $f) -Destination $source}
foreach($f in ($docs+@('Instalador.cs','Wizard.cs','app.manifest'))){
    Copy-Item -LiteralPath "$PSScriptRoot\Distribucion\$f" -Destination "$source\Distribucion"
}
$srcZip=Join-Path $Destino 'Fuentes-BrisaTV.zip'
if(Test-Path -LiteralPath $srcZip){throw 'Elige una carpeta de destino nueva.'}
[IO.Compression.ZipFile]::CreateFromDirectory($source,$srcZip)
$resources=@("/resource:$srcZip,fuentes.zip","/resource:$source\LICENSE,LICENSE","/resource:$source\DEPENDENCIAS.md,DEPENDENCIAS.md")
foreach($doc in $docs){$resources+="/resource:$source\Distribucion\$doc,$doc"}
foreach($arch in 'arm64','x64'){
    $app=Join-Path $work $arch
    & dotnet publish "$source\BrisaTV.csproj" -c Release -r "win-$arch" --self-contained false -p:DebugType=None -p:UseSharedCompilation=false --source https://api.nuget.org/v3/index.json -o $app
    if($LASTEXITCODE -ne 0){throw "Error publicando $arch"}
    [IO.Compression.ZipFile]::CreateFromDirectory($app,"$app.zip")
    $resources+="/resource:$app.zip,$arch.zip"
}
@"
using System.Reflection;
[assembly:AssemblyTitle("Instalar Brisa TV")]
[assembly:AssemblyProduct("Brisa TV")]
[assembly:AssemblyVersion("$version.0")]
[assembly:AssemblyFileVersion("$version.0")]
"@ | Set-Content -Encoding utf8 -LiteralPath "$work\Version.cs"
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$exe=Join-Path $Destino 'Instalar-BrisaTV.exe'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /r:System.IO.Compression.FileSystem.dll /r:System.IO.Compression.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll "/win32icon:$source\brisa.ico" "/win32manifest:$source\Distribucion\app.manifest" "/out:$exe" @resources "$source\Distribucion\Instalador.cs" "$source\Distribucion\Wizard.cs" "$work\Version.cs"
if($LASTEXITCODE -ne 0){throw 'Error compilando el instalador'}
$hashes=foreach($item in $exe,$srcZip){(Get-FileHash -LiteralPath $item).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($item)}
$hashes | Set-Content -Encoding ascii -LiteralPath "$Destino\SHA256SUMS.txt"
Write-Host "Instalador: $exe"
