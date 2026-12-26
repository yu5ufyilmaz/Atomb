$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$source = Join-Path $project 'Assets/Scripts/Managers/SpeechRules.cs'
if (!(Test-Path -LiteralPath $source)) { throw 'Missing speech rules: SpeechRules.cs is not implemented.' }
Add-Type -Path $source
function Assert($condition, $message) { if (!$condition) { throw $message } }
$R = [SpeechRules]; $M = [SpeechChannel]::Megaphone; $I = [SpeechChannel]::Inner
Assert ($R::Channel('Auto','Megaphone') -eq $M) 'Tabloda boş kanal çağıran ipucunu kullanmadı.'
Assert ($R::Channel('Auto','Auto') -eq $I) 'İpucu yokken varsayılan iç ses değil.'
Assert ($R::Channel('Inner','Megaphone') -eq $I) 'Tablodaki kanal ipucuna yenildi.'
Assert ($R::Effective($M,'Default') -eq 'Cut') 'Megafon varsayılanı kes değil.'
Assert ($R::Effective($I,'Default') -eq 'Wait') 'İç ses varsayılanı bekle değil.'
Assert ($R::Effective($I,'Overlap') -eq 'Overlap') 'Açık çakışma ayarı ezildi.'
Assert ($R::Decide($I,'Default',$false,$false,$false) -eq 'Play') 'Boşken çalmadı.'
Assert ($R::Decide($M,'Default',$false,$true,$false) -eq 'PlayAndStopOther') 'Megafon iç sesi kesmedi.'
Assert ($R::Decide($I,'Default',$false,$true,$false) -eq 'Queue') 'İç ses megafonu beklemedi.'
Assert ($R::Decide($I,'Overlap',$false,$true,$false) -eq 'Play') 'Üst üste ayarı çalmadı.'
Assert ($R::Decide($M,'Overlap',$true,$true,$false) -eq 'Queue') 'Megafon kendi üstüne bindi.'
Assert ($R::Decide($I,'Default',$true,$false,$false) -eq 'ReplaceSame') 'İç ses iç sesin yerini almadı.'
Assert ($R::Decide($M,'Default',$true,$false,$true) -eq 'Ignore') 'Aynı megafon repliği sırada birikti.'
Assert (($R::ClipCandidates('start_game','tr',[string[]]('en','tr','de')) -join '|') -eq 'Voice/tr/start_game|Voice/en/start_game|Voice/de/start_game') 'Klip geri düşüş sırası yanlış.'
Assert (($R::ClipCandidates('x','en',[string[]]('en','tr')) -join '|') -eq 'Voice/en/x|Voice/tr/x') 'Aday listesinde yineleme var.'
Assert (($R::ScaleDurations([single[]](2,6),4) -join '|') -eq '1|3') 'Süreler klibe oranlı ölçeklenmedi.'
Assert (($R::ScaleDurations([single[]](2,6),0) -join '|') -eq '2|6') 'Klip yokken yazılı süre korunmadı.'
Assert (($R::ScaleDurations([single[]](0,0),4) -join '|') -eq '0|0') 'Sıfır toplam süre bölme hatası verdi.'
Write-Output 'SPEECH RULES PASS'
