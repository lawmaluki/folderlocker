try
{
    if (args.Length == 3 && args[0] == "--request-client")
        return Folderlock.InstanceRequests.Send(Folderlock.LaunchRequest.Parse(new[] { "--open", args[2] }), args[1]).GetAwaiter().GetResult() ? 0 : 1;
    if (args.Length == 1 && args[0] == "--explorer-tests") { Folderlock.Tests.ExplorerTests.Run(); return 0; }
    if (args.Length == 1 && args[0] == "--stream-tests") { Folderlock.Tests.StreamTests.Run(); return 0; }
    if (args.Length == 1 && args[0] == "--removal-tests") { Folderlock.Tests.RemovalTests.Run(); return 0; }
    if (args.Length == 1 && args[0] == "--status-tests") { Folderlock.Tests.StatusIndicatorTests.Run(); return 0; }
    if (args.Length == 1 && args[0] == "--hello-tests") { Folderlock.Tests.HelloTests.Run(); return 0; }
    if (args.Length == 1 && args[0] == "--recovery-tests") { Folderlock.Tests.RecoveryTests.Run(); return 0; }
    Folderlock.Tests.CoreTests.Run();
    Folderlock.Tests.ProtectedFolderTests.Run();
    Folderlock.Tests.SecurityTests.Run();
    Folderlock.Tests.ExplorerTests.Run();
    Folderlock.Tests.StatusIndicatorTests.Run();
    Folderlock.Tests.HelloTests.Run();
    Folderlock.Tests.RecoveryTests.Run();
    Folderlock.Tests.StreamTests.Run();
    Folderlock.Tests.RemovalTests.Run();
    return 0;
}
catch (System.Exception error)
{
    System.Console.Error.WriteLine(error);
    return 1;
}
