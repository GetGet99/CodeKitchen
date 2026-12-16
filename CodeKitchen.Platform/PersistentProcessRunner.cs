using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Platform;

public sealed class PersistentProcessRunner : IPersistentProcessRunner
{
    private const int MaxLineLength = 4 * 1024 * 1024;
    private const int MaxStandardErrorChars = 16 * 1024;

    public Task<IPersistentProcess> StartAsync(PersistentProcessRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var startInfo = new ProcessStartInfo
        {
            FileName = request.FileName,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        if (request.WorkingDirectory is not null)
        {
            startInfo.WorkingDirectory = request.WorkingDirectory;
        }

        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException("The configured agent process could not be started.");
        }

        return Task.FromResult<IPersistentProcess>(
            new PersistentProcess(process, MaxLineLength, MaxStandardErrorChars));
    }

    private sealed class PersistentProcess : IPersistentProcess
    {
        private readonly Process _process;
        private readonly int _maxLineLength;
        private readonly int _maxStandardErrorChars;
        private readonly StringBuilder _standardError = new();
        private readonly SemaphoreSlim _writeGate = new(1, 1);
        private readonly Task _standardErrorPump;
        private bool _disposed;

        public PersistentProcess(Process process, int maxLineLength, int maxStandardErrorChars)
        {
            _process = process;
            _maxLineLength = maxLineLength;
            _maxStandardErrorChars = maxStandardErrorChars;
            _standardErrorPump = PumpStandardErrorAsync();
        }

        public bool HasExited => _process.HasExited;

        public async IAsyncEnumerable<string> ReadStandardOutputAsync(
            [EnumeratorCancellation] CancellationToken ct)
        {
            var buffer = new char[8192];
            var line = new StringBuilder();
            while (true)
            {
                var count = await _process.StandardOutput.ReadAsync(buffer.AsMemory(), ct);
                if (count == 0)
                {
                    if (line.Length > 0)
                    {
                        yield return line.ToString();
                    }

                    yield break;
                }

                for (var index = 0; index < count; index++)
                {
                    if (buffer[index] == '\n')
                    {
                        if (line.Length > 0 && line[^1] == '\r')
                        {
                            line.Length--;
                        }

                        yield return line.ToString();
                        line.Clear();
                        continue;
                    }

                    line.Append(buffer[index]);
                    if (line.Length > _maxLineLength)
                    {
                        throw new InvalidDataException(
                            "The agent emitted a protocol line that exceeded the size limit.");
                    }
                }
            }
        }

        public async Task WriteStandardInputLineAsync(string line, CancellationToken ct)
        {
            if (line.Length > _maxLineLength)
            {
                throw new InvalidDataException("The protocol message exceeded the size limit.");
            }

            await _writeGate.WaitAsync(ct);
            try
            {
                await _process.StandardInput.WriteLineAsync(line.AsMemory(), ct);
                await _process.StandardInput.FlushAsync(ct);
            }
            finally
            {
                _writeGate.Release();
            }
        }

        public Task<string> ReadStandardErrorTailAsync()
        {
            lock (_standardError)
            {
                return Task.FromResult(_standardError.ToString());
            }
        }

        public async Task TerminateAsync()
        {
            if (_process.HasExited)
            {
                return;
            }

            try
            {
                _process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException) when (_process.HasExited)
            {
                return;
            }

            await _process.WaitForExitAsync(CancellationToken.None);
        }

        private async Task PumpStandardErrorAsync()
        {
            var buffer = new char[4096];
            while (true)
            {
                var count = await _process.StandardError.ReadAsync(buffer.AsMemory());
                if (count == 0)
                {
                    return;
                }

                lock (_standardError)
                {
                    _standardError.Append(buffer, 0, count);
                    if (_standardError.Length > _maxStandardErrorChars)
                    {
                        _standardError.Remove(0, _standardError.Length - _maxStandardErrorChars);
                    }
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            await TerminateAsync();
            await _standardErrorPump;
            _process.Dispose();
            _writeGate.Dispose();
            _disposed = true;
        }
    }
}
