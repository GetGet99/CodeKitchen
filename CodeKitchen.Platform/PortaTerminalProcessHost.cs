using System.Runtime.InteropServices;
using System.Threading.Channels;
using CodeKitchen.Application.Abstractions.Terminal;
using CodeKitchen.Contracts.Terminals;
using Porta.Pty;

namespace CodeKitchen.Platform;

public sealed class PortaTerminalProcessHost : ITerminalProcessHost
{
    public async Task<ITerminalProcessSession> StartAsync(
        string workingDirectory,
        TerminalSize initialSize,
        CancellationToken ct)
    {
        var shell = ResolveShell();
        var options = new PtyOptions
        {
            Name = "CodeKitchen Terminal",
            App = shell.FileName,
            CommandLine = shell.Arguments,
            Cwd = workingDirectory,
            Cols = Math.Clamp(initialSize.Columns, 1, 999),
            Rows = Math.Clamp(initialSize.Rows, 1, 999),
            Environment = new Dictionary<string, string>
            {
                ["TERM"] = "xterm-256color",
                ["COLORTERM"] = "truecolor",
                ["TERM_PROGRAM"] = string.Empty,
                ["TERM_SESSION_ID"] = string.Empty,
                ["SHELL_SESSION_DIR"] = string.Empty
            }
        };

        var connection = await PtyProvider.SpawnAsync(options, ct).ConfigureAwait(false);
        try
        {
            return new PortaTerminalProcessSession(connection);
        }
        catch
        {
            await connection.KillAsync(entireProcessTree: true).ConfigureAwait(false);
            connection.WaitForExit(10_000);
            connection.Dispose();
            throw;
        }
    }

    private static ShellSpec ResolveShell()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            foreach (var name in new[] { "pwsh.exe", "powershell.exe", "cmd.exe" })
            {
                var executable = ResolveOnPath(name);
                if (executable is not null)
                {
                    var arguments = name == "cmd.exe" ? Array.Empty<string>() : ["-NoLogo"];
                    return new ShellSpec(executable, arguments);
                }
            }

            return new ShellSpec(Path.Combine(Environment.SystemDirectory, "cmd.exe"), []);
        }

        var configuredShell = Environment.GetEnvironmentVariable("SHELL");
        var shell = !string.IsNullOrWhiteSpace(configuredShell) && File.Exists(configuredShell)
            ? configuredShell
            : File.Exists("/bin/bash") ? "/bin/bash" : "/bin/sh";
        return new ShellSpec(shell, ["-i"]);
    }

    private static string? ResolveOnPath(string fileName)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (var directory in path.Split(Path.PathSeparator))
        {
            if (!string.IsNullOrWhiteSpace(directory))
            {
                var candidate = Path.Combine(directory.Trim('"'), fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private sealed record ShellSpec(string FileName, string[] Arguments);

    private sealed class PortaTerminalProcessSession : ITerminalProcessSession
    {
        private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(10);
        private readonly IPtyConnection _connection;
        private readonly Channel<byte[]> _input = Channel.CreateBounded<byte[]>(
            new BoundedChannelOptions(128)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });
        private readonly Channel<ReadOnlyMemory<byte>> _output = Channel.CreateBounded<ReadOnlyMemory<byte>>(
            new BoundedChannelOptions(128)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = true
            });
        private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim _stopGate = new(1, 1);
        private readonly Task _reader;
        private readonly Task _writer;
        private int? _exitCode;
        private volatile bool _disposed;

        public PortaTerminalProcessSession(IPtyConnection connection)
        {
            _connection = connection;
            _connection.ProcessExited += OnProcessExited;
            if (_connection.HasExited)
            {
                SetExited(_connection.ExitCode);
            }

            _reader = ReadOutputAsync();
            _writer = WriteInputAsync();
        }

        public bool IsRunning => !_exited.Task.IsCompleted;

        public int? ExitCode => _exitCode;

        public async IAsyncEnumerable<ReadOnlyMemory<byte>> ReadOutputAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var item in _output.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                yield return item;
            }
        }

        public bool TryWrite(ReadOnlyMemory<byte> data) =>
            !_disposed && IsRunning && _input.Writer.TryWrite(data.ToArray());

        public void Resize(TerminalSize size)
        {
            if (IsRunning)
            {
                _connection.Resize(Math.Clamp(size.Columns, 1, 999), Math.Clamp(size.Rows, 1, 999));
            }
        }

        public async Task StopAsync()
        {
            await _stopGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!IsRunning)
                {
                    return;
                }

                await _connection.KillAsync(entireProcessTree: true).ConfigureAwait(false);
                await _exited.Task.WaitAsync(ExitTimeout).ConfigureAwait(false);
            }
            finally
            {
                _stopGate.Release();
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            if (IsRunning)
            {
                await StopAsync().ConfigureAwait(false);
            }

            _disposed = true;
            _connection.ProcessExited -= OnProcessExited;
            _input.Writer.TryComplete();
            _output.Writer.TryComplete();
            await Task.WhenAll(_reader, _writer).ConfigureAwait(false);
            _connection.Dispose();
            _stopGate.Dispose();
        }

        private async Task ReadOutputAsync()
        {
            var buffer = new byte[8192];
            try
            {
                while (true)
                {
                    var read = await _connection.ReaderStream.ReadAsync(buffer).ConfigureAwait(false);
                    if (read == 0)
                    {
                        break;
                    }

                    await _output.Writer.WriteAsync(buffer.AsMemory(0, read).ToArray()).ConfigureAwait(false);
                }
            }
            catch (ChannelClosedException) when (_disposed)
            {
            }
            finally
            {
                _output.Writer.TryComplete();
            }
        }

        private async Task WriteInputAsync()
        {
            try
            {
                await foreach (var data in _input.Reader.ReadAllAsync().ConfigureAwait(false))
                {
                    if (!IsRunning)
                    {
                        break;
                    }

                    await _connection.WriterStream.WriteAsync(data).ConfigureAwait(false);
                    await _connection.WriterStream.FlushAsync().ConfigureAwait(false);
                }
            }
            catch (IOException) when (!IsRunning)
            {
            }
            catch (ObjectDisposedException) when (!IsRunning)
            {
            }
        }

        private void OnProcessExited(object? sender, PtyExitedEventArgs args) => SetExited(args.ExitCode);

        private void SetExited(int exitCode)
        {
            _exitCode = exitCode;
            _exited.TrySetResult();
        }
    }
}
