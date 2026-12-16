using System.Threading.Channels;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Kitchens;

namespace CodeKitchen.Platform;

public sealed class KitchenInstanceCoordinator(
    IKitchenPathLayout pathLayout,
    IFileSystem fileSystem) : IKitchenInstanceCoordinator
{
    public async Task<KitchenInstanceAcquisition> AcquireAsync(long kitchenId, CancellationToken ct)
    {
        fileSystem.CreateDirectory(pathLayout.KitchenDirectory(kitchenId));
        var lockPath = pathLayout.LockPath(kitchenId);

        var stream = AcquireLock(lockPath, out var acquired);
        if (stream is null)
        {
            var activated = await TryActivateExistingAsync(kitchenId, ct);
            if (activated)
            {
                return new KitchenInstanceAcquisition(KitchenInstanceStatus.ActivatedExisting, null, null);
            }

            return new KitchenInstanceAcquisition(
                KitchenInstanceStatus.Failed,
                null,
                new Contracts.Common.KitchenError(
                    Contracts.Common.KitchenErrorCode.KitchenLocked,
                    "The kitchen is already open in another instance.",
                    null,
                    "Bring the other window to the front, or close it first.",
                    null));
        }

        var lease = new KitchenInstanceLease(stream, kitchenId, pathLayout.ActivationEndpointPath(kitchenId));
        await lease.StartAsync(ct);
        return new KitchenInstanceAcquisition(KitchenInstanceStatus.Acquired, lease, null);
    }

    private FileStream? AcquireLock(string lockPath, out bool acquired)
    {
        acquired = false;
        try
        {
            var stream = new FileStream(
                lockPath,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 1,
                FileOptions.None);
            acquired = true;
            return stream;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private async Task<bool> TryActivateExistingAsync(long kitchenId, CancellationToken ct)
    {
        var endpointPath = pathLayout.ActivationEndpointPath(kitchenId);
        if (!fileSystem.FileExists(endpointPath))
        {
            return false;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                await using var client = new System.IO.Pipes.NamedPipeClientStream(".", endpointPath, System.IO.Pipes.PipeDirection.Out);
                await client.ConnectAsync(1500);
                await client.WriteAsync("activate"u8.ToArray(), ct);
                return true;
            }

            var socket = new System.Net.Sockets.Socket(
                System.Net.Sockets.AddressFamily.Unix,
                System.Net.Sockets.SocketType.Stream,
                System.Net.Sockets.ProtocolType.IP);
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
            await socket.ConnectAsync(new System.Net.Sockets.UnixDomainSocketEndPoint(endpointPath), linked.Token);
            await socket.SendAsync("activate"u8.ToArray(), linked.Token);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private sealed class KitchenInstanceLease(
        FileStream lockStream,
        long kitchenId,
        string endpointPath) : IKitchenInstanceLease
    {
        private System.Net.Sockets.Socket? _listener;
        private readonly Channel<KitchenActivationRequest> _requests = Channel.CreateUnbounded<KitchenActivationRequest>();
        private Task? _acceptLoop;
        private bool _disposed;

        public long KitchenId { get; } = kitchenId;

        public IAsyncEnumerable<KitchenActivationRequest> ReadActivationRequestsAsync(CancellationToken ct) =>
            _requests.Reader.ReadAllAsync(ct);

        public Task StartAsync(CancellationToken ct)
        {
            if (OperatingSystem.IsWindows())
            {
                StartNamedPipe();
            }
            else
            {
                if (File.Exists(endpointPath) && !IsSocketAlive())
                {
                    File.Delete(endpointPath);
                }

                var listener = new System.Net.Sockets.Socket(
                    System.Net.Sockets.AddressFamily.Unix,
                    System.Net.Sockets.SocketType.Stream,
                    System.Net.Sockets.ProtocolType.IP);
                listener.Bind(new System.Net.Sockets.UnixDomainSocketEndPoint(endpointPath));
                listener.Listen(4);
                _listener = listener;
                _acceptLoop = Task.Run(() => AcceptLoopAsync(ct), ct);
            }

            return Task.CompletedTask;
        }

        private bool IsSocketAlive()
        {
            try
            {
                var socket = new System.Net.Sockets.Socket(
                    System.Net.Sockets.AddressFamily.Unix,
                    System.Net.Sockets.SocketType.Stream,
                    System.Net.Sockets.ProtocolType.IP);
                socket.Connect(new System.Net.Sockets.UnixDomainSocketEndPoint(endpointPath));
                socket.Dispose();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            try
            {
                while (_listener is not null)
                {
                    var client = await _listener.AcceptAsync(ct);
                    _ = Task.Run(() => HandleClientAsync(client, ct), ct);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
                // The listener lifetime mirrors the session; failures are only logged.
            }
        }

        private async Task HandleClientAsync(System.Net.Sockets.Socket client, CancellationToken ct)
        {
            try
            {
                using var buffer = new MemoryStream();
                var read = new byte[64];
                int count;
                while ((count = await client.ReceiveAsync(read, ct)) > 0)
                {
                    buffer.Write(read, 0, count);
                    if (buffer.Length >= 8)
                    {
                        break;
                    }
                }

                var text = System.Text.Encoding.UTF8.GetString(buffer.ToArray());
                if (text.Contains("activate", StringComparison.Ordinal))
                {
                    _requests.Writer.TryWrite(new KitchenActivationRequest(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
                }
            }
            catch
            {
            }
            finally
            {
                client.Dispose();
            }
        }

        private void StartNamedPipe()
        {
            _acceptLoop = Task.Run(async () =>
            {
                while (!_disposed)
                {
                    try
                    {
                        await using var server = new System.IO.Pipes.NamedPipeServerStream(
                            endpointPath,
                            System.IO.Pipes.PipeDirection.In,
                            4);
                        await server.WaitForConnectionAsync();
                        var buffer = new byte[64];
                        var count = await server.ReadAsync(buffer);
                        if (System.Text.Encoding.UTF8.GetString(buffer, 0, count).Contains("activate", StringComparison.Ordinal))
                        {
                            _requests.Writer.TryWrite(new KitchenActivationRequest(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
                        }
                    }
                    catch
                    {
                    }
                }
            });
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _requests.Writer.TryComplete();
            _listener?.Dispose();
            try
            {
                if (!OperatingSystem.IsWindows() && File.Exists(endpointPath))
                {
                    File.Delete(endpointPath);
                }
            }
            catch
            {
            }

            lockStream.Dispose();
            await Task.CompletedTask;
        }
    }
}
