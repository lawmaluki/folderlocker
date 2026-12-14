using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace Folderlock;

internal sealed class InstanceRequests : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly NamedPipeServerStream server;
    private readonly Task worker;
    private int disposed;
    internal static string PipeName
    {
        get
        {
            using var user = WindowsIdentity.GetCurrent();
            using var process = Process.GetCurrentProcess();
            return "Folderlock-requests-v1-" + user.User!.Value + "-" + process.SessionId;
        }
    }
    internal InstanceRequests(Func<LaunchRequest, bool> receive, string? name = null)
    {
        server = new NamedPipeServerStream(name ?? PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | PipeOptions.FirstPipeInstance);
        worker = Listen(receive);
    }
    private async Task Listen(Func<LaunchRequest, bool> receive)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await server.WaitForConnectionAsync(stop.Token).ConfigureAwait(false);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(3));
                byte[] header = new byte[4];
                await server.ReadExactlyAsync(header, timeout.Token).ConfigureAwait(false);
                int length = BinaryPrimitives.ReadInt32LittleEndian(header);
                if (length <= 0 || length > LaunchRequest.MaximumBytes) throw new InvalidDataException("Invalid request size.");
                byte[] body = new byte[length];
                await server.ReadExactlyAsync(body, timeout.Token).ConfigureAwait(false);
                bool accepted = receive(LaunchRequest.Decode(body));
                await server.WriteAsync(new byte[] { accepted ? (byte)1 : (byte)0 }, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or OperationCanceledException or ArgumentException or System.Text.Json.JsonException)
            { /* Reject malformed/disconnected requests. A request never supplies credentials. */ }
            finally { if (server.IsConnected) server.Disconnect(); }
        }
    }
    internal static async Task<bool> Send(LaunchRequest request, string? name = null)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        using var client = new NamedPipeClientStream(".", name ?? PipeName, PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try
        {
            await client.ConnectAsync(timeout.Token).ConfigureAwait(false);
            byte[] body = request.Encode(), header = new byte[4];
            if (body.Length > LaunchRequest.MaximumBytes) return false;
            BinaryPrimitives.WriteInt32LittleEndian(header, body.Length);
            await client.WriteAsync(header, timeout.Token).ConfigureAwait(false);
            await client.WriteAsync(body, timeout.Token).ConfigureAwait(false);
            byte[] response = new byte[1];
            await client.ReadExactlyAsync(response, timeout.Token).ConfigureAwait(false);
            return response[0] == 1;
        }
        catch (Exception error) when (error is IOException or OperationCanceledException or UnauthorizedAccessException) { return false; }
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        stop.Cancel();
        worker.GetAwaiter().GetResult();
        server.Dispose(); stop.Dispose();
    }
}
