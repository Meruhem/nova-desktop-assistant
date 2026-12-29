param([string]$Trace)
# Fausse fenetre pour essayer les yeux de Nova : rien d'autre n'est regarde ni touche pendant un essai.
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$f=New-Object Windows.Forms.Form; $f.Text='Essai Nova - fiche'; $f.StartPosition='Manual'; $f.Location='80,80'; $f.Size='900,500'; $f.TopMost=$true; $f.BackColor='White'; $f.Font=New-Object Drawing.Font 'Segoe UI',12
$t=New-Object Windows.Forms.Label; $t.Text='Dossier numéro 4907, livre en retard de 17 jours'; $t.AutoSize=$true; $t.Location='30,40'; $b=New-Object Windows.Forms.Button; $b.Text='Enregistrer'; $b.Size='160,45'; $b.Location='30,120'
$b.Add_Click({ [IO.File]::AppendAllText($Trace,"clic "); $t.Text='Fiche enregistrée' }); $f.Controls.AddRange(@($t,$b)); $f.Add_Shown({ $f.Activate() }); [void]$f.ShowDialog()
