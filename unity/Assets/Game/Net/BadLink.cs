using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace NotMyBag.Net
{
    /// <summary>
    /// For checks: stands between one window and the host on this PC, and delays or drops what passes, both ways.
    /// FishNet has a simulator too, but it does nothing in a release build.
    /// </summary>
    public sealed class BadLink : IDisposable
    {
        private const int ExtraMs = 10;

        private readonly Socket _near = Open(), _far = Open();
        private readonly Queue<(long Due, long Came, byte[] Data)> _toHost = new Queue<(long, long, byte[])>(), _toGuest = new Queue<(long, long, byte[])>();
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private readonly Random _random = new Random();
        private readonly byte[] _buffer = new byte[65536];
        private readonly EndPoint _host = new IPEndPoint(IPAddress.Loopback, Session.LocalPort);
        private readonly int _delayMs;
        private readonly double _lost;
        private EndPoint _guest;
        private volatile bool _closed;
        private long _quickestMs = long.MaxValue;

        /// <param name="delayMs">Each way. Up to 10 ms more, at random.</param>
        /// <param name="lost">Share of messages dropped, from 0 to 1.</param>
        public BadLink(int delayMs, double lost)
        {
            _delayMs = delayMs;
            _lost = lost;
            new Thread(Run) { IsBackground = true, Name = "BadLink" }.Start();
        }

        /// <summary>Connect here instead of to the host.</summary>
        public ushort Port => (ushort)((IPEndPoint)_near.LocalEndPoint).Port;
        public int Passed { get; private set; }
        public int Dropped { get; private set; }
        /// <summary>Longest time this link itself stood still. On a busy PC, that is delay nobody asked for.</summary>
        public long LongestStallMs { get; private set; }

        /// <summary>
        /// Null when this really was a bad connection: enough messages went through, some were lost, and none came early.
        /// The ping of FishNet cannot tell, because it counts ticks, and a busy PC runs several of them at once.
        /// </summary>
        public string Doubt => Passed < 100 ? $"only {Passed} messages went through the bad connection" : Dropped == 0 ? "the bad connection lost nothing"
            : _quickestMs < _delayMs ? $"the bad connection delivered a message in {_quickestMs} ms" : null;

        public void Dispose() => _closed = true;

        private static Socket Open()
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            return socket;
        }

        private void Run()
        {
            var before = _clock.ElapsedMilliseconds;
            while (!_closed)
            {
                LongestStallMs = Math.Max(LongestStallMs, _clock.ElapsedMilliseconds - before);
                before = _clock.ElapsedMilliseconds;
                try
                {
                    Receive(_near, _toHost, true);
                    Receive(_far, _toGuest, false);
                    Send(_far, _toHost, _host);
                    if (_guest != null) Send(_near, _toGuest, _guest);
                }
                catch (SocketException)
                {
                    // Windows reports here that the other side closed. The game notices that by itself.
                }
                Thread.Sleep(1);
            }
            _near.Dispose();
            _far.Dispose();
        }

        private void Receive(Socket socket, Queue<(long, long, byte[])> queue, bool fromGuest)
        {
            while (socket.Available > 0)
            {
                EndPoint from = new IPEndPoint(IPAddress.Any, 0);
                var length = socket.ReceiveFrom(_buffer, ref from);
                if (fromGuest) _guest = from;
                if (_random.NextDouble() < _lost)
                {
                    Dropped++;
                    continue;
                }
                Passed++;
                var came = _clock.ElapsedMilliseconds;
                queue.Enqueue((came + _delayMs + _random.Next(ExtraMs + 1), came, _buffer.AsSpan(0, length).ToArray()));
            }
        }

        private void Send(Socket socket, Queue<(long Due, long Came, byte[] Data)> queue, EndPoint to)
        {
            while (queue.Count > 0 && queue.Peek().Due <= _clock.ElapsedMilliseconds)
            {
                var (_, came, data) = queue.Dequeue();
                _quickestMs = Math.Min(_quickestMs, _clock.ElapsedMilliseconds - came);
                socket.SendTo(data, to);
            }
        }
    }
}
