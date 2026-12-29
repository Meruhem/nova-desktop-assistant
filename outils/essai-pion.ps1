param([string]$Exe,[ValidateSet('absent','local','claude','repos','relecture','internet','ferme','fichier')][string]$Cas)
# Pilote le vrai pion et lit ce qu'il affiche. Refuse de tourner si l'utilisateur a deja des donnees Jarvis.
Add-Type @'
using System;using System.Text;using System.Runtime.InteropServices;
public static class V{
 public delegate bool E(IntPtr h,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumWindows(E e,IntPtr l);
 [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p,E e,IntPtr l);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,StringBuilder l,uint f,uint t,out IntPtr r);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,string l,uint f,uint t,out IntPtr r);
 public static string Txt(IntPtr h){var s=new StringBuilder(8000);IntPtr r;SendMessageTimeout(h,0xD,(IntPtr)8000,s,2,1000,out r);return s.ToString();}
 public static void Mettre(IntPtr h,string t){IntPtr r;SendMessageTimeout(h,0xC,IntPtr.Zero,t,2,1000,out r);}
 public static IntPtr Fen(uint pid,string t){IntPtr r=IntPtr.Zero;EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p);if(p==pid&&IsWindowVisible(h)&&Txt(h)==t){r=h;return false;}return true;},IntPtr.Zero);return r;}
 public static IntPtr Enf(IntPtr w,string cls,string t){IntPtr r=IntPtr.Zero;EnumChildWindows(w,(h,l)=>{var s=new StringBuilder(200);GetClassName(h,s,200);if(IsWindowVisible(h)&&s.ToString().ToUpper().Contains(cls)&&(string.IsNullOrEmpty(t)||Txt(h)==t)){r=h;return false;}return true;},IntPtr.Zero);return r;}
 public static IntPtr Menu(uint pid){IntPtr r=IntPtr.Zero;EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p);if(p==pid&&IsWindowVisible(h)&&Enf(h,"","Jarvis")==IntPtr.Zero){var t=Txt(h);if(t!="Jarvis"&&t!="Jarvis - dialogue"){r=h;return false;}}return true;},IntPtr.Zero);return r;}
 public static string Boutons(IntPtr w){var o=new StringBuilder();EnumChildWindows(w,(h,l)=>{var s=new StringBuilder(200);GetClassName(h,s,200);var t=Txt(h);if(IsWindowVisible(h)&&s.ToString().ToUpper().Contains(".BUTTON.")&&t!="Parler"&&t.Length>1)o.Append("["+t+"] ");return true;},IntPtr.Zero);return o.ToString();}
}
'@
$z=[IntPtr]::Zero; $d="$env:TEMP\jarvis-pion-essai"; $env:JARVIS_PION_DONNEES=$d   # donnees a part : celles de l'utilisateur ne sont pas touchees
if(Test-Path "$d\reglages.txt"){ throw 'des donnees Jarvis existent deja : essai annule' }
if(Get-Process Jarvis -ErrorAction SilentlyContinue){ throw 'Jarvis tourne deja' }
New-Item -ItemType Directory -Force $d | Out-Null; Remove-Item "$d\journal.txt" -ErrorAction SilentlyContinue
$r="vu=1`r`nvoix=0`r`ncontinu=0`r`n"
if($Cas -eq 'claude'){ $faux=Join-Path $env:TEMP 'faux-claude.exe'; Remove-Item $faux -ErrorAction SilentlyContinue; Add-Type -TypeDefinition 'static class FauxClaude{static int Main(){System.Console.Error.WriteLine("panne simulee");return 1;}}' -OutputAssembly $faux -OutputType ConsoleApplication; $r+="claude=$faux`r`n" } elseif($Cas -ne 'internet'){ $r+="sonde=absent.invalid`r`n" }
[IO.File]::WriteAllText("$d\reglages.txt",$r)
$p=Start-Process $Exe -PassThru
function Bulle { [V]::Fen($p.Id,'Nova - dialogue') }
function Statut { [V]::Txt([V]::Enf((Bulle),'STATIC','')) }
function Rep { $h=[V]::Enf((Bulle),'RICHEDIT',''); if($h -eq $z){''}else{[V]::Txt($h)} }
function Boutons { [V]::Boutons((Bulle)) }
function Demande($q){ $e=[V]::Enf((Bulle),'.EDIT.',''); [V]::Mettre($e,$q); [void][V]::PostMessage($e,0x100,[IntPtr]13,[IntPtr]0x1C0001) }
function Clic($t){ $h=[V]::Enf((Bulle),'.BUTTON.',$t); if($h -eq $z){"bouton absent : $t"}else{[void][V]::PostMessage($h,0xF5,$z,$z)} }
function Jusqua([scriptblock]$c,[int]$s){ $w=[Diagnostics.Stopwatch]::StartNew(); while($w.Elapsed.TotalSeconds -lt $s){ if(& $c){return [Math]::Round($w.Elapsed.TotalSeconds,1)}; Start-Sleep -Milliseconds 60 }; return -1 }
function Fini { $b=Boutons; $b -and $b -notmatch 'Arr.ter' }
function Mesure($nom,$sec){ $p.Refresh(); $m=@(Get-Process llama-server -ErrorAction SilentlyContinue); $a=$p.TotalProcessorTime.TotalSeconds; $c=($m|ForEach-Object{$_.TotalProcessorTime.TotalSeconds}|Measure-Object -Sum).Sum; Start-Sleep $sec; $p.Refresh(); $m|ForEach-Object{$_.Refresh()}
 'MESURE {0} : pion {1:N1} % d''un coeur, {2:N0} Mo ; moteur {3:N0} % d''un coeur, {4:N0} Mo prives, {5:N0} Mo physiques ; carte {6} Mo' -f $nom,(($p.TotalProcessorTime.TotalSeconds-$a)/$sec*100),($p.WorkingSet64/1MB),((($m|ForEach-Object{$_.TotalProcessorTime.TotalSeconds}|Measure-Object -Sum).Sum-$c)/$sec*100),(($m|Measure-Object PrivateMemorySize64 -Sum).Sum/1MB),(($m|Measure-Object WorkingSet64 -Sum).Sum/1MB),(& "$env:WINDIR\System32\nvidia-smi.exe" --query-gpu=memory.used --format=csv,noheader,nounits) }
