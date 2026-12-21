using Godot;
using StadensFall.Core;

namespace StadensFall.Presentation;

/// <summary>Minimal host scene script (task 1.4). Calls Core to prove the .NET reference works.</summary>
public partial class Main : Control
{
    public override void _Ready()
    {
        var coreName = CoreMarker.AssemblyName;
        GetNode<Label>("Label").Text = $"Stadens fall ({coreName})";
        GD.Print($"StadensFall.Godot: Core assembly = {coreName}");

        // Headless/automated runs pass "--quit-after-ready" after "--" to exit once the scene has run.
        if (OS.GetCmdlineUserArgs().Contains("--quit-after-ready"))
        {
            GetTree().Quit();
        }
    }
}

