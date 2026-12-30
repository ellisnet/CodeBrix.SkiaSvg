using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.SkiaSvg.Tests.Common;

/// <summary>
/// A small web server inside the test, on 127.0.0.1 and any free port. It answers the pages it was given, 404 for the
/// others, and keeps the paths that were asked for.
/// </summary>
internal sealed class LoopbackServer : IDisposable
{
    private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new CancellationTokenSource();
    private readonly Dictionary<string, byte[]> _answers = new Dictionary<string, byte[]>(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _requests = new ConcurrentQueue<string>();

    public LoopbackServer()
    {
        _listener.Start();
        _ = AcceptAsync();
    }

    /// <summary>The address of the server, ending in a slash.</summary>
    public string Address => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";

    /// <summary>The paths that were asked for, in order.</summary>
    public string[] Requests => _requests.ToArray();

    /// <summary>Adds a page.</summary>
    public LoopbackServer Add(string path, string contentType, byte[] content)
    {
        _answers[path] = Compose("200 OK", $"Content-Type: {contentType}\r\nContent-Length: {content.Length}\r\n", content);
        return this;
    }

    /// <summary>Adds a page that sends the client on to another address.</summary>
    public LoopbackServer AddRedirect(string path, string location)
    {
        _answers[path] = Compose("302 Found", $"Location: {location}\r\nContent-Length: 0\r\n", []);
        return this;
    }

    /// <summary>Adds a page that never answers.</summary>
    public LoopbackServer AddSilence(string path)
    {
        _answers[path] = [];
        return this;
    }

    /// <summary>Adds a page that sends a part of what it announces and then nothing more.</summary>
    public LoopbackServer AddUnfinished(string path, string contentType, byte[] content)
    {
        _answers[path] = Compose("200 OK", $"Content-Type: {contentType}\r\nContent-Length: {content.Length * 2}\r\n", content);
        return this;
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
    }

    private static byte[] Compose(string status, string headers, byte[] content) =>
        Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\n{headers}Connection: close\r\n\r\n").Concat(content).ToArray();

    private async Task AcceptAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                _ = AnswerAsync(await _listener.AcceptTcpClientAsync(_stop.Token));
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // The test is over.
        }
    }

    private async Task AnswerAsync(TcpClient client)
    {
        try
        {
            using (client)
            {
                var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                var path = (await reader.ReadLineAsync(_stop.Token))?.Split(' ')[1];
                while (!string.IsNullOrEmpty(await reader.ReadLineAsync(_stop.Token)))
                {
                }

                if (path is null)
                {
                    return; // the client closed the connection without a request
                }

                _requests.Enqueue(path);
                if (!_answers.TryGetValue(path, out var answer))
                {
                    answer = Compose("404 Not Found", "Content-Length: 0\r\n", []);
                }

                await stream.WriteAsync(answer, _stop.Token);
                var isUnfinished = answer.Length == 0 || path.Contains("unfinished", StringComparison.Ordinal);
                if (isUnfinished)
                {
                    await Task.Delay(Timeout.Infinite, _stop.Token);
                }
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // The client went away, or the test is over.
        }
    }
}
