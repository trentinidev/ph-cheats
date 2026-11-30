<#
.SYNOPSIS
  Monta o pacote do Trentini Cheats para a Oficina Steam (mesmo formato dos mods de código
  do Loupito75) e um zip para distribuição manual.

.DESCRIPTION
  1. Compila em Release (dotnet build).
  2. Monta dist\workshop\TrentiniCheats\ com:
       TrentiniCheats.dll, lang\, assets\, Database\ModAddon.xml, preview.png, INSTALL.txt
  3. Gera dist\TrentiniCheats-<versão>.zip.
  4. Com -InstallToAddons, copia a pasta para
       <jogo>\ProjectHospital_Data\StreamingAssets\Addons\TrentiniCheats\
     que é de onde o menu "Oficina" do jogo publica e atualiza o item. O
     steam_workshop_id.txt que o jogo cria lá na primeira publicação é preservado.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File packaging\build-workshop.ps1
  powershell -ExecutionPolicy Bypass -File packaging\build-workshop.ps1 -InstallToAddons
  powershell -ExecutionPolicy Bypass -File packaging\build-workshop.ps1 -Version 1.1.0 -Label 1.1.0-preview.1

  -Version troca a versão só nesta compilação (precisa ser numérica: o BepInEx recusa
  "1.1.0-preview"); -Label muda só o nome do zip, para prévias.
#>
param(
    [switch]$InstallToAddons,
    [string]$GameDir = 'S:\SteamLibrary\steamapps\common\Project Hospital',
    [string]$Version = '',
    [string]$Label = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$csproj = Join-Path $root 'TrentiniCheats.csproj'
$projectVersion = ([xml](Get-Content $csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
# Atenção: no PowerShell $Version e $version são a mesma variável; por isso o nome diferente.
$buildArgs = @($csproj, '-c', 'Release', '-nologo', "-p:GameDir=$GameDir")
$buildVersion = $projectVersion
if ($Version) {
    $buildVersion = $Version
    $buildArgs += "-p:Version=$Version"
}
if (-not $Label) { $Label = $buildVersion }

Write-Host "== Compilando Trentini Cheats $buildVersion"
& dotnet build @buildArgs
if ($LASTEXITCODE -ne 0) { throw 'A compilação falhou.' }

$bin = Join-Path $root 'bin\Release'
$dist = Join-Path $root 'dist'
$package = Join-Path $dist 'workshop\TrentiniCheats'
if (Test-Path $package) { Remove-Item $package -Recurse -Force }
New-Item -ItemType Directory -Force $package | Out-Null

Copy-Item (Join-Path $bin 'TrentiniCheats.dll') $package
Copy-Item (Join-Path $bin 'lang') $package -Recurse
Copy-Item (Join-Path $bin 'assets') $package -Recurse
Copy-Item (Join-Path $PSScriptRoot 'workshop\*') $package -Recurse

$zip = Join-Path $dist "TrentiniCheats-$Label.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
# Entradas escritas uma a uma com "/": o Compress-Archive e o ZipFile do .NET Framework
# gravam "\", que alguns descompactadores não entendem como pastas.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
try {
    $base = Split-Path $package
    foreach ($file in Get-ChildItem $package -Recurse -File) {
        $entry = $file.FullName.Substring($base.Length + 1).Replace('\', '/')
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $archive.Dispose()
}
Write-Host "== Pacote: $package"
Write-Host "== Zip:    $zip"

if ($InstallToAddons) {
    $addons = Join-Path $GameDir 'ProjectHospital_Data\StreamingAssets\Addons\TrentiniCheats'
    $idFile = Join-Path $addons 'steam_workshop_id.txt'
    $savedId = if (Test-Path $idFile) { Get-Content $idFile -Raw } else { $null }
    if (Test-Path $addons) { Remove-Item $addons -Recurse -Force }
    Copy-Item $package $addons -Recurse
    if ($savedId) { Set-Content -Path $idFile -Value $savedId.Trim() -NoNewline -Encoding ASCII }
    Write-Host "== Copiado para publicar pelo menu Oficina: $addons"
    if ($savedId) { Write-Host "   (ID da Oficina preservado: $($savedId.Trim()))" }
}
