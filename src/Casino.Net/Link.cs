using System;
using System.Net;
using System.Net.Sockets;

namespace Casino.Net
{
    /// <summary>One connection. Frames are: length of the content (2 bytes), type (1 byte), content.</summary>
    internal abstract class Link
    {
        public const int Head = 3, MostContent = 60000;
        /// <summary>More than this waiting to go out means the other side has stopped listening.</summary>
        public const int MostWaiting = 1 << 20;

        protected byte[] In = new byte[2048]; protected int InAt, InEnd;
        protected byte[] Out = new byte[2048]; protected int OutAt, OutEnd;
        /// <summary>Longest content this side accepts.</summary>
        public int Accept = MostContent;
        public bool Closed { get; protected set; }
        public string Why { get; protected set; } = "";
        public abstract string Address { get; }
        public long BytesOut, BytesIn;
        /// <summary>True when everything written so far has gone: only then movement is worth writing.</summary>
        public bool Idle => OutAt == OutEnd;
        /// <summary>Close as soon as the rest has gone out.</summary>
        public bool Closing;

        public virtual void Close(string why) { if (!Closed) { Closed = true; Why = why; } }

        /// <summary>For tests: sees every message that is written.</summary>
        internal Action<byte, byte[]>? Tap;
        public void Send(byte type, Pack p)
        {
            if (Closed || Closing) return; int n = p.Pos; if (n > MostContent) throw new ArgumentException("Message too long");
            if (OutEnd - OutAt + n + Head > MostWaiting) { Close("Too slow"); return; }
            Space(ref Out, ref OutAt, ref OutEnd, n + Head);
            Out[OutEnd++] = (byte)n; Out[OutEnd++] = (byte)(n >> 8); Out[OutEnd++] = type; Buffer.BlockCopy(p.Data, 0, Out, OutEnd, n); OutEnd += n; BytesOut += n + Head; Tap?.Invoke(type, p.ToArray());
        }

        protected static void Space(ref byte[] b, ref int at, ref int end, int more)
        {
            if (at == end) at = end = 0; if (end + more <= b.Length) return;
            int have = end - at; if (have + more <= b.Length) { Buffer.BlockCopy(b, at, b, 0, have); } else { var n = new byte[Math.Max(b.Length * 2, have + more)]; Buffer.BlockCopy(b, at, n, 0, have); b = n; }
            at = 0; end = have;
        }

        /// <summary>The next whole message, if one is there. The pack is valid until the next call.</summary>
        public bool Next(out byte type, Pack into)
        {
            type = 0; int have = InEnd - InAt; if (Closed || have < Head) return false;
            int n = In[InAt] | In[InAt + 1] << 8; if (n > Accept) { Close("Broken message"); return false; }
            if (have < Head + n) return false;
            type = In[InAt + 2]; into.Read(In, InAt + Head, n); InAt += Head + n; return true;
        }

        /// <summary>Ends with a last message on the way.</summary>
        public void CloseAfter(string why) { if (Closed) return; Why = why; Closing = true; }
        /// <summary>Called when all messages were used: closes if the other side has hung up.</summary>
        public virtual void Finish() { }
        public int Waiting => OutEnd - OutAt;
        /// <summary>Moves bytes in and out as far as possible without waiting.</summary>
        public abstract void Work();
        /// <summary>Takes in at most what is needed for a few messages, so that a flood stays in the sender's own buffers.</summary>
        protected const int ReadAhead = 1 << 17;
    }

    /// <summary>Two ends in one program: the host's own player, and single player.</summary>
    internal sealed class MemoryLink : Link
    {
        private MemoryLink? _other; public override string Address => "";
        public static (Link, Link) Pair() { var a = new MemoryLink(); var b = new MemoryLink { _other = a }; a._other = b; return (a, b); }
        public override void Work()
        {
            var o = _other!;
            if (!Closed && OutEnd > OutAt) { int n = OutEnd - OutAt; Space(ref o.In, ref o.InAt, ref o.InEnd, n); Buffer.BlockCopy(Out, OutAt, o.In, o.InEnd, n); o.InEnd += n; o.BytesIn += n; OutAt = OutEnd = 0; }
            if (Closing) Close(Why); if (o.Closed && InAt == InEnd) Close("Left");
        }
    }

    internal sealed class TcpLink : Link
    {
        private readonly Socket _s; private readonly string _address; private bool _ended, _shut; private int _shutAt;
        public override string Address => _address;
        public TcpLink(Socket s) { _s = s; s.Blocking = false; s.NoDelay = true; s.SendBufferSize = 32768; s.ReceiveBufferSize = 65536; try { var a = ((IPEndPoint)s.RemoteEndPoint!).Address; _address = (a.IsIPv4MappedToIPv6 ? a.MapToIPv4() : a).ToString(); } catch (Exception) { _address = "?"; } }
        public override void Close(string why) { if (Closed) return; base.Close(why); try { _s.Close(); } catch (Exception) { /* gone is gone */ } }
        public override void Work()
        {
            if (Closed) return;
            try
            {
                // read first: to send to somebody who has hung up destroys the goodbye that waits here
                while (!_shut && !_ended && InEnd - InAt < ReadAhead)
                {
                    Space(ref In, ref InAt, ref InEnd, 2048); int n = _s.Receive(In, InEnd, In.Length - InEnd, SocketFlags.None, out var e);
                    if (e == SocketError.WouldBlock) break; if (Stop(e)) return; if (n == 0) { _ended = true; break; } InEnd += n; BytesIn += n;
                }
                while (OutEnd > OutAt) { int n = _s.Send(Out, OutAt, OutEnd - OutAt, SocketFlags.None, out var e); if (Stop(e)) return; if (n <= 0) break; OutAt += n; }
                if (Closing && Idle && !_shut) { _shut = true; _shutAt = Environment.TickCount; try { _s.Shutdown(SocketShutdown.Send); } catch (SocketException) { } }
                if (_shut) // the last words are on their way; hanging up with unread data would destroy them
                { while ((_ended = _s.Receive(In, 0, In.Length, SocketFlags.None, out var x) == 0 && x == SocketError.Success) == false && x == SocketError.Success) { } if (_ended || unchecked(Environment.TickCount - _shutAt) > 1000) Close(Why); return; }
            }
            catch (ObjectDisposedException) { Close("Connection lost"); }
            catch (SocketException) { Close("Connection lost"); }
        }
        private bool Stop(SocketError e) { if (e == SocketError.Success || e == SocketError.WouldBlock || e == SocketError.IOPending || e == SocketError.NoBufferSpaceAvailable) return false; Close("Connection lost"); return true; }
        public override void Finish() { if (_ended && !Closing) Close("Connection lost"); }
    }
}
