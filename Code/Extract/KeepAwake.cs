using System.Runtime.InteropServices;

namespace SpireExtractor.Extract;

internal static class KeepAwake {
    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint esFlags);

    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;

    public static void On() {
        if (OperatingSystem.IsWindows())
            SetThreadExecutionState(EsContinuous | EsSystemRequired | EsDisplayRequired);
    }

    public static void Off() {
        if (OperatingSystem.IsWindows())
            SetThreadExecutionState(EsContinuous);
    }
}
