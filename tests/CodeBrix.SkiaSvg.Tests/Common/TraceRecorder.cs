using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace CodeBrix.SkiaSvg.Tests.Common;

/// <summary>
/// Keeps what is written to <see cref="Trace" /> about one address, until it is disposed. The trace belongs to the whole
/// process and other tests run at the same time, so each test asks for the address only it uses.
/// </summary>
internal sealed class TraceRecorder : TraceListener
{
    private readonly string _address;
    private readonly List<string> _lines = [];

    public TraceRecorder(string address)
    {
        _address = address;
        Trace.Listeners.Add(this);
    }

    /// <summary>Whether it throws at the lines it keeps, after it has kept them.</summary>
    public bool Throws { get; init; }

    /// <summary>The lines with the address.</summary>
    public string[] Lines
    {
        get
        {
            lock (_lines)
            {
                return _lines.ToArray();
            }
        }
    }

    public override void Write(string message)
    {
    }

    public override void WriteLine(string message)
    {
        if (message?.Contains(_address, StringComparison.Ordinal) != true)
        {
            return;
        }

        lock (_lines)
        {
            _lines.Add(message);
        }

        if (Throws)
        {
            throw new InvalidOperationException();
        }
    }

    protected override void Dispose(bool disposing)
    {
        Trace.Listeners.Remove(this);
        base.Dispose(disposing);
    }
}
