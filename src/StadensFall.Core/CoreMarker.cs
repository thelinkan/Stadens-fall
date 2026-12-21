namespace StadensFall.Core;

/// <summary>Marker type identifying the Core assembly; also used by the architecture test.</summary>
public static class CoreMarker
{
    /// <summary>Returns the assembly name that identifies Game_Core.</summary>
    public static string AssemblyName => typeof(CoreMarker).Assembly.GetName().Name!;
}