package com.btbridge.sender

import android.Manifest
import android.annotation.SuppressLint
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothManager
import android.content.ClipboardManager
import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import android.os.Bundle
import android.widget.ArrayAdapter
import android.widget.Button
import android.widget.Spinner
import android.widget.TextView
import android.widget.Toast
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.ContextCompat
import com.google.android.material.textfield.TextInputEditText
import java.util.concurrent.Executors

@SuppressLint("MissingPermission")
class MainActivity : AppCompatActivity() {
    private val client = BtClient()
    private val io = Executors.newSingleThreadExecutor()
    private var devices: List<BluetoothDevice> = emptyList()

    private lateinit var statusText: TextView
    private lateinit var spinner: Spinner
    private lateinit var input: TextInputEditText

    private val permLauncher = registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
        if (granted) loadDevices(true) else setStatus("Bluetooth permission denied. Enable 'Nearby devices' in app settings.")
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_main)
        statusText = findViewById(R.id.statusText)
        spinner = findViewById(R.id.deviceSpinner)
        input = findViewById(R.id.messageInput)

        findViewById<Button>(R.id.connectBtn).setOnClickListener { connect(false) }
        findViewById<Button>(R.id.reconnectBtn).setOnClickListener { connect(true) }
        findViewById<Button>(R.id.sendBtn).setOnClickListener { send() }
        findViewById<Button>(R.id.clearBtn).setOnClickListener { input.setText("") }
        findViewById<Button>(R.id.pasteBtn).setOnClickListener { paste() }

        if (hasPermission()) loadDevices(true)
        else if (Build.VERSION.SDK_INT >= 31) permLauncher.launch(Manifest.permission.BLUETOOTH_CONNECT)
    }

    override fun onDestroy() {
        super.onDestroy()
        client.close()
        io.shutdown()
    }

    private fun hasPermission() = Build.VERSION.SDK_INT < 31 ||
        ContextCompat.checkSelfPermission(this, Manifest.permission.BLUETOOTH_CONNECT) == PackageManager.PERMISSION_GRANTED

    private fun prefs() = getSharedPreferences("bt", MODE_PRIVATE)

    private fun setStatus(s: String) = runOnUiThread { statusText.text = s }

    private fun loadDevices(autoConnect: Boolean) {
        val adapter = getSystemService(BluetoothManager::class.java)?.adapter
        if (adapter == null) { setStatus("This phone has no Bluetooth"); return }
        if (!adapter.isEnabled) setStatus("Bluetooth is off. Turn it on, then reopen the app.")
        devices = adapter.bondedDevices.sortedBy { it.name ?: "" }
        val labels = devices.map { "${it.name ?: "Unknown"}  (${it.address})" }
        spinner.adapter = ArrayAdapter(this, android.R.layout.simple_spinner_dropdown_item, labels)
        if (devices.isEmpty()) { setStatus("No paired devices. Pair your laptop in Android Bluetooth settings first."); return }
        val last = prefs().getString("last", null)
        val idx = devices.indexOfFirst { it.address == last }
        if (idx >= 0) {
            spinner.setSelection(idx)
            if (autoConnect && adapter.isEnabled) connect(false)
        }
    }

    private fun selectedDevice(): BluetoothDevice? = devices.getOrNull(spinner.selectedItemPosition)

    private fun connect(force: Boolean) {
        if (!hasPermission()) { permLauncher.launch(Manifest.permission.BLUETOOTH_CONNECT); return }
        val d = selectedDevice() ?: run { toast("Select a paired device first"); return }
        setStatus("Connecting to ${d.name}...")
        io.execute {
            try {
                if (force) client.close()
                if (!client.isConnectedTo(d)) client.connect(d)
                prefs().edit().putString("last", d.address).apply()
                setStatus("Connected to ${d.name}")
            } catch (e: Exception) {
                setStatus("Connection failed: " + BtClient.explain(e))
            }
        }
    }

    private fun send() {
        val text = input.text?.toString().orEmpty()
        if (text.isEmpty()) { toast("Nothing to send"); return }
        val d = selectedDevice() ?: run { toast("Select a paired device first"); return }
        if (!hasPermission()) { permLauncher.launch(Manifest.permission.BLUETOOTH_CONNECT); return }
        setStatus("Sending...")
        io.execute {
            try {
                client.send(text, d)
                prefs().edit().putString("last", d.address).apply()
                setStatus("Sent ${text.length} characters. Laptop clipboard updated.")
            } catch (e: Exception) {
                setStatus("Send failed: " + BtClient.explain(e))
            }
        }
    }

    private fun paste() {
        val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
        val clip = cm.primaryClip
        val t = if (clip != null && clip.itemCount > 0) clip.getItemAt(0).coerceToText(this) else null
        if (t.isNullOrEmpty()) toast("Clipboard is empty") else input.setText(t)
    }

    private fun toast(m: String) = runOnUiThread { Toast.makeText(this, m, Toast.LENGTH_SHORT).show() }
}
