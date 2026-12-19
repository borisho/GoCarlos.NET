// Copyright (C) 2023 Boris Dovčík
// This file is part of GoCarlos.NET.
//
// GoCarlos.NET is free software: you can redistribute it and/or modify it
// under the terms of the GNU General Public License as published by the
// Free Software Foundation, either version 3, or (at your option) any
// later version.
//
// GoCarlos.NET is distributed in the hope that it will be useful, but
// WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License along
// with GoCarlos.NET. If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Buffers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace GoCarlos.NET.Persistence;

/// <summary>
/// Provides a read-only stream adapter that forwards synchronous reads through the underlying
/// stream's asynchronous read API and observes a cancellation token.
/// </summary>
/// <remarks>
/// Synchronous reads block the calling thread while waiting for the underlying operation.
/// Create and use this adapter only on a background thread, never on the UI thread.
/// </remarks>
/// <param name="stream">The readable stream to wrap.</param>
/// <param name="cancellation">The token used by synchronous reads to request cancellation.</param>
internal sealed class CancellableReadStream(Stream stream, CancellationToken cancellation) : Stream
{
    /// <inheritdoc/> It is always <see langword="true"/> because this adapter exposes reads.
    public override bool CanRead => true;

    /// <inheritdoc/> Seeking is not supported because the adapter forwards a sequential stream.
    public override bool CanSeek => false;

    /// <inheritdoc/> It is always <see langword="false"/> because this adapter is read-only.
    public override bool CanWrite => false;

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">The stream is not seekable and has no exposed length.</exception>
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">The stream is not seekable and has no exposed position.</exception>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>
    /// Reads bytes synchronously, while executing the actual read through the underlying
    /// stream's cancellable asynchronous API.
    /// </summary>
    /// <param name="buffer">The destination byte array.</param>
    /// <param name="offset">The zero-based offset in <paramref name="buffer"/>.</param>
    /// <param name="count">The maximum number of bytes to read.</param>
    /// <returns>The number of bytes read, or zero when the end of the stream is reached.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested while the read is pending.</exception>
    public override int Read(byte[] buffer, int offset, int count)
        => stream.ReadAsync(buffer.AsMemory(offset, count), cancellation)
            .AsTask()
            .GetAwaiter()
            .GetResult();

    /// <summary>
    /// Reads bytes synchronously into a caller-provided span.
    /// </summary>
    /// <param name="buffer">The destination memory span.</param>
    /// <returns>The number of bytes copied into <paramref name="buffer"/>.</returns>
    public override int Read(Span<byte> buffer)
    {
        byte[] rented = ArrayPool<byte>.Shared.Rent(buffer.Length);
        try
        {
            int read = Read(rented, 0, buffer.Length);
            rented.AsSpan(0, read).CopyTo(buffer);
            return read;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The supplied token is forwarded directly to the wrapped stream.</remarks>
    public override Task<int> ReadAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken token)
        => stream.ReadAsync(buffer, offset, count, token);

    /// <inheritdoc/>
    /// <remarks>The supplied token is forwarded directly to the wrapped stream.</remarks>
    public override ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken token = default)
        => stream.ReadAsync(buffer, token);

    /// <inheritdoc/> This adapter does not buffer writes and has no pending buffered data to flush.
    public override void Flush() { }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Seeking is not supported by this stream adapter.</exception>
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Changing the length is not supported by this read-only adapter.</exception>
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">Writing is not supported by this read-only adapter.</exception>
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
