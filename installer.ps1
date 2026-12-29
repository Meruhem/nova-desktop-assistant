param([string]$Choix='', [string]$Dossier="$env:USERPROFILE\Nova", [string]$Source='', [string]$Miroir='', [switch]$SansRaccourci, [switch]$SansLancer, [switch]$Desinstaller)
# Installe Nova, avec ou sans son IA hors ligne. Double-cliquez sur « installer.cmd », ou collez dans PowerShell :
#   irm https://raw.githubusercontent.com/Meruhem/nova-desktop-assistant/main/installer.ps1 | iex
# Rien n'est envoye : le script telecharge seulement, depuis GitHub et Hugging Face, et verifie chaque fichier.
& {
$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol=[Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$Depot='Meruhem/nova-desktop-assistant'; $ia="$Dossier\ia"; $lien="$([Environment]::GetFolderPath('Desktop'))\Nova.lnk"; $cle='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
function Dire($t,$c='Gray'){ Write-Host $t -ForegroundColor $c }
function Taille([double]$o){ if($o -ge 1e9){ '{0:N1} Go' -f ($o/1e9) } else { '{0:N0} Mo' -f ($o/1e6) } }
function CibleDuLien{ if(Test-Path -LiteralPath $lien){ (New-Object -ComObject WScript.Shell).CreateShortcut($lien).TargetPath } }
function EnMarche{ @(Get-Process Jarvis -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$Dossier\Jarvis.exe" }).Count -gt 0 }

# nom | adresse | taille | empreinte SHA-256 | destination | a partir de quel choix
$H='https://huggingface.co'; $G='https://github.com'
$fichiers=@(
 @{n='Reconnaissance de la voix, moteur'; u="$G/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip"; t=9168428; h='ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b'; d='whisper'; c=1},
 @{n='Reconnaissance de la voix, petit modele'; u="$H/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-small-q5_1.bin"; t=190085487; h='ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb'; d='modeles\ggml-small-q5_1.bin'; c=1},
 @{n='Moteur de l''IA hors ligne'; u="$G/ggml-org/llama.cpp/releases/download/b13791/llama-b13791-bin-win-vulkan-x64.zip"; t=31223593; h='8b8e6a763365fbc0a1cbe3d782defa2e6dcc46b00cc744d49846df38b7ef238f'; d='moteur'; c=1},
 @{n='Voix naturelle, moteur'; u="$G/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip"; t=22477236; h=''; d='piper'; c=1},
 @{n='Voix naturelle, voix francaise'; u="$H/rhasspy/piper-voices/resolve/b35e8d70c72a6e090b48d2886a80bce91d8a9593/fr/fr_FR/siwis/medium/fr_FR-siwis-medium.onnx"; t=63221984; h='b1d946fd68d0347155fa59bce0a018924abbef3c1561181db45ca463d83963ef'; d='piper\voix\fr_FR-siwis-medium.onnx'; c=1},
 @{n='Reconnaissance de la voix, grand modele'; u="$H/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-large-v3-turbo-q5_0.bin"; t=574041195; h='394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2'; d='modeles\ggml-large-v3-turbo-q5_0.bin'; c=2},
 @{n='IA hors ligne rapide (Qwen3.5 2B)'; u="$H/unsloth/Qwen3.5-2B-GGUF/resolve/f6d5376be1edb4d416d56da11e5397a961aca8ae/Qwen3.5-2B-Q4_K_M.gguf"; t=1280835840; h='aaf42c8b7c3cab2bf3d69c355048d4a0ee9973d48f16c731c0520ee914699223'; d='modeles\Qwen3.5-2B-Q4_K_M.gguf'; c=2},
 @{n='IA hors ligne precise (Qwen3.5 4B)'; u="$H/unsloth/Qwen3.5-4B-GGUF/resolve/e87f176479d0855a907a41277aca2f8ee7a09523/Qwen3.5-4B-Q4_K_M.gguf"; t=2740937888; h='00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4'; d='modeles\Qwen3.5-4B-Q4_K_M.gguf'; c=3})

function Desinstaller {
 if(!(Test-Path "$Dossier\Jarvis.exe") -or !(Test-Path "$Dossier\installer.ps1")){ throw "Nova n'est pas installée dans $Dossier." }
 if(EnMarche){ throw 'Fermez Nova (clic droit sur le pion, Quitter), puis recommencez.' }
 if((CibleDuLien) -eq "$Dossier\Jarvis.exe"){ Remove-Item -LiteralPath $lien }
 $k=Get-ItemProperty $cle -Name JarvisPion -ErrorAction SilentlyContinue; if($k -and $k.JarvisPion -eq "`"$Dossier\Jarvis.exe`""){ Remove-ItemProperty $cle -Name JarvisPion }
 foreach($x in 'moteur','whisper','whisper-carte','piper','modeles','temp'){ if(Test-Path "$ia\$x"){ Remove-Item "$ia\$x" -Recurse -Force } }
 foreach($x in 'Jarvis.exe','nova.ico','installer.ps1','Desinstaller Nova.cmd'){ if(Test-Path "$Dossier\$x"){ Remove-Item "$Dossier\$x" -Force } }
 foreach($x in $ia,$Dossier){ if((Test-Path $x) -and !(Get-ChildItem $x -Force)){ Remove-Item $x -Force } }
 Dire "Nova est désinstallée." Green; Dire "Sa mémoire et ses réglages sont gardés dans $env:APPDATA\JarvisPion. Supprimez ce dossier si vous n'en voulez plus."
}

function Telecharger($f) {
 $zip=$f.u -match '\.zip$'; $fin=if($zip){ "$ia\$($f.d).zip" } else { "$ia\$($f.d)" }; $part="$fin.partiel"
 New-Item -ItemType Directory -Force (Split-Path $fin) | Out-Null
 $u=if($Miroir){ "$Miroir/$(Split-Path $f.u -Leaf)" } else { $f.u }; $rates=0
 while($true){
  $a=if(Test-Path $part){ (Get-Item $part).Length } else { 0 }
  if($a -gt $f.t){ Remove-Item $part; $a=0 }
  if($a -eq $f.t){ break }
  $avant=$a; $rep=$null; $s=$null; $o=$null
  try{
   $q=[Net.HttpWebRequest]::Create($u); $q.UserAgent='Nova-installateur'; $q.Timeout=30000; $q.ReadWriteTimeout=30000; if($a -gt 0){ $q.AddRange([long]$a) }
   $rep=$q.GetResponse(); if($a -gt 0 -and [int]$rep.StatusCode -ne 206){ $a=0 }   # le serveur recommence du debut
   $s=$rep.GetResponseStream(); $o=[IO.File]::Open($part,$(if($a -gt 0){'Append'}else{'Create'})); $b=New-Object byte[] 1048576; $w=[Diagnostics.Stopwatch]::StartNew(); $vu=-1000; $depart=$a
   while(($n=$s.Read($b,0,$b.Length)) -gt 0){ $o.Write($b,0,$n); $a+=$n
    if($w.ElapsedMilliseconds-$vu -gt 500){ $vu=$w.ElapsedMilliseconds; $v=($a-$depart)/[Math]::Max(0.5,$w.Elapsed.TotalSeconds); $r=[int](($f.t-$a)/[Math]::Max(1,$v)); Write-Host ("`r   {0,3:N0} %   {1} sur {2}   {3:N1} Mo/s   reste {4} min {5:00} s     " -f ($a/$f.t*100),(Taille $a),(Taille $f.t),($v/1e6),[Math]::Floor($r/60),($r%60)) -NoNewline } }
  } catch { $souci=$_.Exception.Message } finally { if($o){$o.Close()}; if($s){$s.Close()}; if($rep){$rep.Close()} }
  $a=if(Test-Path $part){ (Get-Item $part).Length } else { 0 }
  if($a -eq $f.t){ break }
  if($a -gt $avant){ $rates=0 } else { $rates++ }
  if($rates -ge 6){ throw "Téléchargement impossible : $($f.n). $souci Vérifiez internet, puis relancez l'installation : elle reprendra où elle s'est arrêtée." }
  Write-Host "`r   Coupure, je reprends...                                              " -NoNewline; Start-Sleep -Seconds ([Math]::Min(10,1+2*$rates))
 }
 Write-Host "`r   Vérification...                                                       " -NoNewline
 if($f.h -and (Get-FileHash $part -Algorithm SHA256).Hash -ne $f.h){ Remove-Item $part; throw "Le fichier « $($f.n) » n'est pas identique à l'original : il a été supprimé. Relancez l'installation." }
 Move-Item $part $fin -Force; Write-Host "`r   Reçu et vérifié.                                                      "
 if($zip){
  $t="$ia\extraction"; if(Test-Path $t){ Remove-Item $t -Recurse -Force }; Expand-Archive $fin $t
  $r=Get-ChildItem $t -Recurse -Include 'llama-server.exe','whisper-server.exe','piper.exe' | Select-Object -First 1; if(!$r){ throw "Contenu inattendu : $($f.n)" }
  if($f.d -eq 'piper' -and (Get-FileHash $r.FullName).Hash -ne '96f3da3811151580073e40bb4dd20eb0fb8115f5f5f76e2fb54282b3edfa5c1f'){ Remove-Item $t,$fin -Recurse -Force; throw 'Le moteur de voix n''est pas identique à l''original : il a été supprimé.' }
  New-Item -ItemType Directory -Force "$ia\$($f.d)" | Out-Null; Copy-Item "$($r.DirectoryName)\*" "$ia\$($f.d)" -Recurse -Force; Remove-Item $t,$fin -Recurse -Force
 }
}
function Present($f){ if($f.u -match '\.zip$'){ $e=@{whisper='whisper-server.exe';moteur='llama-server.exe';piper='piper.exe'}[$f.d]; Test-Path "$ia\$($f.d)\$e" } else { (Test-Path "$ia\$($f.d)") -and (Get-Item "$ia\$($f.d)").Length -eq $f.t } }

function Installer {
 Dire "`n  Nova, l'assistante en forme de pion`n" Cyan
 if(![Environment]::Is64BitOperatingSystem){ throw 'Nova demande un Windows 64 bits.' }
 $csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"; if(!(Test-Path $csc)){ throw 'Le compilateur de Windows (.NET Framework 4) est introuvable.' }
 if(EnMarche){ throw 'Nova est ouverte. Fermez-la (clic droit sur le pion, Quitter), puis recommencez.' }
 $ram=(Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory/1e9; $conseil=if($ram -ge 7.5){3}elseif($ram -ge 5.5){2}else{1}
 $noms='','Légère    : la voix. Les réponses viennent de Claude, avec internet','Normale   : la voix, et une IA hors ligne rapide','Complète  : la voix, et deux IA hors ligne, dont une plus précise'
 $poids=1..3 | ForEach-Object { $c=$_; ($fichiers | Where-Object { $_.c -le $c } | ForEach-Object { $_.t } | Measure-Object -Sum).Sum }
 if($Choix -notmatch '^[123]$'){
  Dire "Quelle version voulez-vous ?`n" White
  foreach($c in 1..3){ Dire ("  {0}. {1}  ({2} à télécharger){3}" -f $c,$noms[$c],(Taille $poids[$c-1]),$(if($c -eq $conseil){'  <- conseillée pour ce PC'})) }
  do{ $Choix=(Read-Host "`nTapez 1, 2 ou 3, puis Entrée (Q pour annuler)").Trim(); if($Choix -match '^[qQ]'){ Dire 'Installation annulée. Rien n''a été installé.'; return } } until($Choix -match '^[123]$')
 }
 $Choix=[int]$Choix; $faire=@($fichiers | Where-Object { $_.c -le $Choix -and !(Present $_) }); $reste=[double]($faire | ForEach-Object { $_.t } | Measure-Object -Sum).Sum
 $libre=(New-Object IO.DriveInfo ([IO.Path]::GetPathRoot([IO.Path]::GetFullPath($Dossier)))).AvailableFreeSpace
 if($libre -lt $reste*1.05+5e8){ throw "Pas assez de place : il faut $(Taille ($reste*1.05+5e8)), il reste $(Taille $libre)." }
 New-Item -ItemType Directory -Force $ia | Out-Null

 # 1. le programme
 Dire "`n[1/3] Programme" White
 $src=$Source.TrimEnd('\'); $temp=''
 if(!$src -or !(Test-Path "$src\jarvis-pion\jarvis-pion\src")){
  if($Depot -like 'COMP?E/*'){ throw 'Fichiers de Nova introuvables à côté de l''installateur.' }
  $temp="$env:TEMP\nova-source"; if(Test-Path $temp){ Remove-Item $temp -Recurse -Force }; Invoke-WebRequest "https://github.com/$Depot/archive/refs/heads/main.zip" -OutFile "$temp.zip" -UseBasicParsing
  Expand-Archive "$temp.zip" $temp; Remove-Item "$temp.zip"; $src=(Get-ChildItem $temp -Directory | Select-Object -First 1).FullName
 }
 $j="$src\jarvis-pion\jarvis-pion"; $n=Split-Path $csc; $m="$env:WINDIR\System32\WinMetadata"
 $refs=@("$n\WPF\System.Speech.dll","$n\WPF\UIAutomationClient.dll","$n\WPF\UIAutomationTypes.dll","$n\WPF\WindowsBase.dll",'System.Windows.Forms.dll','System.Drawing.dll','System.Management.dll','System.Web.Extensions.dll','System.IO.Compression.dll',"$m\Windows.Foundation.winmd","$m\Windows.Media.winmd","$m\Windows.Devices.winmd","$m\Windows.Storage.winmd","$n\System.Runtime.dll","$n\System.Runtime.InteropServices.WindowsRuntime.dll","$n\System.Runtime.WindowsRuntime.dll") | ForEach-Object { "/r:$_" }
 $sortie=& $csc /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ "/win32icon:$j\nova.ico" "/out:$Dossier\Jarvis.exe" $refs "$j\src\*.cs"
 if($LASTEXITCODE -ne 0){ throw "La fabrication du programme a échoué : $(($sortie | Select-Object -First 3) -join ' ')" }
 Copy-Item "$j\nova.ico" $Dossier -Force; Copy-Item "$src\installer.ps1" $Dossier -Force
 [IO.File]::WriteAllText("$Dossier\Desinstaller Nova.cmd","@echo off`r`nset `"NOVA_DOSSIER=%~dp0`"`r`ncd /d `"%TEMP%`"`r`npowershell -NoProfile -ExecutionPolicy Bypass -Command `"& ([scriptblock]::Create([IO.File]::ReadAllText(`$env:NOVA_DOSSIER+'installer.ps1'))) -Desinstaller -Dossier `$env:NOVA_DOSSIER`" & pause & exit`r`n",[Text.Encoding]::ASCII)
 Dire '   Prêt.'

 # 2. la voix et l'IA
 Dire "[2/3] Voix$(if($Choix -gt 1){' et IA hors ligne'})" White
 New-Item -ItemType Directory -Force "$ia\piper\voix" | Out-Null; Copy-Item "$src\extras\pion.json" "$ia\piper\voix" -Force
 $i=0; foreach($f in $faire){ $i++; Dire "   ($i/$($faire.Count)) $($f.n), $(Taille $f.t)"; Telecharger $f }
 if(!$faire){ Dire '   Tout est déjà là.' }
 New-Item -ItemType Directory -Force "$ia\whisper-carte" | Out-Null; Copy-Item "$ia\whisper\whisper-server.exe","$ia\whisper\whisper.dll","$ia\moteur\ggml*.dll","$ia\moteur\libomp.dll" "$ia\whisper-carte" -Force
 if($temp){ Remove-Item $temp -Recurse -Force }

 # 3. ce que Windows et Claude doivent fournir
 Dire '[3/3] Derniers réglages' White
 if('msvcp140.dll','vcruntime140.dll','vcruntime140_1.dll' | Where-Object { !(Test-Path "$env:WINDIR\System32\$_") }){
  Dire '   Il manque un composant gratuit de Microsoft (Visual C++, 26 Mo), nécessaire à la voix et à l''IA hors ligne.' Yellow
  $vc="$env:TEMP\vc_redist.x64.exe"; Invoke-WebRequest 'https://aka.ms/vs/17/release/vc_redist.x64.exe' -OutFile $vc -UseBasicParsing
  $sg=Get-AuthenticodeSignature $vc; if($sg.Status -ne 'Valid' -or $sg.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation'){ Remove-Item $vc; throw 'Le composant reçu n''est pas signé par Microsoft : il a été supprimé.' }
  Dire '   Windows va demander votre accord : cliquez sur Oui.'; try{ $p=Start-Process $vc '/install /passive /norestart' -PassThru -Wait; if($p.ExitCode -notin 0,1638,3010){ Dire "   Il n'a pas pu s'installer (code $($p.ExitCode)). Nova utilisera la voix de Windows." Yellow } } catch { Dire '   Refusé. Nova utilisera la voix de Windows.' Yellow }; Remove-Item $vc -ErrorAction SilentlyContinue
 }
 if(!$SansRaccourci){ $c=CibleDuLien; if($c -and $c -ne "$Dossier\Jarvis.exe"){ Dire '   Une icône Nova existe déjà sur le bureau : je la laisse.' Yellow } else { $r=(New-Object -ComObject WScript.Shell).CreateShortcut($lien); $r.TargetPath="$Dossier\Jarvis.exe"; $r.WorkingDirectory=$Dossier; $r.IconLocation="$Dossier\nova.ico"; $r.Save(); Dire '   Icône Nova posée sur le bureau.' } }
 $claude=(Test-Path "$env:USERPROFILE\.local\bin\claude.exe") -or [bool](Get-Command claude.exe -ErrorAction SilentlyContinue)
 if(!$claude){ Dire "`n   Pour les réponses avec internet, il manque Claude Code (compte Claude payant nécessaire)." Yellow; Dire '   Installez-le depuis https://claude.com/claude-code, connectez-vous une fois, puis relancez Nova.'; if($Choix -eq 1){ Dire '   Sans lui, cette version légère ne sait faire que les commandes simples.' } }
 Dire "`nNova est installée dans $Dossier" Green
 Dire "Dites « Nova, quelle heure est-il ? » ou cliquez sur le pion, en bas à droite. Un clic droit ouvre les réglages.`nPour l'enlever : « Desinstaller Nova.cmd », dans ce dossier."
 if(!$SansLancer){ Start-Process "$Dossier\Jarvis.exe" -WorkingDirectory $Dossier }
}
try{ $Dossier=[IO.Path]::GetFullPath($Dossier).TrimEnd('\'); $ia="$Dossier\ia"; if($Desinstaller){ Desinstaller } else { Installer } } catch { Dire "`n$($_.Exception.Message)" Red; $global:LASTEXITCODE=1 }
}
