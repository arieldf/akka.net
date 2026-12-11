//-----------------------------------------------------------------------
// <copyright file="OutputStreamSourceStage.cs" company="Akka.NET Project">
//     Copyright (C) 2009-2022 Lightbend Inc. <http://www.lightbend.com>
//     Copyright (C) 2013-2025 .NET Foundation <https://github.com/akkadotnet/akka.net>
// </copyright>
//-----------------------------------------------------------------------

using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Akka.Streams.Implementation.Stages;
using Akka.Streams.Stage;
using Akka.Util;
using Akka.Util.Internal;
using static Akka.Streams.Implementation.IO.OutputStreamSourceStage;

namespace Akka.Streams.Implementation.IO
{
    /// <summary>
    /// INTERNAL API
    /// </summary>
    internal sealed class OutputStreamSourceStage : GraphStageWithMaterializedValue<SourceShape<ReadOnlySequence<byte>>, Stream>
    {
        #region internal classes

        /// <summary>
        /// Marker for flush and close requests sent from the materialized stream to the stage.
        /// </summary>
        internal interface IAdapterToStageMessage
        {
        }

        /// <summary>
        /// Requests that the stage acknowledge a flush after queued data is handled.
        /// </summary>
        internal sealed class Flush : IAdapterToStageMessage
        {
            /// <summary>
            /// The shared flush request.
            /// </summary>
            public static readonly Flush Instance = new();

            private Flush()
            {
            }
        }

        /// <summary>
        /// Requests that the stage complete and close the materialized stream.
        /// </summary>
        internal sealed class Close : IAdapterToStageMessage
        {
            /// <summary>
            /// The shared close request.
            /// </summary>
            public static readonly Close Instance = new();

            private Close()
            {
            }
        }

        private sealed class Logic : OutGraphStageLogic
        {
            private readonly OutputStreamSourceStage _stage;
            private readonly BlockingCollection<ReadOnlySequence<byte>> _dataQueue;
            private readonly CancellationTokenSource _stopped = new();
            private readonly List<TaskCompletionSource<NotUsed>> _acknowledgements = new();
            private readonly Action<(IAdapterToStageMessage Request, TaskCompletionSource<NotUsed> Reply)> _request;
            private bool _closing;

            public Logic(OutputStreamSourceStage stage, BlockingCollection<ReadOnlySequence<byte>> dataQueue)
                : base(stage.Shape)
            {
                _stage = stage;
                _dataQueue = dataQueue;
                DataAvailable = GetAsyncCallback(OnPull);
                _request = GetAsyncCallback<(IAdapterToStageMessage Request, TaskCompletionSource<NotUsed> Reply)>(request =>
                {
                    _closing |= request.Request is Close;
                    _acknowledgements.RemoveAll(acknowledgement => acknowledgement.Task.IsCanceled);
                    _acknowledgements.Add(request.Reply);
                    AcknowledgeIfDrained();
                });
                SetHandler(_stage._out, this);
            }

            public Action DataAvailable { get; }
            public CancellationToken Stopped => _stopped.Token;

            public TaskCompletionSource<NotUsed> WakeUp(IAdapterToStageMessage request)
            {
                var reply = TaskEx.NonBlockingTaskCompletionSource<NotUsed>();
                _request((request, reply));
                return reply;
            }

            public override void OnPull()
            {
                if (IsAvailable(_stage._out) && _dataQueue.TryTake(out var data))
                {
                    Push(_stage._out, data);
                    AcknowledgeIfDrained();
                }
            }

            private void AcknowledgeIfDrained()
            {
                if (_acknowledgements.Count == 0 || _dataQueue.Count != 0)
                    return;

                foreach (var acknowledgement in _acknowledgements)
                    acknowledgement.TrySetResult(NotUsed.Instance);
                _acknowledgements.Clear();
                if (_closing)
                    CompleteStage();
            }

            public override void PostStop()
            {
                _stopped.Cancel();
                _stopped.Dispose();
                base.PostStop();
            }
        }

