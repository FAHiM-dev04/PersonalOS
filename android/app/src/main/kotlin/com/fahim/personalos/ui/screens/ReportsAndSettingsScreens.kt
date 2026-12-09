package com.fahim.personalos.ui.screens

import android.content.Intent
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.ArrowBack
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.dp
import androidx.core.content.FileProvider
import com.fahim.personalos.data.SyncStatusUiState
import com.fahim.personalos.domain.AppThemeMode
import com.fahim.personalos.ui.PersonalOsUiState
import com.fahim.personalos.ui.PersonalOsViewModel
import com.fahim.personalos.ui.components.BentoCard
import com.fahim.personalos.ui.components.FilterPillChip
import com.fahim.personalos.ui.components.PastelCard
import com.fahim.personalos.ui.theme.LocalPersonalOSPalette
import java.io.File

@Composable
fun ReportsScreen(
    vm: PersonalOsViewModel,
    onBack: () -> Unit
) {
    val palette = LocalPersonalOSPalette.current
    val context = LocalContext.current

    fun shareFile(file: File, mimeType: String) {
        val uri = FileProvider.getUriForFile(context, "${context.packageName}.fileprovider", file)
        val intent = Intent(Intent.ACTION_SEND).apply {
            type = mimeType
            putExtra(Intent.EXTRA_STREAM, uri)
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
        }
        context.startActivity(Intent.createChooser(intent, "Export PersonalOS Report"))
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize().padding(horizontal = 14.dp),
        contentPadding = PaddingValues(bottom = 96.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        item {
            Row(verticalAlignment = Alignment.CenterVertically) {
                IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Rounded.ArrowBack, contentDescription = "Back", tint = palette.textPrimary) }
                Text("Reports & Exports", style = MaterialTheme.typography.headlineLarge, color = palette.textPrimary)
            }
        }
        item {
            PastelCard(background = palette.coralAccent, modifier = Modifier.fillMaxWidth()) {
                Text("PDF Summary Report", style = MaterialTheme.typography.titleLarge, color = palette.coralInk)
                Text("Generates an offline PDF with your balance, study time, and recent transactions.", style = MaterialTheme.typography.bodyMedium, color = palette.coralInk.copy(alpha = 0.8f))
                Spacer(Modifier.height(10.dp))
                Button(
                    onClick = { vm.exportPdf { shareFile(it, "application/pdf") } },
                    colors = ButtonDefaults.buttonColors(containerColor = palette.fabBackground, contentColor = palette.fabForeground)
                ) { Text("Export & Share PDF") }
            }
        }
        item {
            PastelCard(background = palette.mintAccent, modifier = Modifier.fillMaxWidth()) {
                Text("Transactions Ledger (CSV)", style = MaterialTheme.typography.titleLarge, color = palette.mintInk)
                Text("Export all transactions to CSV for Excel or Google Sheets.", style = MaterialTheme.typography.bodyMedium, color = palette.mintInk.copy(alpha = 0.8f))
                Spacer(Modifier.height(10.dp))
                Button(
                    onClick = { vm.exportCsv { shareFile(it, "text/csv") } },
                    colors = ButtonDefaults.buttonColors(containerColor = palette.fabBackground, contentColor = palette.fabForeground)
                ) { Text("Export & Share CSV") }
            }
        }
    }
}

