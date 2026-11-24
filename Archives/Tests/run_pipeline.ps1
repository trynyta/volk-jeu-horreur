# Pipeline sans fenêtre (marche écran éteint) :
# 1) Unity en ligne de commande : régénère la scène et construit la build de test
# 2) Lance la build en -batchmode avec le test complet, attend le rapport
# Usage : powershell -File run_pipeline.ps1 [-Method RebuildAndBuildTest|BuildTest|Rebuild] [-NoTest]
# (Unity doit être FERMÉ : le projet ne peut pas être ouvert deux fois.)
param([string]$Method = "RebuildAndBuildTest", [switch]$NoTest, [int]$TimeoutMin = 20)

$unity = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe"
$proj  = "E:\jeu horeur\My project"
$tests = "E:\jeu horeur\Tests"
$exe   = "E:\jeu horeur\Archives\Build\Test\Maison.exe"
$batchLog = Join-Path $tests "batch.log"
$report   = Join-Path $tests "rapport_test.txt"
$playerLog = Join-Path $tests "player.log"

if (Get-Process Unity -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $unity -and $_.MainWindowTitle -ne "" }) {
    Write-Output "ERREUR : l'éditeur Unity est ouvert. Ferme-le d'abord."; exit 2
}

$t0 = Get-Date
$p = Start-Process $unity -ArgumentList "-batchmode -quit -projectPath `"$proj`" -executeMethod BatchTasks.$Method -logFile `"$batchLog`"" -PassThru -Wait -WindowStyle Hidden
Write-Output ("Unity batch : code {0} en {1:N0} s" -f $p.ExitCode, ((Get-Date) - $t0).TotalSeconds)
Select-String -Path $batchLog -Pattern "error CS\d+|\[BATCH\]|\[TEST\] Build|Exception:" | Select-Object -First 25 | ForEach-Object { $_.Line }
if ($p.ExitCode -ne 0 -or $NoTest) { exit $p.ExitCode }

if (Test-Path $report) { Remove-Item $report -Force }
$t1 = Get-Date
$g = Start-Process $exe -ArgumentList "-batchmode -nographics -smoketest -smoketestReport `"$report`" -logFile `"$playerLog`"" -PassThru -WindowStyle Hidden
if (-not $g.WaitForExit($TimeoutMin * 60 * 1000)) { $g.Kill(); Write-Output "ERREUR : test trop long, arrêté après $TimeoutMin min" }
Write-Output ("Test : {0:N0} s" -f ((Get-Date) - $t1).TotalSeconds)
if (Test-Path $report) {
    Get-Content $report -Encoding UTF8 | Select-String -Pattern "^TEST COMPLET|^Réussis|ÉCHEC|^== |Error|Exception" | ForEach-Object { $_.Line }
} else {
    Write-Output "Pas de rapport. Fin du log :"; Get-Content $playerLog -Tail 30
}

