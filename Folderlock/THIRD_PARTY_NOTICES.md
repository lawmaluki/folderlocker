# Third-party components

Windows Hello integration uses **DSInternals.Win32.WebAuthn 3.4.0**, an MIT-licensed
wrapper around Windows' WebAuthn API. It is called locally for platform
authentication and PRF output. This app does not use its Microsoft cloud-account
authentication features. Windows controls the PIN and biometric interaction.

The resolved package dependencies for this build are:

| Component | Version | License |
| --- | --- | --- |
| DSInternals.Win32.WebAuthn | 3.4.0 | MIT |
| NSec.Cryptography | 25.4.0 | MIT, with third-party notices |
| libsodium | 1.0.20.1 | ISC |
| Microsoft.Bcl.Memory | 10.0.5 | MIT |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.0 | MIT |
| Microsoft.Extensions.Logging.Abstractions | 10.0.0 | MIT |
| Microsoft.Identity.Client | 4.82.1 | MIT |
| Microsoft.IdentityModel.Abstractions | 8.15.0 | MIT |
| Microsoft.IdentityModel.JsonWebTokens | 8.15.0 | MIT |
| Microsoft.IdentityModel.Logging | 8.15.0 | MIT |
| Microsoft.IdentityModel.Tokens | 8.15.0 | MIT |
| Microsoft.NET.ILLink.Tasks | 10.0.8 | MIT; build tooling |
| System.Formats.Cbor | 10.0.16 | MIT, with third-party notices |
| System.IdentityModel.Tokens.Jwt | 8.15.0 | MIT |

License texts and notices are retained in [ThirdParty/](ThirdParty/) and copied
with the app. .NET runtime redistribution notices are also collected separately
by the installer builder. The app uses the existing .NET encryption primitives;
the added dependency supplies Windows authentication interop. The direct CBOR
reference keeps the transitive parser at the patched version used by this build.

Sources: [WebAuthn wrapper](https://github.com/MichaelGrafnetter/webauthn-interop),
[Microsoft authentication library](https://github.com/AzureAD/microsoft-authentication-library-for-dotnet),
and the restored NuGet package license metadata and notice files.
