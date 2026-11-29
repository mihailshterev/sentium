namespace Sentium.Setup.Install;

/// <param name="Reachable">The portal answered over HTTPS with a certificate from the installation's own CA.</param>
/// <param name="Url">Where to open the portal.</param>
/// <param name="Detail">What is still missing, for the wizard to show.</param>
internal sealed record Readiness(bool Reachable, string Url, string Detail);