        #endregion

        private readonly TimeSpan _writeTimeout;
        private readonly Outlet<ReadOnlySequence<byte>> _out = new("OutputStreamSource.out");

        /// <summary>
        /// Creates a source stage that materializes an output stream whose writes become source elements.
        /// </summary>
        /// <param name="writeTimeout">The maximum time the adapter waits for a flush or close acknowledgement.</param>
        public OutputStreamSourceStage(TimeSpan writeTimeout)
        {
            _writeTimeout = writeTimeout;
            Shape = new SourceShape<ReadOnlySequence<byte>>(_out);
        }

        /// <summary>
        /// The source shape that emits byte sequences written to the materialized stream.
        /// </summary>
        public override SourceShape<ReadOnlySequence<byte>> Shape { get; }

        /// <summary>
        /// The default attributes for the output-stream source.
        /// </summary>
        protected override Attributes InitialAttributes { get; } = DefaultAttributes.OutputStreamSource;

        /// <summary>
        /// Creates stage logic and a write-only stream backed by a bounded queue of byte sequences.
        /// </summary>
        /// <param name="inheritedAttributes">Attributes inherited by this stage, including its input buffer size and dispatcher.</param>
        /// <exception cref="ArgumentException">Thrown when the maximum input buffer size is not positive.</exception>
        /// <returns>The stage logic and its materialized write-only stream.</returns>
        public override ILogicAndMaterializedValue<Stream> CreateLogicAndMaterializedValue(
            Attributes inheritedAttributes)
        {
            // has to be in this order as module depends on shape
            var maxBuffer = inheritedAttributes.GetAttribute(new Attributes.InputBuffer(16, 16)).Max;
            if (maxBuffer <= 0)
                throw new ArgumentException("Buffer size must be greater than 0");

            var dataQueue = new BlockingCollection<ReadOnlySequence<byte>>(maxBuffer);
            var logic = new Logic(this, dataQueue);
            return new LogicAndMaterializedValue<Stream>(logic, new OutputStreamAdapter(
                dataQueue, logic.DataAvailable, logic.WakeUp, logic.Stopped, _writeTimeout));
        }
    }

    /// <summary>
    /// Write-only stream adapter that sends byte sequences to <see cref="OutputStreamSourceStage"/>.
    /// </summary>
    internal sealed class OutputStreamAdapter : Stream
    {
        #region not supported

        /// <summary>
        /// Seeking is unsupported because this adapter is not seekable.
        /// </summary>
        /// <param name="offset">The offset from the requested origin.</param>
        /// <param name="origin">The position used as the reference point for the offset.</param>
        /// <exception cref="NotSupportedException">Always thrown because the adapter supports writing only.</exception>
        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException("This stream can only write");

        /// <summary>
        /// Changing the stream length is unsupported because this adapter is write-only.
        /// </summary>
        /// <param name="value">The requested length.</param>
        /// <exception cref="NotSupportedException">Always thrown because the adapter supports writing only.</exception>
        public override void SetLength(long value) => throw new NotSupportedException("This stream can only write");

        /// <summary>
        /// Reading is unsupported because this adapter is write-only.
        /// </summary>
        /// <param name="buffer">The buffer that would receive the read bytes.</param>
        /// <param name="offset">The buffer offset at which reading would begin.</param>
        /// <param name="count">The maximum number of bytes that would be read.</param>
        /// <exception cref="NotSupportedException">Always thrown because the adapter supports writing only.</exception>
        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException("This stream can only write");

        /// <summary>
        /// Getting the stream length is unsupported because this adapter is not seekable.
        /// </summary>
        /// <exception cref="NotSupportedException">Always thrown because the adapter does not expose a seekable length.</exception>
        public override long Length => throw new NotSupportedException("This stream can only write");

