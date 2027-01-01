using System.Runtime.InteropServices;

namespace TroutUlator.App.Services;

internal static unsafe partial class WindowsKeyboard
{
    /// <summary>The accessibility setting "Underline access keys when available".</summary>
    public static bool AlwaysUnderlinesAccessKeys
    {
        get
        {
            int on = 0;
            return SystemParametersInfoW(0x100A, 0, &on, 0) != 0 && on != 0; // SPI_GETKEYBOARDCUES
        }
    }

    [LibraryImport("user32.dll")]
    private static partial int SystemParametersInfoW(uint action, uint parameter, void* value, uint flags);
}
