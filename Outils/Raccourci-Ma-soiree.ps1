# ---------------------------------------------------------------------------
#  Pose sur le bureau le raccourci « Ma soirée (N.I.N.A.) ».
#
#  Double-clic sur ce raccourci :
#   - N.I.N.A. est fermé  -> il démarre, et « Ma soirée » s'ouvre en plein écran ;
#   - N.I.N.A. est ouvert -> « Ma soirée » revient devant, en plein écran
#                            (aucun deuxième N.I.N.A. n'est lancé).
#
#  Comment il parle au plugin (voir Soiree/SoireeLien.cs, « Le raccourci du bureau ») :
#   - la « sonnette » : un événement nommé de Windows, « ModeDebutant.MaSoiree »,
#     que le plugin écoute tant que N.I.N.A. tourne ;
#   - le « petit mot » : la variable d'environnement MODEDEBUTANT_SOIREE=plein,
#     glissée à N.I.N.A. quand c'est le raccourci qui le démarre.
#
#  À lancer une fois :  clic droit sur ce fichier > « Exécuter avec PowerShell ».
# ---------------------------------------------------------------------------

$nina = Join-Path $env:ProgramFiles "N.I.N.A. - Nighttime Imaging 'N' Astronomy\NINA.exe"
if (-not (Test-Path $nina)) {
    Write-Host "N.I.N.A. est introuvable ici : $nina"
    Write-Host "Corrigez le chemin en haut de ce fichier, puis relancez."
    return
}

# Dans la commande, le chemin est entre apostrophes : celles du nom sont doublées.
$chemin = $nina.Replace("'", "''")
$commande = '$e=$null;' +
    "if([Threading.EventWaitHandle]::TryOpenExisting('ModeDebutant.MaSoiree',[ref]" + '$e)){[void]$e.Set()}' +
    'else{$env:MODEDEBUTANT_SOIREE=' + "'plein';Start-Process '$chemin'}"

$bureau = [Environment]::GetFolderPath('Desktop')
$raccourci = (New-Object -ComObject WScript.Shell).CreateShortcut("$bureau\Ma soirée (N.I.N.A.).lnk")
$raccourci.TargetPath = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
$raccourci.Arguments = '-NoProfile -WindowStyle Hidden -Command "' + $commande + '"'
$raccourci.WorkingDirectory = Split-Path $nina
$raccourci.IconLocation = "$nina,0"
$raccourci.WindowStyle = 7          # la console de PowerShell reste réduite
$raccourci.Description = "Ouvre N.I.N.A. avec la fenêtre Ma soirée en plein écran"
$raccourci.Save()
Write-Host "Raccourci créé : $bureau\Ma soirée (N.I.N.A.).lnk"
