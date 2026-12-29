using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PionJarvis
{
    /// <summary>Programmes lies au pion : s'il s'arrete, meme brutalement, Windows les arrete aussi.</summary>
    static class Lies
    {
        static IntPtr groupe; static readonly object verrou = new object();

        public static void Attacher(Process p)
        {
            try
            {
                lock (verrou) if (groupe == IntPtr.Zero)
                {
                    groupe = CreateJobObject(IntPtr.Zero, null);
                    var i = new LIMITES(); i.Base.LimitFlags = 0x2000;   // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                    if (!SetInformationJobObject(groupe, 9, ref i, Marshal.SizeOf(typeof(LIMITES)))) Stock.Journal("SetInformationJobObject " + Marshal.GetLastWin32Error());
                }
                if (!AssignProcessToJobObject(groupe, p.Handle)) Stock.Journal("AssignProcessToJobObject " + Marshal.GetLastWin32Error());
            }
            catch (Exception e) { Stock.Journal(e); }
        }

        [StructLayout(LayoutKind.Sequential)] struct BASE { public long ParProcessus, ParGroupe; public uint LimitFlags; public UIntPtr Min, Max; public uint Actifs; public UIntPtr Affinite; public uint Priorite, Ordre; }
        [StructLayout(LayoutKind.Sequential)] struct COMPTEURS { public ulong A, B, C, D, E, F; }
        [StructLayout(LayoutKind.Sequential)] struct LIMITES { public BASE Base; public COMPTEURS Io; public UIntPtr M1, M2, M3, M4; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateJobObject(IntPtr a, string n);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr j, int c, ref LIMITES i, int t);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
    }
}
