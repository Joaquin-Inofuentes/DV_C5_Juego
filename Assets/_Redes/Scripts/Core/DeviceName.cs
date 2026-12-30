using System.Runtime.InteropServices;

namespace Redes.Core
{
    /// <summary>Con que nombre se presenta cada uno: el fabricante y modelo de su telefono o computadora.</summary>
    public static class DeviceName
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern string TabletDeviceName();
#else
        private static string TabletDeviceName() => "PC";
#endif
        public static string Value
        {
            get
            {
                string name = MatchSetup.CleanName(RedesLog.ReadArgument("-nombre") ?? TabletDeviceName());
                return name.Length > 0 ? name : "PC";
            }
        }
    }
}
