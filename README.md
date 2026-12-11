# Folderlock

A Windows desktop prototype for encrypted folder vaults and existing-folder
protection, built with C# and .NET 10.

The application source, full usage guide, and test instructions are in
[Folderlock/](Folderlock/README.md). Start the app with `Start-Folderlock.cmd`,
or run the executable tests with:

```powershell
dotnet run --project Folderlock/Tests/Folderlock.Tests.csproj
```

This is a development prototype, not audited production security software. Use
disposable files and independent backups; see the full documentation for
limitations and recovery guidance.
