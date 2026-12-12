try
{
    Folderlock.Tests.CoreTests.Run();
    Folderlock.Tests.ProtectedFolderTests.Run();
    return 0;
}
catch (System.Exception error)
{
    System.Console.Error.WriteLine(error);
    return 1;
}
