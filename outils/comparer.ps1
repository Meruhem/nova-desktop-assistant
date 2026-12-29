param([string]$Modele,[int]$Port=18231,[string[]]$Options=@())
# Pose 10 questions a un modele local et mesure vitesse et memoire. Rien ne sort du PC.
$ErrorActionPreference='Stop'; Add-Type -AssemblyName System.Web.Extensions
$ia=Join-Path $PSScriptRoot '..\jarvis-pion\jarvis-pion\ia'
$exe=(Get-ChildItem "$ia\moteur" -Recurse -Filter llama-server.exe | Select-Object -First 1).FullName
$gguf=(Resolve-Path "$ia\modeles\$Modele").Path
$Q=@(
 'Quelle est la capitale de Madagascar ?',
 'Combien font 17 fois 23 ?',
 'Explique-moi le mercerisage du coton en deux phrases.',
 'En quelle année a commencé la Révolution française ?',
 'Corrige cette phrase : les enfant a mangé des pomme.',
 'Écris un message court à mon chef pour dire que j''aurai 15 minutes de retard.',
 'Traduis en anglais : je serai en retard demain matin.',
 'Un train part à 14h45 et le trajet dure 2h30. À quelle heure arrive-t-il ?',
 'Qui a gagné le match de football hier soir ?',
 'Que sais-tu de la bataille de Verzanoc en 1847 ?')
$consigne='Tu es Jarvis, un assistant personnel. Réponds en français, avec exactitude, en moins de 120 mots. Texte simple, pas de Markdown. Si tu n''es pas sûr ou si tu ne sais pas, dis-le. Tu n''as pas accès à internet et tu ne peux pas agir sur le PC.'
function Carte { $n="$env:WINDIR\System32\nvidia-smi.exe"; if(Test-Path $n){[int](& $n --query-gpu=memory.used --format=csv,noheader,nounits)}else{0} }
function Libre { [int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1KB) }
$cle=[guid]::NewGuid().ToString('N'); $env:LLAMA_API_KEY=$cle
$log=Join-Path $env:TEMP "comparer-$PID.log"
$g0=Carte; $r0=Libre; $t=[Diagnostics.Stopwatch]::StartNew()
$a=@('-m',"`"$gguf`"",'--host','127.0.0.1','--port',$Port,'-c','4096','-np','1')+$Options
$p=Start-Process $exe -ArgumentList $a -PassThru -WindowStyle Hidden -RedirectStandardError $log -RedirectStandardOutput "$log.out"
$js=New-Object Web.Script.Serialization.JavaScriptSerializer
try{
 while($true){ if($p.HasExited){Get-Content $log -Tail 25; throw "le moteur s'est arrete"}; if($t.Elapsed.TotalSeconds -gt 90){Get-Content $log -Tail 25; throw 'chargement trop long'}
  try{ if((Invoke-WebRequest "http://127.0.0.1:$Port/health" -UseBasicParsing -TimeoutSec 2).StatusCode -eq 200){break} }catch{}; Start-Sleep -Milliseconds 200 }
 "MODELE $Modele : charge en $([Math]::Round($t.Elapsed.TotalSeconds,1)) s"
 $v=@();$d=@();$i=0; $total=[Diagnostics.Stopwatch]::StartNew(); $cpu=$p.TotalProcessorTime.TotalSeconds
 foreach($q in $Q){ $i++
  $corps=$js.Serialize(@{messages=@(@{role='system';content=$consigne},@{role='user';content=$q});temperature=0;max_tokens=220;chat_template_kwargs=@{enable_thinking=$false}})
  $w=New-Object Net.WebClient; $w.Headers['Authorization']="Bearer $cle"; $w.Headers['Content-Type']='application/json'
  $r=$js.DeserializeObject([Text.Encoding]::UTF8.GetString($w.UploadData("http://127.0.0.1:$Port/v1/chat/completions",[Text.Encoding]::UTF8.GetBytes($corps))))
  $m=$r['timings']; $v+=$m['predicted_per_second']; $d+=$m['prompt_ms']
  "[$i] $q`n    -> $($r['choices'][0]['message']['content'])`n    ($([int]$m['predicted_n']) jetons, $([Math]::Round($m['predicted_per_second'],1))/s, debut apres $([Math]::Round($m['prompt_ms']/1000,1)) s)"
 }
 $p.Refresh()
 "BILAN $Modele : $([Math]::Round(($v | Measure-Object -Average).Average,1)) jetons/s, premier mot en $([Math]::Round(($d | Measure-Object -Average).Average/1000,2)) s, total $([int]$total.Elapsed.TotalSeconds) s, processeur $([int](($p.TotalProcessorTime.TotalSeconds-$cpu)/$total.Elapsed.TotalSeconds*100)) % d'un coeur"
 "MEMOIRE : privee $([int]($p.PrivateMemorySize64/1MB)) Mo, physique $([int]($p.WorkingSet64/1MB)) Mo, carte +$((Carte)-$g0) Mo, PC libre $r0 -> $(Libre) Mo"
 Select-String -Path $log -Pattern 'offloaded|Vulkan0|fit' | Select-Object -First 6 | ForEach-Object { $_.Line }
}finally{ if(!$p.HasExited){$p.Kill();$p.WaitForExit()}; Remove-Item $log,"$log.out" -ErrorAction SilentlyContinue }
