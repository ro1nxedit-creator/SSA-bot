using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace RSBot.MultiAccount;

/// <summary>
///     Line based JSON pipe server hosted by a worker process. The manager connects as a single
///     client and sends commands / polls the account status.
/// </summary>
public sealed class WorkerPipeServer : IDisposable
{
    private readonly string _pipeName;
    private readonly Func<WorkerRequest, WorkerReply> _handler;
    private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();

    private Thread _thread;

    public WorkerPipeServer(string pipeName, Func<WorkerRequest, WorkerReply> handler)
    {
        _pipeName = pipeName;
        _handler = handler;
    }

    public void Start()
    {
        if (_thread != null)
            return;

        _thread = new Thread(Loop) { IsBackground = true, Name = "Slot.Pipe" };
        _thread.Start();
    }

    private void Loop()
    {
        while (!_cancellation.IsCancellationRequested)
        {
            try
            {
                using (var server = new NamedPipeServerStream(
                           _pipeName,
                           PipeDirection.InOut,
                           1,
                           PipeTransmissionMode.Byte,
                           PipeOptions.None
                       ))
                {
                    server.WaitForConnection();

                    using (var reader = new StreamReader(server, new UTF8Encoding(false), false, 4096, true))
                    using (var writer = new StreamWriter(server, new UTF8Encoding(false), 4096, true))
                    {
                        writer.AutoFlush = true;

                        string line;
                        while (!_cancellation.IsCancellationRequested && (line = reader.ReadLine()) != null)
                        {
                            if (string.IsNullOrWhiteSpace(line))
                                continue;

                            WorkerReply reply;

                            try
                            {
                                var request = JsonSerializer.Deserialize<WorkerRequest>(line);
                                reply = request == null
                                    ? new WorkerReply { Ok = false, Error = "invalid request" }
                                    : _handler != null
                                        ? _handler(request)
                                        : new WorkerReply { Ok = false, Error = "no handler" };
                            }
                            catch (Exception ex)
                            {
                                reply = new WorkerReply { Ok = false, Error = ex.Message };
                            }

                            writer.WriteLine(JsonSerializer.Serialize(reply ?? new WorkerReply()));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[Slot.Pipe] " + ex.Message);
                Thread.Sleep(200);
            }
        }
    }

    public void Dispose()
    {
        _cancellation.Cancel();

        try
        {
            using (var wake = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out))
                wake.Connect(200);
        }
        catch
        {
            // ignored
        }
    }
}
