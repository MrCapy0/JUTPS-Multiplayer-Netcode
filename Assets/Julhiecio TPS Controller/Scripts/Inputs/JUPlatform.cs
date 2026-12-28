namespace JUTPS
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public static partial class JUPlatform
    {
        public static bool IsMobileControls { get; internal set; }
    }
}
