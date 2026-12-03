package com.btbridge.sender

import android.annotation.SuppressLint
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothSocket
import android.os.Build
import java.io.IOException
import java.nio.ByteBuffer
import java.util.UUID
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit

class RemoteRejected : IOException("The laptop received the text but could not update its clipboard")

/** Protocol: [4-byte big-endian length][UTF-8 payload] -> reply 1 byte: 0x06 ACK / 0x15 NAK */
class BtClient {
    companion object {
        val SERVICE_UUID: UUID = UUID.fromString("8c6f4b1e-5d3a-4f7e-9a2b-1c0d6e8f3a45")
        const val MAX_BYTES = 8 * 1024 * 1024
        private const val ACK_TIMEOUT_S = 20L

        fun explain(e: Throwable): String {
            val m = e.message ?: e.javaClass.simpleName
            return when {
                e is SecurityException -> "Bluetooth permission missing. Allow 'Nearby devices' for this app."
                e is RemoteRejected -> m
                m.contains("read failed", true) || m.contains("Service discovery failed", true) ||
                    m.contains("refused", true) ->
                    "Could not reach the receiver. Check: laptop Bluetooth is on, the phone is paired with the laptop, and BtClipboardBridge.exe is running ($m)"
                m.contains("timeout", true) -> "Timed out waiting for the laptop ($m)"
                else -> m
            }
        }
    }

    private var socket: BluetoothSocket? = null
    private var socketAddress: String? = null
    private val watchdog = Executors.newSingleThreadScheduledExecutor()

    @SuppressLint("MissingPermission")
    @Synchronized
    fun connect(device: BluetoothDevice) {
        close()
        if (Build.VERSION.SDK_INT < 31) {
            try { android.bluetooth.BluetoothAdapter.getDefaultAdapter()?.cancelDiscovery() } catch (_: SecurityException) {}
        }
        val s = device.createRfcommSocketToServiceRecord(SERVICE_UUID)
        try {
            s.connect()
        } catch (e: IOException) {
            try { s.close() } catch (_: IOException) {}
            throw e
        }
        socket = s
        socketAddress = device.address
    }

    @Synchronized
    fun close() {
        try { socket?.close() } catch (_: IOException) {}
        socket = null
        socketAddress = null
    }

    @Synchronized
    fun isConnectedTo(device: BluetoothDevice): Boolean =
        socket?.isConnected == true && socketAddress == device.address

    /** Sends text; if the link died, reconnects once and retries. */
    @Synchronized
    fun send(text: String, device: BluetoothDevice) {
        val bytes = text.toByteArray(Charsets.UTF_8)
        require(bytes.size <= MAX_BYTES) { "Text is too large (max 8 MB)" }
        try {
            if (!isConnectedTo(device)) connect(device)
            transmit(bytes)
        } catch (e: RemoteRejected) {
            throw e
        } catch (e: IOException) {
            close()
            connect(device)
            transmit(bytes)
        }
    }

    private fun transmit(bytes: ByteArray) {
        val s = socket ?: throw IOException("Not connected")
        val out = s.outputStream
        out.write(ByteBuffer.allocate(4).putInt(bytes.size).array())
        out.write(bytes)
        out.flush()
        val guard = watchdog.schedule({ try { s.close() } catch (_: IOException) {} }, ACK_TIMEOUT_S, TimeUnit.SECONDS)
        val reply = try { s.inputStream.read() } finally { guard.cancel(false) }
        when (reply) {
            0x06 -> return
            0x15 -> throw RemoteRejected()
            else -> throw IOException("Laptop closed the connection without confirming")
        }
    }
}
