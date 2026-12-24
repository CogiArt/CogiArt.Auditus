// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Auditus.Tests.LinkedDevices;

/// <summary>
/// The stdin of a <see cref="HelperGatedProcess"/>: writes reach the wrapped stream at once, a flush first waits for
/// <see cref="BeforeFlush"/>. That holds a write open while the helper already reads, answers and exits.
/// </summary>
/// <param name="inner">The stdin of the in-process fake</param>
internal sealed class HelperGatedStdinStream(Stream inner) : Stream
{
    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    internal Func<Task> BeforeFlush { get; set; } = () => Task.CompletedTask;

    internal Action AfterFailedFlush { get; set; } = () => { };

    public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
        inner.WriteAsync(buffer, cancellationToken);

    public override async Task FlushAsync(CancellationToken cancellationToken)
    {
        await BeforeFlush();
        try
        {
            await inner.FlushAsync(cancellationToken);
        }
        catch (IOException)
        {
            AfterFailedFlush();
            throw;
        }
    }

    public override void Flush() => inner.Flush();

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
