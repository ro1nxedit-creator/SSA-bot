using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RSBot.MultiAccount;

/// <summary>
///     Naming helpers for the per account pipes.
/// </summary>
public static class PipeNames
{
    public static string ForSlot(string slotId)
    {
        var safeId = string.IsNullOrWhiteSpace(slotId) ? "default" : slotId.Trim();
        foreach (var invalid in Path.GetInvalidFileNameChars())
            safeId = safeId.Replace(invalid, '_');

        return "SSABot.Slot." + safeId;
    }
}

/// <summary>
///     Manager side connection to a worker process.
/// </summary>
public sealed class WorkerClient : IDisposable
{
    private readonly string _pipeName;
    private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

    private NamedPipeClientStream _pipe;
    private StreamReader _reader;
    private StreamWriter _writer;
    private int _requestId;

    public WorkerClient(string slotId)
    {
        _pipeName = PipeNames.ForSlot(slotId);
    }

    public string PipeName => _pipeName;

    public bool IsConnected => _pipe != null && _pipe.IsConnected && _writer != null;

    public async Task<bool> ConnectAsync(int timeoutMs)
    {
        ClosePipe();

        var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);

        try
        {
            using (var cts = new CancellationTokenSource(timeoutMs))
            {
                await pipe.ConnectAsync(cts.Token).ConfigureAwait(false);
            }

            _pipe = pipe;
            _reader = new StreamReader(pipe, new UTF8Encoding(false));
            _writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };

            return true;
        }
        catch
        {
            try
            {
                pipe.Dispose();
            }
            catch
            {
                // ignored
            }

            return false;
        }
    }

    public async Task<WorkerReply> SendAsync(string cmd, Dictionary<string, string> args = null, int timeoutMs = 15000)
    {
        var request = new WorkerRequest
        {
            Id = ++_requestId,
            Cmd = cmd ?? string.Empty,
            Args = args ?? new Dictionary<string, string>(),
        };

        if (!IsConnected)
            return new WorkerReply { Id = request.Id, Ok = false, Error = "not connected" };

        var acquired = await _gate.WaitAsync(timeoutMs).ConfigureAwait(false);
        if (!acquired)
            return new WorkerReply { Id = request.Id, Ok = false, Error = "busy" };

        try
        {
            await _writer.WriteLineAsync(JsonSerializer.Serialize(request)).ConfigureAwait(false);

            var readTask = _reader.ReadLineAsync();
            var finished = await Task.WhenAny(readTask, Task.Delay(timeoutMs)).ConfigureAwait(false);
            if (finished != readTask)
                return new WorkerReply { Id = request.Id, Ok = false, Error = "timeout" };

            var line = readTask.Result;
            if (line == null)
            {
                ClosePipe();
                return new WorkerReply { Id = request.Id, Ok = false, Error = "pipe closed" };
            }

            return JsonSerializer.Deserialize<WorkerReply>(line) ??
                   new WorkerReply { Id = request.Id, Ok = false, Error = "invalid reply" };
        }
        catch (Exception ex)
        {
            ClosePipe();
            return new WorkerReply { Id = request.Id, Ok = false, Error = ex.Message };
        }
        finally
        {
            _gate.Release();
        }
    }

    public void ClosePipe()
    {
        try
        {
            _writer?.Dispose();
        }
        catch
        {
            // ignored
        }

        try
        {
            _reader?.Dispose();
        }
        catch
        {
            // ignored
        }

        try
        {
            _pipe?.Dispose();
        }
        catch
        {
            // ignored
        }

        _writer = null;
        _reader = null;
        _pipe = null;
    }

    public void Dispose()
    {
        ClosePipe();
        _gate.Dispose();
    }
}
