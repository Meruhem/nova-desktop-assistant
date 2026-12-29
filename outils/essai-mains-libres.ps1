param([string]$Exe,[string]$Donnees,[string]$Cas='repos parler',[int]$VoixHaute=0)
# Vrai pion, donnees a part. « parler » : une voix de synthese est donnee au pion a la place du micro.
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$x=[IO.File]::ReadAllText("$PSScriptRoot\essai-pion.ps1"); Add-Type -TypeDefinition ([regex]::Match($x,"(?s)Add-Type @'(.*?)\r?\n'@").Groups[1].Value)
Add-Type @'
using System;using System.Runtime.InteropServices;
public static class N{
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enu{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IE{int a(int f,int m,out IntPtr c);int Get(int f,int r,out ID d);}
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ID{int Act(ref Guid i,int c,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)] out object o);}
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IV{int a(IntPtr p);int b(IntPtr p);int c(out int n);int d(float f,IntPtr g);int Set(float f,IntPtr g);int e(out float f);int Get(out float f);}
 static IV V(int flux){ID d;object o;var i=typeof(IV).GUID;((IE)new Enu()).Get(flux,1,out d);d.Act(ref i,23,IntPtr.Zero,out o);return (IV)o;}
 public static int Lire(int flux){float f;V(flux).Get(out f);return (int)Math.Round(f*100);} public static void Regler(int flux,int v){V(flux).Set(v/100f,IntPtr.Zero);}
}
'@
$z=[IntPtr]::Zero; $env:JARVIS_PION_DONNEES=$Donnees; New-Item -ItemType Directory -Force $Donnees | Out-Null
[IO.File]::WriteAllText("$Donnees\reglages.txt","vu=1`r`nvoix=$VoixHaute`r`naccord=$([int]($Cas -match 'accord'))`r`n$(if($Cas -match 'matin'){"matin=1`r`n"})$(if($Cas -match 'mains|choix|anticipe'){"sonde=127.0.0.1`r`n"})"); if($Cas -ne 'repos'){ $oreille="$Donnees\oreille"; New-Item -ItemType Directory -Force $oreille | Out-Null; $env:JARVIS_PION_MICRO=$oreille }; $volume=[N]::Lire(0); $micro=[N]::Lire(1)
$p=Start-Process $Exe -PassThru
function Bulle { [V]::Fen($p.Id,'Nova - dialogue') }
function Statut { [V]::Txt([V]::Enf((Bulle),'STATIC','')) }
function Rep { $h=[V]::Enf((Bulle),'RICHEDIT',''); if($h -eq $z){''}else{[V]::Txt($h)} }
function Jusqua([scriptblock]$c,[int]$s){ $w=[Diagnostics.Stopwatch]::StartNew(); while($w.Elapsed.TotalSeconds -lt $s){ if(& $c){return [Math]::Round($w.Elapsed.TotalSeconds,1)}; Start-Sleep -Milliseconds 60 }; return -1 }
function Etat($t){ "      ($t s) [$(Statut)] $((Rep) -replace '\s*\n\s*',' / ')" }
function Dire($t){ if($t -match '(?i)[ée]tein|red[ée]marr|en veille|arr[êe]te.*(ordi|pc)'){ throw 'phrase interdite pendant un essai' }; $s=New-Object Speech.Synthesis.SpeechSynthesizer; $s.SelectVoice('Microsoft Hortense Desktop'); $s.SetOutputToWaveFile("$Donnees\p.tmp",(New-Object Speech.AudioFormat.SpeechAudioFormatInfo 16000,([Speech.AudioFormat.AudioBitsPerSample]::Sixteen),([Speech.AudioFormat.AudioChannel]::Mono))); $s.Speak($t); $s.Dispose(); $n=((Get-Item "$Donnees\p.tmp").Length-44)/32000; Move-Item "$Donnees\p.tmp" "$oreille\p.wav"; Start-Sleep -Milliseconds ([int]($n*1000)) }
try{
 Start-Sleep 7; if($p.HasExited){throw 'le pion s''est ferme'}
 if($Cas -match 'repos'){ $p.Refresh(); $a=$p.TotalProcessorTime.TotalSeconds; Start-Sleep 15; $p.Refresh(); $c=($p.TotalProcessorTime.TotalSeconds-$a)/15*100
  'veille « Nova » : {0:N1} % d''un coeur, soit {1:N2} % du processeur, {2:N0} Mo physiques, {3:N0} Mo prives ; micro {4} % puis {5} %' -f $c,($c/[Environment]::ProcessorCount),($p.WorkingSet64/1MB),($p.PrivateMemorySize64/1MB),$micro,[N]::Lire(1); "      un bruit a reveille Whisper : $(@(Get-CimInstance Win32_Process -Filter "Name='whisper-server.exe'" | Where-Object ParentProcessId -eq $p.Id).Count -gt 0)" }
 if($Cas -match 'parler'){ Add-Type -AssemblyName System.Speech;
  Dire 'Il fait beau, on va au marché.'; Start-Sleep 5; "phrase ordinaire : fenetre restee fermee $((Bulle) -eq $z)"
  Dire 'Nova, quel jour sommes-nous ?'; $t=Jusqua {(Rep) -match 'Nous sommes'} 12; "sans aucun clic :"; Etat $t
  $t=Jusqua {(Statut) -match 'coute'} 25; Start-Sleep -Milliseconds 300; Dire 'Quelle est la capitale du Japon ?'; $t=Jusqua {(Statut) -eq 'Claude' -or (Rep) -match 'Tokyo'} 30; "suite, sans redire Nova :"; Etat $t
  $t=Jusqua {(Statut) -match 'coute'} 25; $t=Jusqua {(Statut) -match 'Dites'} 18; "silence :"; Etat $t }
 if($Cas -match 'merci'){ Add-Type -AssemblyName System.Speech
  Dire 'Nova, quelle heure est-il ?'; $t=Jusqua {(Rep) -match 'Il est'} 12; Etat $t; $t=Jusqua {(Statut) -match 'coute'} 25; Start-Sleep -Milliseconds 300; Dire 'Merci.'; $t=Jusqua {(Statut) -match 'Dites'} 10; Etat $t; Start-Sleep 2; "merci termine la conversation : $((Statut) -match 'Dites')"
  Dire 'Nova, quel jour sommes-nous ?'; $t=Jusqua {(Rep) -match 'Nous sommes'} 12; Etat $t; [void](Jusqua {(Statut) -match 'Dites'} 12); "deuxieme Nova : $($t -ge 0)"
 }
 if($Cas -match 'vitesse'){ Add-Type -AssemblyName System.Speech
  foreach($q in 'Nova, pourquoi le ciel est bleu ?','Explique comment pousse un arbre.'){ Dire $q; $w=[Diagnostics.Stopwatch]::StartNew(); [void](Jusqua {(Statut) -match 'fl.chit'} 20); $a=$w.Elapsed.TotalSeconds; [void](Jusqua {(Statut) -eq 'Claude' -and (Rep) -ne ''} 30); $b=$w.Elapsed.TotalSeconds; [void](Jusqua {[V]::Boutons((Bulle)) -match 'Copier'} 30); '{0} : comprise {1:N1} s, premiers mots {2:N1} s, fin {3:N1} s' -f $q,$a,$b,$w.Elapsed.TotalSeconds; [void](Jusqua {(Statut) -match 'coute'} 40); Start-Sleep -Milliseconds 300 }; Etat 0; $t=Get-CimInstance Win32_Process | Where-Object { $_.ParentProcessId -eq $p.Id }; $t | ForEach-Object { "      ouvert pendant la conversation : $($_.Name) $([int]($_.WorkingSetSize/1MB)) Mo" } }
 if($Cas -match 'memoire'){ Add-Type -AssemblyName System.Speech; $fi="$Donnees\memoire\fiche.txt"
  Dire "Nova, souviens-toi que j'aime le thé à la menthe."; $t=Jusqua {(Rep) -match 'retenu'} 20; Etat $t; [void](Jusqua {(Statut) -match 'pour continuer|Dites'} 18); Start-Sleep 1
  Dire 'Nova, quelle boisson me conseilles-tu ?'; $t=Jusqua {(Statut) -match '^(Claude|Retenu)' -and (Statut) -notmatch 'fl.chit' -and (Rep) -match 'menthe|th'} 40; Etat $t; [void](Jusqua {(Statut) -match 'pour continuer|Dites'} 25); Start-Sleep 1
  "journal : $(Get-ChildItem "$Donnees\memoire\discussions" | ForEach-Object { ([IO.File]::ReadAllText($_.FullName)) -replace '\s+',' ' })"
  Dire 'Nova, que sais-tu sur moi ?'; $t=Jusqua {(Rep) -match 'Voici ce que'} 15; Etat $t; [void](Jusqua {(Statut) -match 'pour continuer|Dites'} 18); Start-Sleep 1
  Dire "Nova, oublie que j'aime le thé à la menthe."; $t=Jusqua {(Rep) -match '^Oublier'} 15; Etat $t; [void](Jusqua {(Statut) -match '^Dites .*oui'} 8); Start-Sleep 1
  Dire 'Oui.'; $t=Jusqua {(Rep) -match 'est oubli'} 15; Etat $t; "fiche : $(([IO.File]::ReadAllText($fi)) -replace '\s+',' ')" }
 if($Cas -match 'yeux'){ Add-Type -AssemblyName System.Speech; $trace="$Donnees\clics.txt"; [IO.File]::WriteAllText($trace,'')
  $ff=Start-Process powershell "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$PSScriptRoot\fausse-fenetre.ps1`" -Trace `"$trace`"" -PassThru; Start-Sleep 3
  try{
   Dire 'Nova, regarde mon écran et dis-moi le numéro du dossier.'; $t=Jusqua {(Rep) -match '4\s?907'} 40; Etat $t; [void](Jusqua {(Statut) -match 'coute'} 25); Start-Sleep -Milliseconds 300
   Dire 'Clique sur Enregistrer.'; $t=Jusqua {[IO.File]::ReadAllText($trace) -match 'clic'} 45; "clic fait, sans redire Nova : $($t -ge 0) ($t s)"; $t=Jusqua {(Statut) -match 'coute'} 40; Etat $t; Start-Sleep -Milliseconds 300
   Dire 'Merci.'; [void](Jusqua {(Statut) -match 'Dites'} 12); Start-Sleep 1; Dire 'Nova, arrête de regarder.'; $t=Jusqua {(Rep) -match 'ne regardais pas'} 15; Etat $t; "yeux fermes par merci : $($t -ge 0)"; $p.Refresh(); "memoire du pion apres : $([int]($p.WorkingSet64/1MB)) Mo, dont prives $([int]($p.PrivateMemorySize64/1MB)) Mo"
   [void](Jusqua {(Statut) -match 'pour continuer|Dites'} 18); Start-Sleep 1; Dire 'Nova, prends une photo.'; $t=Jusqua {(Rep) -match 'pas acc.s . la cam'} 15; Etat $t
  } finally { if(!$ff.HasExited){ Stop-Process -Id $ff.Id } } }
 if($Cas -match 'mains'){ Add-Type -AssemblyName System.Speech; $trace="$Donnees\clics.txt"; [IO.File]::WriteAllText("$trace.texte",'')   # sans internet ; rien ne s'ouvre pour de vrai
  Add-Type -Path "$PSScriptRoot\FausseCase.cs" -ReferencedAssemblies System.Windows.Forms,System.Drawing -OutputAssembly "$Donnees\FausseCase.exe" -OutputType WindowsApplication; $ff=Start-Process "$Donnees\FausseCase.exe" "`"$trace.texte`"" -PassThru; Start-Sleep 2
  try{
   Dire 'Nova, tape bonjour tout le monde.'; $t=Jusqua {[IO.File]::ReadAllText("$trace.texte") -match 'monde'} 20; "tape ($t s) : $([IO.File]::ReadAllText("$trace.texte"))"; Etat $t; [void](Jusqua {(Statut) -match 'pour continuer|Dites'} 18); Start-Sleep 1
   if($Cas -match 'frappe'){ return }
   Dire 'Nova, qui es-tu ?'; $t=Jusqua {(Statut) -match 'locale' -and (Rep) -match 'Nova' -and [V]::Boutons((Bulle)) -match 'Copier'} 40; Etat $t; [void](Jusqua {(Statut) -match 'pour continuer|Dites'} 25); Start-Sleep 1
   Dire "Nova, qu'est-ce qu'il y a dans mes documents ?"; $t=Jusqua {(Rep) -match 'Dans Documents, il y a'} 30; "liste des documents ($t s) : $($t -ge 0)"; [void](Jusqua {(Statut) -match 'pour continuer|Dites'} 40); Start-Sleep 1
   Dire 'Nova, mets de la musique.'; $t=Jusqua {(Rep) -match 'ouvre |aucune musique'} 20; "musique ($t s) : $((Rep) -match 'ouvre ') ; journal : $(@(Select-String 'essai : ouvre' "$Donnees\journal.txt").Count)"
   $p.Refresh(); "memoire du pion apres : $([int]($p.WorkingSet64/1MB)) Mo"
  } finally { if(!$ff.HasExited){ Stop-Process -Id $ff.Id } } }
 if($Cas -match 'choix'){ Add-Type -AssemblyName System.Speech   # sans internet
  "memoire libre : $([int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)) Mo"
  Dire 'Nova, réfléchis bien, combien font dix-sept fois vingt-trois ?'; $t=Jusqua {(Rep) -match 'version pr.cise, comptez'} 15; Etat $t; $t=Jusqua {[V]::Boutons((Bulle)) -match 'Copier'} 60; Etat $t }
 if($Cas -match 'anticipe'){ Add-Type -AssemblyName System.Speech   # sans internet
  Dire 'Nova, explique-moi en deux phrases pourquoi la mer est salée et pourquoi ce sel ne part pas.'; $w=[Diagnostics.Stopwatch]::StartNew(); $d=Jusqua {(Statut) -match 'locale' -and (Rep).Length -gt 5 -and (Rep) -notmatch 'internet|J.accompagne|comptez'} 70; [void](Jusqua {[V]::Boutons((Bulle)) -match 'Copier'} 45); "apres la question : premiers mots {0:N1} s, reponse complete {1:N1} s" -f $d,$w.Elapsed.TotalSeconds; Etat 0
  [void](Jusqua {(Statut) -match "coute"} 15); Start-Sleep -Milliseconds 400; Dire "Et pourquoi les lacs ne sont-ils pas salés ?"; $w.Restart(); $d=Jusqua {(Statut) -match "locale" -and (Rep).Length -gt 5 -and (Rep) -notmatch "internet|La mer est|comptez"} 40; "question suivante : premiers mots {0:N1} s" -f $d; [void](Jusqua {[V]::Boutons((Bulle)) -match "Copier"} 30); Etat 0 }
 if($Cas -match 'matin'){ $t=Jusqua {(Rep) -match '^Bonjour|^Bonsoir'} 15; Etat $t; "boutons : $([V]::Boutons((Bulle)))"; Start-Sleep 2; "note comme vu : $([bool](Select-String 'matinvu=\d{4}' "$Donnees\reglages.txt"))"
  Stop-Process -Id $p.Id; Start-Sleep 1; $p=Start-Process $Exe -PassThru; Start-Sleep 14; "pas deux fois le meme jour : $((Bulle) -eq $z)" }
 if($Cas -match 'pause'){ Add-Type -AssemblyName System.Speech; function Entendus { if(Test-Path "$Donnees\journal.txt"){ @(Select-String 'entendu \[(.*)\]' "$Donnees\journal.txt" -ErrorAction SilentlyContinue | ForEach-Object { $_.Matches[0].Groups[1].Value }) } }
  Dire 'Nova, explique-moi en une phrase la différence entre'; Start-Sleep -Milliseconds 1300; Dire 'un virus et une bactérie.'; $t=Jusqua {(Entendus).Count -ge 1} 15; "phrase avec une pause ($t s) : $(@(Entendus)[0])"; [void](Jusqua {(Statut) -match 'fl.chit|^Claude'} 10); [void](Jusqua {(Statut) -match 'coute'} 40); Start-Sleep -Milliseconds 300
  Dire 'Donne-moi une idée de repas pour ce soir.'; [void](Jusqua {(Entendus).Count -ge 2} 10); Dire 'Mais sans viande et sans fromage.'; $t=Jusqua {(Entendus).Count -ge 3} 15; "ajout ($t s) : $(@(Entendus)[-1])"; $t=Jusqua {(Statut) -match 'coute'} 40; Etat $t }
 if($Cas -match 'ouinon'){ Add-Type -AssemblyName System.Speech   # sur des rappels fictifs, dans les donnees d'essai
  Dire "Nova, rappelle-moi demain à huit heures d'appeler Paul."; $t=Jusqua {(Rep) -match 'not'} 15; Etat $t; [void](Jusqua {(Statut) -match 'pour continuer|Dites'} 18); Start-Sleep 1
  Dire 'Nova, supprime mes rappels.'; $t=Jusqua {(Rep) -match '^Supprimer v'} 15; Etat $t; [void](Jusqua {(Statut) -match '^Dites .*oui'} 8); Start-Sleep 1
  Dire 'Il fait beau.'; Start-Sleep 4; "une autre phrase ne vaut pas un oui : $((Rep) -match '^Supprimer v')"
  Dire 'Non.'; $t=Jusqua {(Rep) -match 'ne fais rien'} 8; Etat $t; "non : $($t -ge 0)"; [void](Jusqua {(Statut) -match 'pour continuer|Dites'} 18); Start-Sleep 1
  Dire 'Nova, supprime mes rappels.'; $t=Jusqua {(Rep) -match '^Supprimer v'} 15; "le rappel est toujours la : $($t -ge 0)"; [void](Jusqua {(Statut) -match '^Dites .*oui'} 8); Start-Sleep 1
  Dire 'Oui.'; $t=Jusqua {(Rep) -match 'Rappels supprim'} 8; Etat $t; "oui, sans clic : $($t -ge 0)" }
 if($Cas -match 'voixpiper'){ Add-Type -AssemblyName System.Speech; $pi={ Get-Process piper -ErrorAction SilentlyContinue | Where-Object { $_.StartTime -gt $p.StartTime } }   # avec -VoixHaute 1
  Dire 'Nova, quelle heure est-il ?'; $t=Jusqua {(Rep) -match 'Il est'} 12; Etat $t; $u=Jusqua {(Statut) -match 'coute'} 20; "Piper parle : $([bool](& $pi)) ($([int]((& $pi).WorkingSet64/1MB)) Mo) ; ecoute la suite apres avoir parle : $($u -ge 0) ($u s)"
  Start-Sleep -Milliseconds 300; Dire 'Explique en trois phrases comment pousse un arbre.'; [void](Jusqua {[V]::Boutons((Bulle)) -match 'Copier'} 40); Start-Sleep 1; & $pi | Stop-Process -Force -Confirm:$false; $u=Jusqua {(Statut) -match 'coute'} 50; "moteur de voix tue en pleine lecture : la conversation continue $($u -ge 0) ($u s)"; Etat $u }
 if($Cas -match 'accord'){ Add-Type -AssemblyName System.Speech
  Dire "Nova, crée le fichier essai sur le bureau."; $t=Jusqua {[V]::Boutons((Bulle)) -match 'Autoriser'} 40; Etat $t; [void](Jusqua {(Statut) -match '^Dites .*oui'} 8); Start-Sleep 1; Dire 'Peut-être plus tard.'; Start-Sleep 4; "une phrase floue n'autorise rien : $([V]::Boutons((Bulle)) -match 'Autoriser')"; Dire 'Non.'; $t=Jusqua {(Rep) -match 'refus' -or (Statut) -match 'refus|fl.chit' -or [V]::Boutons((Bulle)) -notmatch 'Autoriser'} 8; "non, a la voix, refuse l'action de Claude : $($t -ge 0)"; Etat $t }
}finally{
 [N]::Regler(0,$volume); if(!$p.HasExited){ taskkill /T /F /PID $p.Id | Out-Null }
 "volume remis : $([N]::Lire(0)) ; micro : $micro % avant, $([N]::Lire(1)) % apres ; journal : $(if(Test-Path "$Donnees\journal.txt"){Get-Content "$Donnees\journal.txt" -Encoding UTF8}else{'vide'})"
 if([N]::Lire(1) -ne $micro){ [N]::Regler(1,$micro) }; Remove-Item $Donnees -Recurse -Force -Confirm:$false
}
