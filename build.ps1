param([Parameter(Mandatory=$true)][string]$GameManaged)
$ErrorActionPreference = 'Stop'
$env:PYTHONUTF8 = '1'
Set-Location $PSScriptRoot
$GameManaged=(Resolve-Path -LiteralPath $GameManaged).Path
if (!(Test-Path "$GameManaged/UnityModManager/UnityModManager.dll")) { throw 'Missing Unity Mod Manager' }
dotnet build src/HeroesEquipmentMod.csproj -c Release "-p:GameManaged=$GameManaged" -p:NuGetAudit=false -warnaserror
if ($LASTEXITCODE) { throw 'Build failed' }
$out="src\bin\Release\net481"
& "$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /warnaserror /r:System.Drawing.dll /out:$out\Check.exe /r:$out\Assembly-CSharp.dll /r:$out\Newtonsoft.Json.dll /r:$out\UnityEngine.UI.dll /r:$out\UnityEngine.CoreModule.dll /r:$out\Owlcat.Runtime.Validation.dll /r:$out\Owlcat.Runtime.Core.dll /r:$out\HeroesEquipmentMod.dll /r:$out\0Harmony.dll /r:$out\UnityModManager.dll tests\Check.cs
if ($LASTEXITCODE) {throw 'Could not compile checks'}
python build.py "$GameManaged"
if ($LASTEXITCODE) {throw 'Package verification failed'}