@Composable
fun SettingsScreen(
    state: PersonalOsUiState,
    syncStatus: SyncStatusUiState,
    vm: PersonalOsViewModel,
    onBack: () -> Unit
) {
    val palette = LocalPersonalOSPalette.current
    var serverUrl by remember(syncStatus.serverUrl) { mutableStateOf(syncStatus.serverUrl) }
    var syncEmail by remember(syncStatus.email) { mutableStateOf(syncStatus.email ?: "") }
    var syncPassword by remember { mutableStateOf("") }

    var themeMode by remember(state.settings) { mutableStateOf(state.settings.themeMode) }
    var displayName by remember(state.settings) { mutableStateOf(state.settings.displayName) }
    var currencySymbol by remember(state.settings) { mutableStateOf(state.settings.currencySymbol) }
    var currencyCode by remember(state.settings) { mutableStateOf(state.settings.currencyCode) }
    var focusMins by remember(state.settings) { mutableStateOf(state.settings.pomodoroFocusMinutes.toString()) }
    var breakMins by remember(state.settings) { mutableStateOf(state.settings.pomodoroShortBreakMinutes.toString()) }

    val backupLauncher = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/octet-stream")) { uri ->
        if (uri != null) vm.backupToUri(uri)
    }
    val restoreLauncher = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) vm.restoreFromUri(uri)
    }

    LazyColumn(
        modifier = Modifier.fillMaxSize().padding(horizontal = 14.dp),
        contentPadding = PaddingValues(bottom = 96.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        item {
            Row(verticalAlignment = Alignment.CenterVertically) {
                IconButton(onClick = onBack) { Icon(Icons.AutoMirrored.Rounded.ArrowBack, contentDescription = "Back", tint = palette.textPrimary) }
                Text("Settings & Sync", style = MaterialTheme.typography.headlineLarge, color = palette.textPrimary)
            }
        }
        item {
            BentoCard(modifier = Modifier.fillMaxWidth()) {
                Text("PersonalOS Account & Real-Time Sync", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                Spacer(Modifier.height(4.dp))
                val syncDesc = when {
                    !syncStatus.isSignedIn -> "Not signed in (local offline database)"
                    syncStatus.isSyncing -> "Signed in as ${syncStatus.email} · Syncing..."
                    syncStatus.isRealtimeConnected -> "Signed in as ${syncStatus.email} · Live auto-sync active"
                    else -> "Signed in as ${syncStatus.email} · Connected (${syncStatus.lastError ?: "manual/resume sync"})"
                }
                Text(syncDesc, style = MaterialTheme.typography.labelMedium, color = palette.mintText)
                Spacer(Modifier.height(10.dp))
                OutlinedTextField(
                    value = serverUrl,
                    onValueChange = { serverUrl = it },
                    label = { Text("Sync Server URL") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth()
                )
                if (!syncStatus.isSignedIn) {
                    Spacer(Modifier.height(8.dp))
                    OutlinedTextField(
                        value = syncEmail,
                        onValueChange = { syncEmail = it },
                        label = { Text("Email Address") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth()
                    )
                    Spacer(Modifier.height(8.dp))
                    OutlinedTextField(
                        value = syncPassword,
                        onValueChange = { syncPassword = it },
                        label = { Text("Password") },
                        singleLine = true,
                        visualTransformation = PasswordVisualTransformation(),
                        modifier = Modifier.fillMaxWidth()
                    )
                    Spacer(Modifier.height(12.dp))
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Button(
                            onClick = { vm.signInSync(serverUrl, syncEmail, syncPassword); syncPassword = "" },
                            colors = ButtonDefaults.buttonColors(containerColor = palette.fabBackground, contentColor = palette.fabForeground)
                        ) { Text("Sign In") }
                        OutlinedButton(
                            onClick = { vm.registerSync(serverUrl, syncEmail, syncPassword, displayName); syncPassword = "" }
                        ) { Text("Create Account", color = palette.textPrimary) }
                    }
                } else {
                    Spacer(Modifier.height(12.dp))
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        Button(
                            onClick = { vm.syncNow() },
                            colors = ButtonDefaults.buttonColors(containerColor = palette.mintAccent, contentColor = palette.mintInk)
                        ) { Text("Sync Now") }
                        OutlinedButton(onClick = { vm.signOutSync() }) {
                            Text("Sign Out", color = palette.textPrimary)
                        }
                    }
                }
            }
        }
        item {
            BentoCard(modifier = Modifier.fillMaxWidth()) {
                Text("Appearance & Profile", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                Spacer(Modifier.height(10.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    AppThemeMode.entries.forEach { m ->
                        FilterPillChip(label = m.name, selected = themeMode == m, onClick = { themeMode = m })
                    }
                }
                Spacer(Modifier.height(10.dp))
                OutlinedTextField(value = displayName, onValueChange = { displayName = it }, label = { Text("Display Name") }, singleLine = true, modifier = Modifier.fillMaxWidth())
                Spacer(Modifier.height(8.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(value = currencySymbol, onValueChange = { currencySymbol = it }, label = { Text("Symbol") }, singleLine = true, modifier = Modifier.weight(1f))
                    OutlinedTextField(value = currencyCode, onValueChange = { currencyCode = it }, label = { Text("ISO Code") }, singleLine = true, modifier = Modifier.weight(1f))
                }
                Spacer(Modifier.height(8.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedTextField(value = focusMins, onValueChange = { focusMins = it }, label = { Text("Pomodoro (min)") }, singleLine = true, modifier = Modifier.weight(1f))
                    OutlinedTextField(value = breakMins, onValueChange = { breakMins = it }, label = { Text("Break (min)") }, singleLine = true, modifier = Modifier.weight(1f))
                }
                Spacer(Modifier.height(12.dp))
                Button(
                    onClick = {
                        vm.saveSettings(
                            state.settings.copy(
                                themeMode = themeMode,
                                displayName = displayName,
                                currencySymbol = currencySymbol,
                                currencyCode = currencyCode,
                                pomodoroFocusMinutes = focusMins.toIntOrNull() ?: 25,
                                pomodoroShortBreakMinutes = breakMins.toIntOrNull() ?: 5
                            )
                        )
                    },
                    colors = ButtonDefaults.buttonColors(containerColor = palette.fabBackground, contentColor = palette.fabForeground)
                ) { Text("Save Settings") }
            }
        }
        item {
            BentoCard(modifier = Modifier.fillMaxWidth()) {
                Text("SQLite Backup & Restore", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                Text("Saves and validates your offline personalos.db file using SQLite integrity_check.", style = MaterialTheme.typography.bodyMedium, color = palette.textSecondary)
                Spacer(Modifier.height(12.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                    Button(
                        onClick = { backupLauncher.launch("PersonalOS_Backup_${System.currentTimeMillis()}.db") },
                        colors = ButtonDefaults.buttonColors(containerColor = palette.mintAccent, contentColor = palette.mintInk)
                    ) { Text("Backup .db") }
                    OutlinedButton(onClick = { restoreLauncher.launch(arrayOf("*/*")) }) {
                        Text("Restore .db", color = palette.textPrimary)
                    }
                }
            }
        }
        item {
            BentoCard(modifier = Modifier.fillMaxWidth()) {
                Text("About PersonalOS", style = MaterialTheme.typography.titleLarge, color = palette.textPrimary)
                Spacer(Modifier.height(4.dp))
                Text("Version 1.0.1 · Offline-First Android + SQLite", style = MaterialTheme.typography.bodyMedium, color = palette.textSecondary)
            }
        }
    }
}
