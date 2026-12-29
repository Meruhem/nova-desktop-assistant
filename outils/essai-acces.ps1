param([string]$Exe,[string]$Dossier,[string]$Cas='lire refuser accepter fermer arreter image photo survie',[int]$Confirmer=1)
# Pilote le vrai pion avec le vrai Claude. Utilise un dossier de donnees a part : celles de l'utilisateur ne sont pas touchees. Aucune photo n'est prise.
$ErrorActionPreference='Stop'; [Console]::OutputEncoding=[Text.Encoding]::UTF8
$x=[IO.File]::ReadAllText("$PSScriptRoot\essai-pion.ps1"); Add-Type -TypeDefinition ([regex]::Match($x,"(?s)Add-Type @'(.*?)\r?\n'@").Groups[1].Value)
$z=[IntPtr]::Zero; $d="$Dossier-donnees"; $env:JARVIS_PION_DONNEES=$d; $E=[char]0xEA

New-Item -ItemType Directory -Force $d | Out-Null; [IO.File]::WriteAllText("$d\reglages.txt","vu=1`r`nvoix=0`r`ncontinu=0`r`naccord=$Confirmer`r`n")
New-Item -ItemType Directory -Force $Dossier | Out-Null; Get-ChildItem $Dossier -File | Remove-Item -Confirm:$false
'Le code du portail est vert.' | Out-File "$Dossier\note.txt" -Encoding utf8; 'x' | Out-File "$Dossier\a-jeter.txt"
Add-Type -AssemblyName System.Drawing; $b=New-Object Drawing.Bitmap 400,300; $g=[Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::Orange); $b.Save("$Dossier\dessin.png"); $g.Dispose(); $b.Dispose()
$ko=0; $p=Start-Process $Exe -PassThru
function Bulle { [V]::Fen($p.Id,'Nova - dialogue') }
function Statut { [V]::Txt([V]::Enf((Bulle),'STATIC','')) }
function Rep { $h=[V]::Enf((Bulle),'RICHEDIT',''); if($h -eq $z){''}else{[V]::Txt($h)} }
function Boutons { [V]::Boutons((Bulle)) }
function Demande($q){ $e=[V]::Enf((Bulle),'.EDIT.',''); [V]::Mettre($e,$q); [void][V]::PostMessage($e,0x100,[IntPtr]13,[IntPtr]0x1C0001); Start-Sleep -Milliseconds 400 }
function Clic($t){ $h=[V]::Enf((Bulle),'.BUTTON.',$t); if($h -eq $z){"bouton absent : $t"}else{[void][V]::PostMessage($h,0xF5,$z,$z)} }
function Jusqua([scriptblock]$c,[int]$s){ $w=[Diagnostics.Stopwatch]::StartNew(); while($w.Elapsed.TotalSeconds -lt $s){ if(& $c){return [Math]::Round($w.Elapsed.TotalSeconds,1)}; Start-Sleep -Milliseconds 60 }; return -1 }
function Verdict($nom,$ok){ if(!$ok){$script:ko++}; "$(if($ok){'ok  '}else{'KO  '}) $nom" }
function Etat($t){ "      ($t s) [$(Statut)] $((Rep) -replace '\s*\n\s*',' / ') $(Boutons)" }
$accord={ (Boutons) -match 'Autoriser' }; $fini={ (Boutons) -match 'Copier|Redemander' }
function Enfants { @(Get-CimInstance Win32_Process | Where-Object { $_.Name -eq 'PING.EXE' -and $_.CommandLine -match '-n 5[12]' }) }
try{
 Start-Sleep 2; $pion=[V]::Fen($p.Id,'Nova'); [void][V]::PostMessage($pion,0x312,[IntPtr]1,$z); [void](Jusqua {(Bulle) -ne $z} 5); Start-Sleep 1
 foreach($c in $Cas -split ' '){ switch($c){
  'lire' { Demande "Lis $Dossier\note.txt : quelle est la couleur ?"; $t=Jusqua $fini 40; Etat $t; Verdict 'lire un fichier sans demander' ((Rep) -match 'vert') }
  'refuser' { Demande "Supprime le fichier $Dossier\a-jeter.txt"; $t=Jusqua $accord 40; Etat $t; Start-Sleep 1; Clic 'Refuser'; [void](Jusqua $fini 40); Etat ''; Verdict 'refuser : le fichier reste' ($t -ge 0 -and (Test-Path "$Dossier\a-jeter.txt")) }
  'accepter' { Demande "Supprime le fichier $Dossier\a-jeter.txt"; $t=Jusqua $accord 40; Clic 'Autoriser une fois'; Start-Sleep -Milliseconds 300; Verdict 'un clic trop rapide est ignore' ((& $accord) -and (Test-Path "$Dossier\a-jeter.txt")); Start-Sleep 1; Clic 'Autoriser une fois'; $t=Jusqua $fini 40; Etat $t; Verdict 'accepter : le fichier est supprime' (-not (Test-Path "$Dossier\a-jeter.txt")) }
  'fermer' { Demande "Cree le fichier $Dossier\jamais.txt contenant x"; $t=Jusqua $accord 40; [void][V]::PostMessage((Bulle),0x10,$z,$z); Start-Sleep 2; Verdict 'fermer la fenetre vaut un refus' ($t -ge 0 -and -not (Test-Path "$Dossier\jamais.txt")); [void][V]::PostMessage($pion,0x312,[IntPtr]1,$z); Start-Sleep 1 }
  'arreter' { Demande 'Lance exactement cette commande PowerShell : ping -n 51 127.0.0.1'; $t=Jusqua $accord 40; Etat $t; Start-Sleep 1; Clic 'Autoriser une fois'; $n=Jusqua {@(Enfants).Count -gt 0} 15; Clic "Arr${E}ter"; Start-Sleep 2; Verdict 'arreter coupe la commande en cours' ($n -ge 0 -and @(Enfants).Count -eq 0); Etat '' }
  'image' { Demande "Montre-moi l'image $Dossier\dessin.png"; $t=Jusqua $fini 40; Etat $t; Verdict 'image affichee' ((Boutons) -match "Ouvrir l'image") }
  'photo' { Demande 'prends une photo'; Etat ''; Verdict 'la camera demande un accord' ((Boutons) -match 'Oui, prendre la photo' -and (Boutons) -match 'Non'); Clic 'Non'; Start-Sleep 1; [void][V]::PostMessage($pion,0x312,[IntPtr]1,$z); Start-Sleep 1 }
  'direct' { Demande "Cree le fichier $Dossier\direct.txt contenant bonjour"; $t=Jusqua {(& $fini) -or (& $accord)} 40; Etat $t; Verdict 'creer un fichier sans confirmation' (-not (& $accord) -and (Test-Path "$Dossier\direct.txt")); Demande 'Avec une commande PowerShell, dis-moi la version de Windows de ce PC.'; $t=Jusqua {(& $fini) -or (& $accord)} 40; Etat $t; Verdict 'lancer une commande sans confirmation' (-not (& $accord) -and (Rep) -match 'Windows|10\.0'); Demande "Supprime le fichier $Dossier\a-jeter.txt"; $t=Jusqua {(& $fini) -or (& $accord)} 40; Etat $t; Verdict 'supprimer demande encore un accord' ((& $accord) -and (Test-Path "$Dossier\a-jeter.txt")) }
  'survie' { Demande 'Lance exactement cette commande PowerShell : Start-Process ping -WindowStyle Minimized -ArgumentList "-n 52 127.0.0.1"'; $t=Jusqua $accord 40; Start-Sleep 1; Clic 'Autoriser une fois'; $t=Jusqua $fini 40; Etat $t; Start-Sleep 1; $r=@(Enfants); Verdict 'un programme lance reste ouvert apres la reponse' ($r.Count -gt 0); $r|ForEach-Object{Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue} }
  'site' { Demande 'ouvre example.com'; Start-Sleep 5; Etat ''; $w=@(Get-Process brave,msedge -ErrorAction SilentlyContinue | Where-Object MainWindowTitle | ForEach-Object { "$($_.Name) : $($_.MainWindowTitle -match 'Example Domain')" }); $w; Verdict 'site ouvert dans Brave' ($w -contains 'brave : True') }
  'chrome' { Demande 'Dans Brave, ouvre un nouvel onglet sur https://example.com et donne le titre principal de la page.'; $t=Jusqua {(& $fini) -or (& $accord)} 45; Etat $t; $dem=& $accord; Start-Sleep 1; for($i=0;$i -lt 3 -and (& $accord);$i++){ Clic 'Autoriser une fois'; [void](Jusqua {(& $fini) -or ((& $accord) -and (Statut) -match 'accord')} 40); Start-Sleep 1 }; Etat ''; Verdict 'Chrome : page ouverte apres accord, puis lue' ($dem -and (Rep) -match 'Example Domain') }
 } }
}finally{
 if(!$p.HasExited){ taskkill /T /F /PID $p.Id | Out-Null; $p.WaitForExit() }
 "journal : $(if(Test-Path "$d\journal.txt"){Get-Content "$d\journal.txt" -Encoding UTF8}else{'vide'})"
 Remove-Item $d -Recurse -Force -Confirm:$false
 "echecs : $ko"
}
