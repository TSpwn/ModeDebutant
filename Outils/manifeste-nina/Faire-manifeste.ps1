# ---------------------------------------------------------------------------
#  Fabrique la fiche (« manifeste ») d'une DLL du plugin pour le dépôt officiel
#  des plugins de N.I.N.A. Une DLL = une fiche :
#
#   - N.I.N.A. 3.2 :  .\Faire-manifeste.ps1 -Dll ..\..\bin\Release\net8.0-windows\ModeDebutant.dll
#   - N.I.N.A. 3.3 :  .\Faire-manifeste.ps1 -Dll ..\..\bin\nina33\Release\net10.0-windows\ModeDebutant.dll -Beta
#
#  Ce que fait le script : il lit dans la DLL son numéro de version et la version
#  minimale de N.I.N.A., calcule son empreinte, et reprend tout le reste (textes,
#  liens, mots-clés) de manifest.json, à côté de lui.
#  Ce qu'il ne fait pas : il ne publie rien, n'envoie rien, ne modifie pas
#  manifest.json. La fiche est écrite dans bin\manifestes (jamais versionné).
#
#  ATTENTION : l'empreinte est celle de CETTE DLL. Recompiler, même sans rien
#  changer, donne une autre empreinte : la fiche se fait en dernier, avec la DLL
#  exacte jointe à la Release (l'idéal : celle retéléchargée depuis GitHub).
# ---------------------------------------------------------------------------
param(
    [Parameter(Mandatory = $true)] [string] $Dll,
    # Adresse de téléchargement ; par défaut la Release GitHub « v<version> »
    [string] $Url,
    # Canal « Beta » : seuls ceux qui l'ont activé dans N.I.N.A. voient cette version
    [switch] $Beta,
    [string] $Sortie
)
$ErrorActionPreference = 'Stop'

$Dll = (Resolve-Path -LiteralPath $Dll).ProviderPath
$modele = Join-Path $PSScriptRoot 'manifest.json'
if (-not $Sortie) { $Sortie = Join-Path $PSScriptRoot '..\..\bin\manifestes' }

# --- Ce que dit la DLL -----------------------------------------------------
$version = [version][Diagnostics.FileVersionInfo]::GetVersionInfo($Dll).FileVersion
# La version minimale est un simple texte dans la DLL (voir AssemblyInfo.cs). On le
# cherche tel quel, sans charger la DLL : PowerShell 5 ne sait pas ouvrir du .NET 10.
$brut = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes($Dll))
$trouve = [regex]::Match($brut, '(?s)MinimumApplicationVersion.(\d+\.\d+\.\d+\.\d+)')
if (-not $trouve.Success) { throw "Version minimale de N.I.N.A. introuvable dans $Dll" }
$minimum = [version]$trouve.Groups[1].Value
$empreinte = (Get-FileHash -LiteralPath $Dll -Algorithm SHA256).Hash

$etiquette = "v$($version.Major).$($version.Minor).$($version.Build)"
if (-not $Url) { $Url = "https://github.com/TSpwn/ModeDebutant/releases/download/$etiquette/ModeDebutant.dll" }

# --- La fiche : manifest.json, avec les seules lignes propres à cette DLL ----
# (retouche du texte plutôt que ConvertTo-Json, qui abîme accents et mise en page)
$json = [IO.File]::ReadAllText($modele)
$fiche32 = $json | ConvertFrom-Json

function Set-Numero([string] $texte, [string] $champ, [version] $v) {
    $bloc = '"Major": "{0}",@    "Minor": "{1}",@    "Patch": "{2}",@    "Build": "{3}"' -f $v.Major, $v.Minor, $v.Build, $v.Revision
    $bloc = "`n    " + $bloc.Replace('@', "`n") + "`n  "
    return [regex]::Replace($texte, '("' + $champ + '"\s*:\s*\{)[^}]*(\})', '${1}' + $bloc + '${2}')
}
function Set-Texte([string] $texte, [string] $champ, [string] $valeur) {
    return [regex]::Replace($texte, '("' + $champ + '"\s*:\s*")[^"]*', '${1}' + $valeur.Replace('$', '$$'))
}
$json = $json.Replace("`r`n", "`n")
$json = Set-Numero $json 'Version' $version
$json = Set-Numero $json 'MinimumApplicationVersion' $minimum
$json = Set-Texte $json 'URL' $Url
$json = Set-Texte $json 'Checksum' $empreinte
if ($Beta) { $json = $json -replace '("Identifier": "[^"]*",)', ('$1' + "`n  " + '"Channel": "Beta",') }

# --- Vérifications avant d'écrire ------------------------------------------
$fiche = $json | ConvertFrom-Json
$lu = '{0}.{1}.{2}.{3}' -f $fiche.Version.Major, $fiche.Version.Minor, $fiche.Version.Patch, $fiche.Version.Build
$luMinimum = '{0}.{1}.{2}.{3}' -f $fiche.MinimumApplicationVersion.Major, $fiche.MinimumApplicationVersion.Minor, $fiche.MinimumApplicationVersion.Patch, $fiche.MinimumApplicationVersion.Build
if ($lu -ne "$version" -or $luMinimum -ne "$minimum" -or $fiche.Installer.Checksum -ne $empreinte -or $fiche.Installer.URL -ne $Url) {
    throw 'La fiche ne correspond pas à la DLL : manifest.json a peut-être changé de forme.'
}
# N.I.N.A. propose la plus haute version compatible : l'édition 3.3 doit rester
# au-dessus de l'édition 3.2, sinon un N.I.N.A. 3.3 recevrait la DLL faite pour 3.2.
$v32 = [version]('{0}.{1}.{2}.{3}' -f $fiche32.Version.Major, $fiche32.Version.Minor, $fiche32.Version.Patch, $fiche32.Version.Build)
if ($minimum -ge [version]'3.3' -and $version -le $v32) {
    throw "Numéro trop bas : l'édition 3.3 ($version) doit dépasser l'édition 3.2 ($v32)."
}

[void](New-Item -ItemType Directory -Force -Path $Sortie)
$chemin = Join-Path (Resolve-Path -LiteralPath $Sortie).ProviderPath "manifest.$version.json"
[IO.File]::WriteAllText($chemin, $json, (New-Object Text.UTF8Encoding $false))

$canal = if ($Beta) { 'Beta' } else { 'normal' }
Write-Host "Fiche écrite : $chemin"
Write-Host "  plugin $version, pour N.I.N.A. $minimum et plus, canal $canal"
Write-Host "  adresse   $Url"
Write-Host "  empreinte $empreinte"
