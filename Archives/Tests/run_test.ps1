# Lance la build de test (Build/Test/Maison.exe) sans fenêtre avec le test complet, attend le rapport.
param([int]$TimeoutMin = 20)
$tests = "E:\jeu horeur\Tests"
$report = Join-Path $tests "rapport_test.txt"
$playerLog = Join-Path $tests "player.log"
if (Test-Path $report) { Remove-Item $report -Force }
$t1 = Get-Date
$g = Start-Process "E:\jeu horeur\Archives\Build\Test\Maison.exe" -ArgumentList "-batchmode -nographics -smoketest -smoketestReport `"$report`" -logFile `"$playerLog`"" -PassThru -WindowStyle Hidden
if (-not $g.WaitForExit($TimeoutMin * 60 * 1000)) { $g.Kill(); Write-Output "ERREUR : test trop long, arrêté après $TimeoutMin min" }
Write-Output ("Test : {0:N0} s" -f ((Get-Date) - $t1).TotalSeconds)
if (Test-Path $report) {
    Get-Content $report -Encoding UTF8 | Select-String -Pattern "^TEST COMPLET|^Réussis|ÉCHEC|Error|Exception" | ForEach-Object { $_.Line }
} else {
    Write-Output "Pas de rapport. Fin du log :"; Get-Content $playerLog -Tail 30
}

