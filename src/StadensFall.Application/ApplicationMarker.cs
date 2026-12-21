namespace StadensFall.Application;

/// <summary>Marker type identifying the Application assembly; also used by the architecture test.</summary>
public static class ApplicationMarker
{
    /// <summary>Returns the name of the Core assembly this layer builds on.</summary>
    public static string CoreAssemblyName => Core.CoreMarker.AssemblyName;
}