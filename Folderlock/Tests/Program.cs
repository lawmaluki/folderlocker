try
{
    Folderlock.Tests.CoreTests.Run();
    Folderlock.Tests.ProtectedFolderTests.Run();
    Folderlock.Tests.SecurityTests.Run();
    return 0;
}
catch (System.Exception error)
{
    System.Console.Error.WriteLine(error);
    return 1;
}
