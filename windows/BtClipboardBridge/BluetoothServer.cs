using System.Buffers.Binary;
using System.Text;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Networking.Sockets;
using Windows.Storage.Streams;
namespace BtClipboardBridge;

/// Protocol: [4-byte big-endian length][UTF-8 payload]  ->  reply 1 byte: 0x06 ACK / 0x15 NAK
sealed class BluetoothServer
{
    public static readonly Guid ServiceUuid = Guid.Parse("8c6f4b1e-5d3a-4f7e-9a2b-1c0d6e8f3a45");
    const int MaxBytes = 8 * 1024 * 1024;
    readonly Func<string, Task<bool>> onText;
    RfcommServiceProvider? provider;
    StreamSocketListener? listener;
    StreamSocket? current;

    public BluetoothServer(Func<string, Task<bool>> onText) { this.onText = onText; }

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var adapter = await BluetoothAdapter.GetDefaultAsync();
                if (adapter == null) { Status.Bt("No Bluetooth adapter found"); await Task.Delay(10000, ct); continue; }
                await StartAsync();
                if (current == null) Status.Bt("Waiting for phone");
                await Task.Delay(TimeSpan.FromMinutes(2), ct);              // periodic refresh of advertising
                while (current != null) await Task.Delay(2000, ct);
                StopAdvertising();
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                Log.Write("Bluetooth error: " + ex);
                Status.Bt("Bluetooth error: " + ex.Message + " (retrying)");
                StopAdvertising();
                try { await Task.Delay(10000, ct); } catch (OperationCanceledException) { break; }
            }
        }
        StopAdvertising();
    }

    async Task StartAsync()
    {
        StopAdvertising();
        provider = await RfcommServiceProvider.CreateAsync(RfcommServiceId.FromUuid(ServiceUuid));
        listener = new StreamSocketListener();
        listener.ConnectionReceived += OnConnection;
        await listener.BindServiceNameAsync(provider.ServiceId.AsString(),
            SocketProtectionLevel.BluetoothEncryptionAllowNullAuthentication);

        const string name = "BT Clipboard Bridge";
        var w = new DataWriter();
        w.WriteByte(0x25);
        w.WriteByte((byte)name.Length);
        w.UnicodeEncoding = Windows.Storage.Streams.UnicodeEncoding.Utf8;
        w.WriteString(name);
        provider.SdpRawAttributes.Add(0x100, w.DetachBuffer());
        provider.StartAdvertising(listener, true);
        Log.Write("Advertising RFCOMM service " + ServiceUuid);
    }

    void StopAdvertising()
    {
        try { provider?.StopAdvertising(); } catch { }
        try { if (listener != null) listener.ConnectionReceived -= OnConnection; listener?.Dispose(); } catch { }
        provider = null; listener = null;
    }

    public void Stop()
    {
        StopAdvertising();
        try { current?.Dispose(); } catch { }
    }

    async void OnConnection(StreamSocketListener sender, StreamSocketListenerConnectionReceivedEventArgs args)
    {
        var sock = args.Socket;
        var old = Interlocked.Exchange(ref current, sock);
        try { old?.Dispose(); } catch { }
        string who = "phone";
        try { who = sock.Information.RemoteHostName.DisplayName; } catch { }
        Status.Bt("Connected: " + who);
        Log.Write("Connection from " + who);
        try
        {
            using var input = sock.InputStream.AsStreamForRead();
            using var output = sock.OutputStream.AsStreamForWrite();
            var header = new byte[4];
            var strict = new UTF8Encoding(false, true);
            while (true)
            {
                await input.ReadExactlyAsync(header, 0, 4);
                int len = BinaryPrimitives.ReadInt32BigEndian(header);
                if (len < 0 || len > MaxBytes) { Log.Write("Bad length " + len); break; }
                var payload = new byte[len];
                if (len > 0) await input.ReadExactlyAsync(payload, 0, len);   // clipboard untouched until complete
                bool ok = true;
                if (len > 0)
                {
                    try { ok = await onText(strict.GetString(payload)); }
                    catch (Exception ex) { Log.Write("Decode/clipboard error: " + ex.Message); ok = false; }
                }
                output.WriteByte(ok ? (byte)0x06 : (byte)0x15);
                await output.FlushAsync();
                Log.Write($"Message {len} bytes, ok={ok}");
            }
        }
        catch (EndOfStreamException) { }
        catch (Exception ex) { Log.Write("Connection ended: " + ex.Message); }
        finally
        {
            if (Interlocked.CompareExchange(ref current, null, sock) == sock) Status.Bt("Waiting for phone");
            try { sock.Dispose(); } catch { }
        }
    }
}
