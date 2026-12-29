param([string]$Sons,[string]$Modele='ggml-small-q5_1.bin',[string]$Quoi='cpu gpu')
# Compare Whisper sur processeur et sur carte graphique, avec les memes phrases (voix de synthese, normale puis faible avec bruit).
[Console]::OutputEncoding=[Text.Encoding]::UTF8; $ia="$PSScriptRoot\..\jarvis-pion\jarvis-pion\ia"
$phrases='Jarvis, quelle heure est-il ?','Jarvis, ouvre le bloc-notes.','Jarvis, cherche mes photos de vacances et montre-moi la plus récente.','Rappelle-moi demain à huit heures d''appeler le médecin.'
if(!(Test-Path "$Sons\0.wav")){
 New-Item -ItemType Directory -Force $Sons | Out-Null; Add-Type -AssemblyName System.Speech; $h=New-Object Random 5
 for($i=0;$i -lt $phrases.Count;$i++){
  $s=New-Object Speech.Synthesis.SpeechSynthesizer; $s.SelectVoice('Microsoft Hortense Desktop'); $s.SetOutputToWaveFile("$Sons\$i.wav",(New-Object Speech.AudioFormat.SpeechAudioFormatInfo 16000,([Speech.AudioFormat.AudioBitsPerSample]::Sixteen),([Speech.AudioFormat.AudioChannel]::Mono))); $s.Speak($phrases[$i]); $s.Dispose()
  $b=[IO.File]::ReadAllBytes("$Sons\$i.wav"); for($k=44;$k+1 -lt $b.Length;$k+=2){ $v=[int](([BitConverter]::ToInt16($b,$k)*0.06+($h.NextDouble()+$h.NextDouble()+$h.NextDouble()-1.5)*90)*8); $v=[Math]::Max(-32768,[Math]::Min(32767,$v)); $o=[BitConverter]::GetBytes([int16]$v); $b[$k]=$o[0]; $b[$k+1]=$o[1] }; [IO.File]::WriteAllBytes("$Sons\$i-faible.wav",$b) } }
$prompt="Jarvis, quelle heure est-il ? Ouvre le bloc-notes. Rappelle-moi demain matin d'appeler Paul. Baisse le son. Cherche le fichier rapport."
foreach($q in $Quoi -split ' '){
 $exe=(Get-ChildItem "$ia\$(if($q -eq 'cpu'){'whisper'}else{'whisper-gpu'})" -Recurse -Filter whisper-cli.exe).FullName; $total=0; $n=0
 foreach($f in Get-ChildItem $Sons -Filter *.wav | Sort-Object Name){
  $i=New-Object Diagnostics.ProcessStartInfo $exe,"-m `"$ia\modeles\$Modele`" -l fr -t $([Environment]::ProcessorCount) -nt -sns -ac 512 --prompt `"$prompt`" -f `"$($f.FullName)`""
  $i.UseShellExecute=$false;$i.CreateNoWindow=$true;$i.RedirectStandardOutput=$true;$i.RedirectStandardError=$true;$i.StandardOutputEncoding=[Text.Encoding]::UTF8;$i.WorkingDirectory=Split-Path $exe
  $w=[Diagnostics.Stopwatch]::StartNew(); $p=[Diagnostics.Process]::Start($i); $e=$p.StandardError.ReadToEndAsync(); $t=$p.StandardOutput.ReadToEnd().Trim() -replace '\s+',' '; $p.WaitForExit(); $ms=$w.ElapsedMilliseconds
  if($n -eq 0){ $e.Result -split "`n" | Select-String 'CUDA|GPU|using .* backend|error|fail' | Select-Object -First 6 | ForEach-Object { "    $($_.Line.Trim())" } }
  $n++; $total+=$ms; "{0} {1,-12} {2,5} ms (calcul {3}, code {4}) {5}" -f $q,$f.BaseName,$ms,(($e.Result | Select-String 'encode time =\s+([\d.]+)').Matches[0].Groups[1].Value),$p.ExitCode,$t }
 "$q : moyenne $([int]($total/$n)) ms" }
