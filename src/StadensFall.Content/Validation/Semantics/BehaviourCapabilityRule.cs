using StadensFall.Content.Behaviour;
using StadensFall.Content.Diagnostics;
using StadensFall.Content.Manifest;

namespace StadensFall.Content.Validation.Semantics;

/// <summary>
/// A typed behaviour whose engine capability is not listed in the manifest's <c>required_capabilities</c> is an error (task 2.8 deferral, contracts 2.4): the
/// package would use a mechanic without declaring that it needs it, so an engine without that mechanic could not refuse it up front (R17.3).
/// The rule works on a registered <see cref="BehaviourTypeDescriptor"/>. Content that uses behaviours calls it once a definition kind that carries behaviours exists.
/// </summary>
public static class BehaviourCapabilityRule
{
    public static Diagnostic? Check(PackageManifest manifest, BehaviourTypeDescriptor descriptor, DiagnosticLocation where)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(descriptor);
        if (descriptor.RequiredCapability is not { } capability || manifest.RequiredCapabilities.Any(c => c.Id == capability))
        {
            return null;
        }

        return Diagnostic.Create(
            DiagnosticCodes.DepBehaviourCapabilityNotDeclared,
            $"The {descriptor.Category.ToString().ToLowerInvariant()} '{descriptor.TypeName}' needs the capability '{capability}', which package '{manifest.PackageId}' does not list in required_capabilities.",
            where);
    }
}
