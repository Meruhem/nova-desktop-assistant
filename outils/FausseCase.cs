using System;using System.IO;using System.Drawing;using System.Runtime.InteropServices;using System.Windows.Forms;
// Fausse fenetre avec une case de texte, pour essayer la frappe de Nova. Elle ecrit ce qu'elle recoit dans le fichier donne.
static class FausseCase{
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();[DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,IntPtr p);[DllImport("user32.dll")] static extern bool AttachThreadInput(uint a,uint b,bool c);[DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);[DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [STAThread] static void Main(string[] a){
  var f=new Form{Text="Essai Nova - case",StartPosition=FormStartPosition.Manual,Location=new Point(80,80),Size=new Size(700,200),TopMost=true};
  var c=new TextBox{Location=new Point(30,40),Width=600,AccessibleName="Notes"};var h=new Timer{Interval=300};h.Tick+=(s,e)=>{try{File.WriteAllText(a[0],c.Text);}catch(IOException){}};h.Start();f.Controls.Add(c);
  f.Shown+=(s,e)=>{uint x=GetWindowThreadProcessId(GetForegroundWindow(),IntPtr.Zero),m=GetCurrentThreadId();AttachThreadInput(m,x,true);SetForegroundWindow(f.Handle);AttachThreadInput(m,x,false);f.Activate();c.Focus();};
  Application.Run(f);}
}