function Etat($nom){ "$nom -> [$(Statut)] $(Rep) $(Boutons)" }
try{
 Start-Sleep 2; $pion=[V]::Fen($p.Id,'Nova'); [void][V]::PostMessage($pion,0x312,[IntPtr]1,$z); [void](Jusqua {(Bulle) -ne $z} 5); Start-Sleep 1
 if($Cas -eq 'absent'){ Demande 'Quelle est la capitale du Japon ?'; $t=Jusqua {(Rep) -match 'install'} 12; Etat "sans IA locale ($t s)"; Demande 'quel jour sommes-nous'; Start-Sleep 1; Etat 'commande' }
 if($Cas -eq 'fichier'){ Demande 'cherche le fichier jarvis-pion'; $t=Jusqua {(Statut) -eq 'Nova' -and (Rep) -match 'trouv|Voici|chou'} 30; Etat "recherche ($t s)" }
 if($Cas -eq 'ferme'){ Demande 'Bonjour, qui es-tu ?'; [void](Jusqua {Fini} 60); [void][V]::PostMessage((Bulle),0x10,$z,$z); $t=Jusqua {-not (Get-Process llama-server -ErrorAction SilentlyContinue)} 135; "moteur arrete $t s apres la fermeture"; Mesure 'vrai repos, fenetre fermee' 6 }
 if($Cas -eq 'internet'){ Demande 'Quelle est la capitale du Japon ?'; $t=Jusqua {(Boutons) -match 'Copier'} 60; Etat "avec internet ($t s)"; "moteur local lance : $([bool](Get-Process llama-server -ErrorAction SilentlyContinue))" }
 if($Cas -eq 'claude'){ Demande 'Quelle est la capitale du Japon ?'; $t=Jusqua {Fini} 60; Etat "Claude en panne ($t s)" }
 if($Cas -eq 'local'){
  Demande 'Quelle est la capitale du Japon ?'; [void](Jusqua {(Boutons) -match 'Arr.ter'} 10); Etat 'demarrage'; $t=Jusqua {Fini} 60; Etat "reponse a froid ($t s)"
  Demande 'Explique la photosynthèse en cinq phrases.'; [void](Jusqua {(Statut) -match 'locale' -and (Rep).Length -gt 40 -and (Rep) -notmatch 'chis'} 20); $a=(Rep).Length; Start-Sleep -Milliseconds 500; "au fur et a mesure : $a puis $((Rep).Length) caracteres"; Mesure 'reponse locale' 2; [void](Jusqua {Fini} 40)
  Demande 'Raconte une longue histoire de pirates.'; [void](Jusqua {(Statut) -match 'locale' -and (Rep).Length -gt 60 -and (Rep) -notmatch 'chis'} 20); Clic ([string][char]0x41+'rr'+[char]0xEA+'ter'); Start-Sleep -Milliseconds 700; $a=Rep; Start-Sleep 2; "arreter : texte fige $((Rep) -eq $a)"; Etat 'arrete'
  Demande 'Raconte une longue histoire de dragons.'; Start-Sleep -Milliseconds 1200; Demande 'Combien font 2 plus 2 ?'; [void](Jusqua {Fini} 30); Start-Sleep 1; Etat 'nouvelle question pendant une reponse'
  Demande 'quel jour sommes-nous'; Start-Sleep 1; Etat 'commande'
 }
 if($Cas -eq 'relecture'){
  function Verdict($nom,$ok){ "$(if($ok){'ok  '}else{'KO  '}) $nom" }
  $menu={ [void][V]::PostMessage($pion,0x7B,$pion,[IntPtr](-1)); Start-Sleep -Milliseconds 500; $m=[V]::Menu($p.Id); 1..3|ForEach-Object{[void][V]::PostMessage($m,0x100,[IntPtr]0x28,[IntPtr]0x1500001);Start-Sleep -Milliseconds 60}; [void][V]::PostMessage($m,0x100,[IntPtr]13,[IntPtr]0x1C0001); Start-Sleep -Milliseconds 400 }
  $enCours={ (Statut) -match 'locale' -and (Rep).Length -gt 60 -and (Rep) -notmatch 'chis|marre' }
  Demande 'Explique la photosynthèse en dix phrases.'; [void](Jusqua $enCours 40); [void][V]::PostMessage($pion,0x312,[IntPtr]1,$z); Start-Sleep -Milliseconds 700; $a=Rep; Start-Sleep 4; Etat 'parler pendant une reponse'; Verdict 'parler arrete la reponse en cours' ((Statut) -notmatch 'locale' -and (Rep) -eq $a -and (Boutons) -notmatch 'Arr.ter')
  Demande 'Explique la gravité en dix phrases.'; [void](Jusqua $enCours 40); & $menu; Start-Sleep 4; Etat 'mes rappels pendant une reponse'; Verdict 'le menu arrete la reponse en cours' ((Rep) -match 'aucun rappel' -and (Rep).Length -lt 60)
  Demande 'Quelle est la capitale du Japon ?'; [void](Jusqua {Fini} 40); Start-Sleep -Milliseconds 500; $a=Rep; Clic ('Redemander '+[char]0xE0+' Claude'); Start-Sleep 5; Etat 'redemander sans internet'; Verdict 'la reponse locale est gardee' ((Rep) -eq $a -and (Boutons) -match 'Redemander' -and (Statut) -match 'injoignable')
 }
 if($Cas -eq 'repos'){ Mesure 'repos avant' 3; Demande 'Bonjour, qui es-tu ?'; $t=Jusqua {Fini} 60; Etat "reponse ($t s)"; Mesure 'modele charge, en attente' 3; $t=Jusqua {-not (Get-Process llama-server -ErrorAction SilentlyContinue)} 135; "moteur arrete apres $([Math]::Round($t+3)) s"; Mesure 'repos apres' 5 }
}finally{ if(!$p.HasExited){$p.Kill();$p.WaitForExit()}; Start-Sleep 1; "moteurs restants : $(@(Get-Process llama-server -ErrorAction SilentlyContinue).Count)"; "journal : $(if(Test-Path "$d\journal.txt"){Get-Content "$d\journal.txt" -Encoding UTF8}else{'vide'})"; Remove-Item "$d\reglages.txt","$d\rappels.txt","$d\journal.txt" -ErrorAction SilentlyContinue }