        /// <summary>
        /// Getting or setting the stream position is unsupported because this adapter is not seekable.
        /// </summary>
        /// <exception cref="NotSupportedException">Always thrown because the adapter does not expose a seekable position.</exception>
        public override long Position
        {
            get => throw new NotSupportedException("This stream can only write");
            set => throw new NotSupportedException("This stream can only write");
        }

        #endregion

        private readonly BlockingCollection<ReadOnlySequence<byte>> _dataQueue;
        private readonly Action _dataAvailable;
        private readonly Func<IAdapterToStageMessage, TaskCompletionSource<NotUsed>> _request;
        private readonly CancellationToken _stopped;
        private readonly TimeSpan _writeTimeout;
        private bool _closed;

        internal OutputStreamAdapter(BlockingCollection<ReadOnlySequence<byte>> dataQueue,
            Action dataAvailable, Func<IAdapterToStageMessage, TaskCompletionSource<NotUsed>> request,
            CancellationToken stopped, TimeSpan writeTimeout)
        {
            _dataQueue = dataQueue;
            _dataAvailable = dataAvailable;
            _request = request;
            _stopped = stopped;
            _writeTimeout = writeTimeout;
        }

        private void EnsureOpen()
        {
            if (_closed || _stopped.IsCancellationRequested)
                throw new IOException("Output stream is closed");
        }

        private void SendData(ReadOnlySequence<byte> data)
        {
            EnsureOpen();
            if (!_dataQueue.TryAdd(data))
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_stopped);
                deadline.CancelAfter(_writeTimeout);
                try
                {
                    _dataQueue.Add(data, deadline.Token);
                }
                catch (OperationCanceledException ex)
                {
                    throw new IOException(_stopped.IsCancellationRequested
                        ? "Output stream is closed"
                        : "Timed out waiting for output stream buffer space", ex);
                }
            }
            _dataAvailable();
        }

        private void SendMessage(IAdapterToStageMessage request)
        {
            var reply = _request(request);
            try
            {
                reply.Task.WaitAsync(_writeTimeout, _stopped).GetAwaiter().GetResult();
            }
            catch (TimeoutException ex)
            {
                reply.TrySetCanceled();
                throw new IOException("Timed out waiting for buffered output to drain", ex);
            }
            catch (OperationCanceledException ex)
            {
                if (request is not OutputStreamSourceStage.Close)
                    throw new IOException("Output stream is closed", ex);
            }
        }

        /// <summary>
        /// Requests a flush and waits up to the configured timeout for the stage to acknowledge it.
        /// </summary>
        public override void Flush()
        {
            EnsureOpen();
            SendMessage(OutputStreamSourceStage.Flush.Instance);
        }

        /// <summary>
        /// Copies the requested byte range into a new sequence and queues it for emission by the source.
        /// </summary>
        /// <param name="buffer">The buffer containing bytes to write.</param>
        /// <param name="offset">The zero-based offset of the first byte to write.</param>
        /// <param name="count">The number of bytes to copy and write.</param>
        public override void Write(byte[] buffer, int offset, int count)
        {
            // Stream.Write returns before downstream demand may consume this chunk, so
            // copy out of the caller-owned buffer before publishing it to the stream.
            var source = new ReadOnlyMemory<byte>(buffer, offset, count);
            SendData(new ReadOnlySequence<byte>(source.ToArray()));
        }

        /// <summary>
        /// Sends a close request to the stage and marks the adapter closed.
        /// </summary>
        /// <param name="disposing">Whether managed resources should be disposed.</param>
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (!disposing || _closed)
                return;
            _closed = true;
            if (!_stopped.IsCancellationRequested)
                SendMessage(OutputStreamSourceStage.Close.Instance);
        }

        /// <summary>
        /// Indicates that this adapter does not support reading.
        /// </summary>
        public override bool CanRead => false;

        /// <summary>
        /// Indicates that this adapter does not support seeking.
        /// </summary>
        public override bool CanSeek => false;

        /// <summary>
        /// Indicates that this adapter supports writing.
        /// </summary>
        public override bool CanWrite => true;
    }
}
