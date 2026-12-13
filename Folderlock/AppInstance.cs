using System;
using System.Security.Principal;
using System.Threading;

namespace Folderlock;

internal sealed class AppInstance : IDisposable
{
    private readonly Mutex mutex;
    private AppInstance(Mutex mutex) => this.mutex = mutex;
    internal static AppInstance? TryAcquire(string suffix = "")
    {
        using var user = WindowsIdentity.GetCurrent();
        var mutex = new Mutex(false, @"Local\Folderlock-v2-" + user.User!.Value + suffix);
        try
        {
            bool acquired;
            try { acquired = mutex.WaitOne(0); }
            catch (AbandonedMutexException) { acquired = true; }
            if (acquired) return new AppInstance(mutex);
            mutex.Dispose(); return null;
        }
        catch { mutex.Dispose(); throw; }
    }
    public void Dispose() { mutex.ReleaseMutex(); mutex.Dispose(); }
}
