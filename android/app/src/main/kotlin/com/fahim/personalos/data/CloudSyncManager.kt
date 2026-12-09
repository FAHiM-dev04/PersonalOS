package com.fahim.personalos.data

import android.content.ContentValues
import android.database.sqlite.SQLiteDatabase
import com.fahim.personalos.domain.DomainValidationException
import kotlinx.coroutines.*
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import okhttp3.*
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.RequestBody.Companion.toRequestBody
import org.json.JSONArray
import org.json.JSONObject
import java.util.concurrent.TimeUnit

private const val DEFAULT_CLOUD_SYNC_URL = "https://personalos-syncserver-production.up.railway.app"
private const val USER_PROFILE_ENTITY_ID = "00000000-0000-0000-0000-000000000001"

data class SyncStatusUiState(
    val isSignedIn: Boolean = false,
    val serverUrl: String = DEFAULT_CLOUD_SYNC_URL,
    val email: String? = null,
    val displayName: String? = null,
    val isRealtimeConnected: Boolean = false,
    val isSyncing: Boolean = false,
    val lastError: String? = null
)

class CloudSyncManager(
    private val dbProvider: () -> SQLiteDatabase,
    private val onRemoteApplied: () -> Unit
) {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val http = OkHttpClient.Builder()
        .connectTimeout(15, TimeUnit.SECONDS)
        .readTimeout(25, TimeUnit.SECONDS)
        .pingInterval(25, TimeUnit.SECONDS)
        .build()

    private val _status = MutableStateFlow(SyncStatusUiState())
    val status: StateFlow<SyncStatusUiState> = _status.asStateFlow()

    private var webSocket: WebSocket? = null
    private var debounceJob: Job? = null
    @Volatile private var suppressLocalNotifications = false
    @Volatile private var isSyncRunning = false

    fun initialize() {
        scope.launch {
            val creds = readCreds()
            if (creds.token.isNullOrBlank() || creds.email.isNullOrBlank()) {
                _status.value = SyncStatusUiState(isSignedIn = false, serverUrl = creds.serverUrl)
                return@launch
            }
            _status.value = SyncStatusUiState(
                isSignedIn = true,
                serverUrl = creds.serverUrl,
                email = creds.email,
                displayName = creds.displayName
            )
            connectWebSocket(creds.serverUrl, creds.token)
            syncNow()
        }
    }

    suspend fun register(serverUrl: String, email: String, password: String, displayName: String) =
        authenticate("/api/auth/register", serverUrl, email, password, displayName)

    suspend fun login(serverUrl: String, email: String, password: String) =
        authenticate("/api/auth/login", serverUrl, email, password, null)

    private suspend fun authenticate(path: String, serverUrl: String, email: String, password: String, displayName: String?) =
        withContext(Dispatchers.IO) {
            val cleanUrl = serverUrl.trim().trimEnd('/').ifBlank { DEFAULT_CLOUD_SYNC_URL }
            val bodyJson = JSONObject().apply {
                put("email", email.trim())
                put("password", password)
                if (displayName != null) put("displayName", displayName.trim())
            }
            val req = Request.Builder()
                .url("$cleanUrl$path")
                .post(bodyJson.toString().toRequestBody("application/json".toMediaType()))
                .build()

            http.newCall(req).execute().use { resp ->
                val raw = resp.body?.string() ?: ""
                if (!resp.isSuccessful) {
                    val err = runCatching { JSONObject(raw).optString("error") }.getOrNull()
                    throw DomainValidationException(err?.ifBlank { null } ?: "Authentication failed (${resp.code}).")
                }
                val json = JSONObject(raw)
                val token = json.getString("token")
                val respEmail = json.getString("email")
                val respName = json.getString("displayName")

                saveCreds(cleanUrl, respEmail, respName, token)
                _status.value = SyncStatusUiState(
                    isSignedIn = true,
                    serverUrl = cleanUrl,
                    email = respEmail,
                    displayName = respName
                )
                connectWebSocket(cleanUrl, token)
                syncNow()
            }
        }

    suspend fun logout() = withContext(Dispatchers.IO) {
        webSocket?.close(1000, "Signed out")
        webSocket = null
        val db = dbProvider()
        setSetting(db, "sync_token", "")
        setSetting(db, "sync_email", "")
        setSetting(db, "sync_last_cursor", "0")
        setSetting(db, "sync_last_pushed_ms", "0")
        _status.value = SyncStatusUiState(isSignedIn = false, serverUrl = _status.value.serverUrl)
    }

    fun notifyLocalDataChanged() {
        if (suppressLocalNotifications || !_status.value.isSignedIn) return
        debounceJob?.cancel()
        debounceJob = scope.launch {
            delay(1200L)
            syncNow()
        }
    }

    suspend fun syncNow() = withContext(Dispatchers.IO) {
        if (isSyncRunning) return@withContext
        val creds = readCreds()
        if (creds.token.isNullOrBlank() || creds.email.isNullOrBlank()) return@withContext

        isSyncRunning = true
        _status.value = _status.value.copy(isSyncing = true, lastError = null)
        try {
            val db = dbProvider()
            val outgoing = collectOutgoing(db, creds.lastPushedMs)
            var maxPushedMs = creds.lastPushedMs
            for (i in 0 until outgoing.length()) {
                val ms = outgoing.getJSONObject(i).getLong("updatedAtUtcMs")
                if (ms > maxPushedMs) maxPushedMs = ms
            }

            val reqJson = JSONObject().apply {
                put("lastSyncedCursor", creds.lastCursor)
                put("clientConnectionId", JSONObject.NULL)
                put("changes", outgoing)
            }

            val req = Request.Builder()
                .url("${creds.serverUrl}/api/sync/exchange")
                .header("Authorization", "Bearer ${creds.token}")
                .post(reqJson.toString().toRequestBody("application/json".toMediaType()))
                .build()

            http.newCall(req).execute().use { resp ->
                if (!resp.isSuccessful) {
                    _status.value = _status.value.copy(isSyncing = false, lastError = "Sync HTTP ${resp.code}")
                    return@withContext
                }
                val body = JSONObject(resp.body?.string() ?: "{}")
                val newCursor = body.optLong("currentCursor", creds.lastCursor)
                val changes = body.optJSONArray("changes") ?: JSONArray()

                var applied = 0
                if (changes.length() > 0) {
                    suppressLocalNotifications = true
                    try {
                        applied = applyIncoming(db, changes)
                    } finally {
                        suppressLocalNotifications = false
                    }
                }

                setSetting(db, "sync_last_cursor", newCursor.toString())
                setSetting(db, "sync_last_pushed_ms", maxPushedMs.toString())

                _status.value = _status.value.copy(isSyncing = false, lastError = null)
                if (applied > 0) {
                    onRemoteApplied()
                }
            }
        } catch (e: Exception) {
            _status.value = _status.value.copy(isSyncing = false, lastError = e.message)
        } finally {
            isSyncRunning = false
        }
    }

    private fun connectWebSocket(serverUrl: String, token: String) {
        webSocket?.close(1000, "Reconnect")
        val wsUrl = serverUrl
            .replaceFirst("https://", "wss://", ignoreCase = true)
            .replaceFirst("http://", "ws://", ignoreCase = true) + "/hubs/sync?access_token=$token"

        val req = Request.Builder().url(wsUrl).build()
        webSocket = http.newWebSocket(req, object : WebSocketListener() {
            override fun onOpen(ws: WebSocket, response: Response) {
                // SignalR JSON Hub Protocol handshake terminated by ASCII Record Separator 0x1E
                ws.send("{\"protocol\":\"json\",\"version\":1}\u001e")
                _status.value = _status.value.copy(isRealtimeConnected = true, lastError = null)
            }

            override fun onMessage(ws: WebSocket, text: String) {
                text.split('\u001e').filter { it.isNotBlank() }.forEach { frame ->
                    runCatching {
                        val msg = JSONObject(frame)
                        if (msg.optInt("type") == 1 && msg.optString("target") == "SyncRequired") {
                            scope.launch { syncNow() }
                        }
                    }
                }
            }

            override fun onClosed(ws: WebSocket, code: Int, reason: String) {
                _status.value = _status.value.copy(isRealtimeConnected = false)
            }

            override fun onFailure(ws: WebSocket, t: Throwable, response: Response?) {
                _status.value = _status.value.copy(isRealtimeConnected = false)
            }
        })
    }

    private fun collectOutgoing(db: SQLiteDatabase, sinceMs: Long): JSONArray {
        val arr = JSONArray()

        fun addRows(sql: String, type: String, buildPayload: (android.database.Cursor) -> Triple<String, Long, JSONObject>) {
            db.rawQuery(sql, arrayOf(sinceMs.toString())).use { c ->
                while (c.moveToNext()) {
                    val (id, updatedMs, payload) = buildPayload(c)
                    val isDeleted = c.getInt(c.getColumnIndexOrThrow("is_deleted")) == 1
                    val syncVer = c.getLong(c.getColumnIndexOrThrow("sync_version"))
                    arr.put(JSONObject().apply {
                        put("entityType", type)
                        put("entityId", id)
                        put("updatedAtUtcMs", updatedMs)
                        put("syncVersion", syncVer)
                        put("isDeleted", isDeleted)
                        put("payloadJson", payload.toString())
                    })
                }
            }
        }

        addRows("SELECT * FROM semesters WHERE updated_at_utc > ?", "Semester") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("name", c.getString(c.getColumnIndexOrThrow("name")))
                put("code", c.getString(c.getColumnIndexOrThrow("code")))
                put("startDateIso", c.getString(c.getColumnIndexOrThrow("start_date")))
                put("endDateIso", c.getString(c.getColumnIndexOrThrow("end_date")))
                put("isCurrent", c.getInt(c.getColumnIndexOrThrow("is_current")) == 1)
                put("isArchived", c.getInt(c.getColumnIndexOrThrow("is_archived")) == 1)
            })
        }

        addRows("SELECT * FROM courses WHERE updated_at_utc > ?", "Course") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("semesterId", c.getString(c.getColumnIndexOrThrow("semester_id")))
                put("code", c.getString(c.getColumnIndexOrThrow("code")))
                put("name", c.getString(c.getColumnIndexOrThrow("name")))
                put("credit", c.getDouble(c.getColumnIndexOrThrow("credit")))
                put("instructor", c.getString(c.getColumnIndexOrThrow("instructor")))
                put("description", c.getString(c.getColumnIndexOrThrow("description")))
                put("colorHex", c.getString(c.getColumnIndexOrThrow("color_hex")))
                put("isArchived", c.getInt(c.getColumnIndexOrThrow("is_archived")) == 1)
            })
        }

        addRows("SELECT * FROM assignments WHERE updated_at_utc > ?", "Assignment") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("courseId", c.getString(c.getColumnIndexOrThrow("course_id")) ?: JSONObject.NULL)
                put("title", c.getString(c.getColumnIndexOrThrow("title")))
                put("description", c.getString(c.getColumnIndexOrThrow("description")))
                put("type", c.getString(c.getColumnIndexOrThrow("type")))
                put("dueAtUtcMs", c.getLong(c.getColumnIndexOrThrow("due_at_utc")))
                put("priority", c.getString(c.getColumnIndexOrThrow("priority")))
                put("status", c.getString(c.getColumnIndexOrThrow("status")))
                put("completionPercent", c.getInt(c.getColumnIndexOrThrow("completion_percent")))
                put("notes", c.getString(c.getColumnIndexOrThrow("notes")))
                put("isArchived", c.getInt(c.getColumnIndexOrThrow("is_archived")) == 1)
            })
        }

        addRows("SELECT * FROM examinations WHERE updated_at_utc > ?", "Examination") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("courseId", c.getString(c.getColumnIndexOrThrow("course_id")))
                put("title", c.getString(c.getColumnIndexOrThrow("title")))
                put("type", c.getString(c.getColumnIndexOrThrow("type")))
                put("examAtUtcMs", c.getLong(c.getColumnIndexOrThrow("exam_at_utc")))
                put("durationMinutes", c.getInt(c.getColumnIndexOrThrow("duration_minutes")))
                put("location", c.getString(c.getColumnIndexOrThrow("location")))
                put("isCompleted", c.getInt(c.getColumnIndexOrThrow("is_completed")) == 1)
            })
        }

        addRows("SELECT * FROM transaction_categories WHERE updated_at_utc > ?", "TransactionCategory") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("name", c.getString(c.getColumnIndexOrThrow("name")))
                put("type", c.getString(c.getColumnIndexOrThrow("type")))
                put("colorHex", c.getString(c.getColumnIndexOrThrow("color_hex")))
                put("isSystemDefault", c.getInt(c.getColumnIndexOrThrow("is_system_default")) == 1)
            })
        }

        addRows("SELECT * FROM savings_goals WHERE updated_at_utc > ?", "SavingsGoal") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("title", c.getString(c.getColumnIndexOrThrow("title")))
                put("targetMinor", c.getLong(c.getColumnIndexOrThrow("target_minor")))
                put("currentMinor", c.getLong(c.getColumnIndexOrThrow("current_minor")))
                put("targetDateIso", c.getString(c.getColumnIndexOrThrow("target_date")) ?: JSONObject.NULL)
                put("colorHex", c.getString(c.getColumnIndexOrThrow("color_hex")))
                put("isCompleted", c.getInt(c.getColumnIndexOrThrow("is_completed")) == 1)
            })
        }

        addRows("SELECT * FROM financial_transactions WHERE updated_at_utc > ?", "FinancialTransaction") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("type", c.getString(c.getColumnIndexOrThrow("type")))
                put("amountMinor", c.getLong(c.getColumnIndexOrThrow("amount_minor")))
                put("currencyCode", c.getString(c.getColumnIndexOrThrow("currency_code")))
                put("categoryId", c.getString(c.getColumnIndexOrThrow("category_id")))
                put("categoryNameSnapshot", c.getString(c.getColumnIndexOrThrow("category_name_snapshot")))
                put("transactionAtUtcMs", c.getLong(c.getColumnIndexOrThrow("transaction_at_utc")))
                put("paymentMethod", c.getString(c.getColumnIndexOrThrow("payment_method")))
                put("description", c.getString(c.getColumnIndexOrThrow("description")))
                put("notes", c.getString(c.getColumnIndexOrThrow("notes")))
                put("savingsGoalId", c.getString(c.getColumnIndexOrThrow("savings_goal_id")) ?: JSONObject.NULL)
            })
        }

        addRows("SELECT * FROM budgets WHERE updated_at_utc > ?", "Budget") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("categoryId", c.getString(c.getColumnIndexOrThrow("category_id")))
                put("year", c.getInt(c.getColumnIndexOrThrow("year")))
                put("month", c.getInt(c.getColumnIndexOrThrow("month")))
                put("limitMinor", c.getLong(c.getColumnIndexOrThrow("limit_minor")))
                put("alertThresholdPercent", c.getInt(c.getColumnIndexOrThrow("alert_threshold_percent")))
            })
        }

        addRows("SELECT * FROM study_sessions WHERE updated_at_utc > ?", "StudySession") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            val endCol = c.getColumnIndexOrThrow("end_at_utc")
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("courseId", c.getString(c.getColumnIndexOrThrow("course_id")) ?: JSONObject.NULL)
                put("assignmentId", c.getString(c.getColumnIndexOrThrow("assignment_id")) ?: JSONObject.NULL)
                put("mode", c.getString(c.getColumnIndexOrThrow("mode")))
                put("status", c.getString(c.getColumnIndexOrThrow("status")))
                put("startAtUtcMs", c.getLong(c.getColumnIndexOrThrow("start_at_utc")))
                put("endAtUtcMs", if (c.isNull(endCol)) JSONObject.NULL else c.getLong(endCol))
                put("activeSeconds", c.getInt(c.getColumnIndexOrThrow("active_seconds")))
                put("idleSeconds", c.getInt(c.getColumnIndexOrThrow("idle_seconds")))
                put("pausedSeconds", c.getInt(c.getColumnIndexOrThrow("paused_seconds")))
                put("pomodoroCycles", c.getInt(c.getColumnIndexOrThrow("pomodoro_cycles")))
                put("notes", c.getString(c.getColumnIndexOrThrow("notes")))
            })
        }

        addRows("SELECT * FROM planner_tasks WHERE updated_at_utc > ?", "PlannerTask") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("title", c.getString(c.getColumnIndexOrThrow("title")))
                put("description", c.getString(c.getColumnIndexOrThrow("description")))
                put("categoryTag", c.getString(c.getColumnIndexOrThrow("category_tag")))
                put("scheduledDateIso", c.getString(c.getColumnIndexOrThrow("scheduled_date")))
                put("startTimeText", c.getString(c.getColumnIndexOrThrow("start_time")))
                put("priority", c.getString(c.getColumnIndexOrThrow("priority")))
                put("isCompleted", c.getInt(c.getColumnIndexOrThrow("is_completed")) == 1)
                put("recurrence", c.getString(c.getColumnIndexOrThrow("recurrence")))
                put("linkedAssignmentId", c.getString(c.getColumnIndexOrThrow("linked_assignment_id")) ?: JSONObject.NULL)
                put("colorHex", c.getString(c.getColumnIndexOrThrow("color_hex")))
            })
        }

        addRows("SELECT * FROM notes WHERE updated_at_utc > ?", "Note") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("title", c.getString(c.getColumnIndexOrThrow("title")))
                put("content", c.getString(c.getColumnIndexOrThrow("content")))
                put("courseId", c.getString(c.getColumnIndexOrThrow("course_id")) ?: JSONObject.NULL)
                put("isPinned", c.getInt(c.getColumnIndexOrThrow("is_pinned")) == 1)
                put("tagsCsv", c.getString(c.getColumnIndexOrThrow("tags_csv")))
            })
        }

        addRows("SELECT * FROM habits WHERE updated_at_utc > ?", "Habit") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("title", c.getString(c.getColumnIndexOrThrow("title")))
                put("colorHex", c.getString(c.getColumnIndexOrThrow("color_hex")))
            })
        }

        addRows("SELECT * FROM habit_records WHERE updated_at_utc > ?", "HabitRecord") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("habitId", c.getString(c.getColumnIndexOrThrow("habit_id")))
                put("dateIso", c.getString(c.getColumnIndexOrThrow("date_iso")))
                put("isCompleted", c.getInt(c.getColumnIndexOrThrow("is_completed")) == 1)
            })
        }

        addRows("SELECT * FROM reminders WHERE updated_at_utc > ?", "Reminder") { c ->
            val id = c.getString(c.getColumnIndexOrThrow("id"))
            val upd = c.getLong(c.getColumnIndexOrThrow("updated_at_utc"))
            Triple(id, upd, JSONObject().apply {
                put("id", id)
                put("title", c.getString(c.getColumnIndexOrThrow("title")))
                put("remindAtUtcMs", c.getLong(c.getColumnIndexOrThrow("remind_at_utc")))
                put("isDismissed", c.getInt(c.getColumnIndexOrThrow("is_dismissed")) == 1)
            })
        }

        val profileMap = mutableMapOf<String, String>()
        db.rawQuery(
            "SELECT key, value FROM app_settings WHERE key IN ('display_name', 'display_name_updated_utc', 'display_name_sync_version')",
            null
        ).use { c ->
            while (c.moveToNext()) profileMap[c.getString(0)] = c.getString(1)
        }
        val profileUpd = profileMap["display_name_updated_utc"]?.toLongOrNull() ?: 0L
        val profileName = profileMap["display_name"]
        if (!profileName.isNullOrBlank() && profileUpd > sinceMs) {
            arr.put(JSONObject().apply {
                put("entityType", "UserProfile")
                put("entityId", USER_PROFILE_ENTITY_ID)
                put("updatedAtUtcMs", profileUpd)
                put("syncVersion", profileMap["display_name_sync_version"]?.toLongOrNull() ?: 1L)
                put("isDeleted", false)
                put("payloadJson", JSONObject().apply { put("displayName", profileName) }.toString())
            })
        }

        return arr
    }

    private fun applyIncoming(db: SQLiteDatabase, changes: JSONArray): Int {
        val list = (0 until changes.length()).map { changes.getJSONObject(it) }
            .sortedBy { rec ->
                when (rec.getString("entityType")) {
                    "Semester", "TransactionCategory", "SavingsGoal", "Habit" -> 1
                    "Course" -> 2
                    "Assignment", "Examination", "FinancialTransaction", "Budget" -> 3
                    else -> 4
                }
            }

        var applied = 0
        db.beginTransaction()
        try {
            for (rec in list) {
                val type = rec.getString("entityType")
                val id = rec.getString("entityId")
                val upd = rec.getLong("updatedAtUtcMs")
                val ver = rec.optLong("syncVersion", 1L)
                val del = if (rec.optBoolean("isDeleted", false)) 1 else 0
                val obj = JSONObject(rec.getString("payloadJson"))

                fun shouldApply(table: String): Boolean {
                    db.rawQuery("SELECT updated_at_utc, sync_version FROM $table WHERE id = ?", arrayOf(id)).use { c ->
                        if (!c.moveToFirst()) return true
                        val localUpd = c.getLong(0)
                        val localVer = c.getLong(1)
                        return upd > localUpd || (upd == localUpd && ver > localVer)
                    }
                }

                when (type) {
                    "Semester" -> if (shouldApply("semesters")) {
                        db.insertWithOnConflict("semesters", null, ContentValues().apply {
                            put("id", id)
                            put("name", obj.optString("name"))
                            put("code", obj.optString("code"))
                            put("start_date", obj.optString("startDateIso"))
                            put("end_date", obj.optString("endDateIso"))
                            put("is_current", if (obj.optBoolean("isCurrent")) 1 else 0)
                            put("is_archived", if (obj.optBoolean("isArchived")) 1 else 0)
                            put("created_at_utc", upd)
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "Course" -> if (shouldApply("courses")) {
                        db.insertWithOnConflict("courses", null, ContentValues().apply {
                            put("id", id)
                            put("semester_id", obj.optString("semesterId"))
                            put("code", obj.optString("code"))
                            put("name", obj.optString("name"))
                            put("credit", obj.optDouble("credit", 3.0))
                            put("instructor", obj.optString("instructor"))
                            put("description", obj.optString("description"))
                            put("color_hex", obj.optString("colorHex", "#E6927E"))
                            put("is_archived", if (obj.optBoolean("isArchived")) 1 else 0)
                            put("created_at_utc", upd)
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "Assignment" -> if (shouldApply("assignments")) {
                        db.insertWithOnConflict("assignments", null, ContentValues().apply {
                            put("id", id)
                            put("course_id", obj.optString("courseId").takeIf { it.isNotBlank() && it != "null" })
                            put("title", obj.optString("title"))
                            put("description", obj.optString("description"))
                            put("type", obj.optString("type", "Homework"))
                            put("due_at_utc", obj.optLong("dueAtUtcMs", upd))
                            put("priority", obj.optString("priority", "Medium"))
                            put("status", obj.optString("status", "NotStarted"))
                            put("completion_percent", obj.optInt("completionPercent", 0))
                            put("notes", obj.optString("notes"))
                            put("is_archived", if (obj.optBoolean("isArchived")) 1 else 0)
                            put("created_at_utc", upd)
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "Examination" -> if (shouldApply("examinations")) {
                        db.insertWithOnConflict("examinations", null, ContentValues().apply {
                            put("id", id)
                            put("course_id", obj.optString("courseId"))
                            put("title", obj.optString("title"))
                            put("type", obj.optString("type", "Midterm"))
                            put("exam_at_utc", obj.optLong("examAtUtcMs", upd))
                            put("duration_minutes", obj.optInt("durationMinutes", 90))
                            put("location", obj.optString("location"))
                            put("is_completed", if (obj.optBoolean("isCompleted")) 1 else 0)
                            put("created_at_utc", upd)
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "TransactionCategory" -> if (shouldApply("transaction_categories")) {
                        val cName = obj.optString("name")
                        val cType = obj.optString("type", "Expense")
                        var targetId = id
                        db.rawQuery("SELECT id FROM transaction_categories WHERE name = ? AND type = ?", arrayOf(cName, cType)).use { c ->
                            if (c.moveToFirst()) targetId = c.getString(0)
                        }
                        db.insertWithOnConflict("transaction_categories", null, ContentValues().apply {
                            put("id", targetId)
                            put("name", cName)
                            put("type", cType)
                            put("color_hex", obj.optString("colorHex", "#97D8C8"))
                            put("is_system_default", if (obj.optBoolean("isSystemDefault")) 1 else 0)
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "SavingsGoal" -> if (shouldApply("savings_goals")) {
                        db.insertWithOnConflict("savings_goals", null, ContentValues().apply {
                            put("id", id)
                            put("title", obj.optString("title"))
                            put("target_minor", obj.optLong("targetMinor"))
                            put("current_minor", obj.optLong("currentMinor"))
                            put("target_date", obj.optString("targetDateIso").takeIf { it.isNotBlank() && it != "null" })
                            put("color_hex", obj.optString("colorHex", "#A8C7FA"))
                            put("is_completed", if (obj.optBoolean("isCompleted")) 1 else 0)
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "FinancialTransaction" -> if (shouldApply("financial_transactions")) {
                        var catId = obj.optString("categoryId")
                        val catSnap = obj.optString("categoryNameSnapshot", "Other")
                        val txType = obj.optString("type", "Expense")
                        val localCatExists = db.rawQuery("SELECT id FROM transaction_categories WHERE id = ?", arrayOf(catId)).use { it.moveToFirst() }
                        if (!localCatExists) {
                            db.rawQuery("SELECT id FROM transaction_categories WHERE name = ? AND type = ?", arrayOf(catSnap, txType)).use { c ->
                                if (c.moveToFirst()) catId = c.getString(0)
                                else {
                                    db.insert("transaction_categories", null, ContentValues().apply {
                                        put("id", catId); put("name", catSnap); put("type", txType)
                                        put("color_hex", "#97D8C8"); put("is_system_default", 0)
                                        put("updated_at_utc", upd); put("is_deleted", 0); put("sync_version", 1)
                                    })
                                }
                            }
                        }
                        db.insertWithOnConflict("financial_transactions", null, ContentValues().apply {
                            put("id", id)
                            put("type", txType)
                            put("amount_minor", obj.optLong("amountMinor"))
                            put("currency_code", obj.optString("currencyCode", "BDT"))
                            put("category_id", catId)
                            put("category_name_snapshot", catSnap)
                            put("transaction_at_utc", obj.optLong("transactionAtUtcMs", upd))
                            put("payment_method", obj.optString("paymentMethod", "Cash"))
                            put("description", obj.optString("description"))
                            put("notes", obj.optString("notes"))
                            put("savings_goal_id", obj.optString("savingsGoalId").takeIf { it.isNotBlank() && it != "null" })
                            put("created_at_utc", upd)
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "Budget" -> if (shouldApply("budgets")) {
                        db.insertWithOnConflict("budgets", null, ContentValues().apply {
                            put("id", id)
                            put("category_id", obj.optString("categoryId"))
                            put("year", obj.optInt("year"))
                            put("month", obj.optInt("month"))
                            put("limit_minor", obj.optLong("limitMinor"))
                            put("alert_threshold_percent", obj.optInt("alertThresholdPercent", 80))
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "StudySession" -> if (shouldApply("study_sessions")) {
                        db.insertWithOnConflict("study_sessions", null, ContentValues().apply {
                            put("id", id)
                            put("course_id", obj.optString("courseId").takeIf { it.isNotBlank() && it != "null" })
                            put("assignment_id", obj.optString("assignmentId").takeIf { it.isNotBlank() && it != "null" })
                            put("mode", obj.optString("mode", "Manual"))
                            put("status", obj.optString("status", "Completed"))
                            put("start_at_utc", obj.optLong("startAtUtcMs", upd))
                            if (!obj.isNull("endAtUtcMs")) put("end_at_utc", obj.optLong("endAtUtcMs"))
                            put("active_seconds", obj.optInt("activeSeconds", 0))
                            put("idle_seconds", obj.optInt("idleSeconds", 0))
                            put("paused_seconds", obj.optInt("pausedSeconds", 0))
                            put("pomodoro_cycles", obj.optInt("pomodoroCycles", 0))
                            put("notes", obj.optString("notes"))
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "PlannerTask" -> if (shouldApply("planner_tasks")) {
                        db.insertWithOnConflict("planner_tasks", null, ContentValues().apply {
                            put("id", id)
                            put("title", obj.optString("title"))
                            put("description", obj.optString("description"))
                            put("category_tag", obj.optString("categoryTag", "Personal"))
                            put("scheduled_date", obj.optString("scheduledDateIso"))
                            put("start_time", obj.optString("startTimeText", "09:00"))
                            put("priority", obj.optString("priority", "Medium"))
                            put("is_completed", if (obj.optBoolean("isCompleted")) 1 else 0)
                            put("recurrence", obj.optString("recurrence", "None"))
                            put("linked_assignment_id", obj.optString("linkedAssignmentId").takeIf { it.isNotBlank() && it != "null" })
                            put("color_hex", obj.optString("colorHex", "#E6927E"))
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "Note" -> if (shouldApply("notes")) {
                        db.insertWithOnConflict("notes", null, ContentValues().apply {
                            put("id", id)
                            put("title", obj.optString("title"))
                            put("content", obj.optString("content"))
                            put("course_id", obj.optString("courseId").takeIf { it.isNotBlank() && it != "null" })
                            put("is_pinned", if (obj.optBoolean("isPinned")) 1 else 0)
                            put("tags_csv", obj.optString("tagsCsv"))
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "Habit" -> if (shouldApply("habits")) {
                        db.insertWithOnConflict("habits", null, ContentValues().apply {
                            put("id", id)
                            put("title", obj.optString("title"))
                            put("color_hex", obj.optString("colorHex", "#97D8C8"))
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "HabitRecord" -> if (shouldApply("habit_records")) {
                        val hId = obj.optString("habitId")
                        val dIso = obj.optString("dateIso")
                        var targetId = id
                        db.rawQuery("SELECT id FROM habit_records WHERE habit_id = ? AND date_iso = ?", arrayOf(hId, dIso)).use { c ->
                            if (c.moveToFirst()) targetId = c.getString(0)
                        }
                        db.insertWithOnConflict("habit_records", null, ContentValues().apply {
                            put("id", targetId)
                            put("habit_id", hId)
                            put("date_iso", dIso)
                            put("is_completed", if (obj.optBoolean("isCompleted")) 1 else 0)
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "Reminder" -> if (shouldApply("reminders")) {
                        db.insertWithOnConflict("reminders", null, ContentValues().apply {
                            put("id", id)
                            put("title", obj.optString("title"))
                            put("remind_at_utc", obj.optLong("remindAtUtcMs", upd))
                            put("is_dismissed", if (obj.optBoolean("isDismissed")) 1 else 0)
                            put("updated_at_utc", upd)
                            put("is_deleted", del)
                            put("sync_version", ver)
                        }, SQLiteDatabase.CONFLICT_REPLACE)
                        applied++
                    }

                    "UserProfile" -> {
                        val incomingName = obj.optString("displayName").trim()
                        if (incomingName.isNotBlank()) {
                            var localUpd = 0L
                            var localVer = 1L
                            db.rawQuery(
                                "SELECT key, value FROM app_settings WHERE key IN ('display_name_updated_utc', 'display_name_sync_version')",
                                null
                            ).use { c ->
                                while (c.moveToNext()) {
                                    when (c.getString(0)) {
                                        "display_name_updated_utc" -> localUpd = c.getString(1).toLongOrNull() ?: 0L
                                        "display_name_sync_version" -> localVer = c.getString(1).toLongOrNull() ?: 1L
                                    }
                                }
                            }
                            if (upd > localUpd || (upd == localUpd && ver > localVer)) {
                                setSetting(db, "display_name", incomingName)
                                setSetting(db, "display_name_updated_utc", upd.toString())
                                setSetting(db, "display_name_sync_version", ver.toString())
                                setSetting(db, "sync_display_name", incomingName)
                                applied++
                            }
                        }
                    }
                }
            }
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
        return applied
    }

    private data class SyncCreds(
        val serverUrl: String,
        val email: String?,
        val displayName: String?,
        val token: String?,
        val lastCursor: Long,
        val lastPushedMs: Long
    )

    private fun readCreds(): SyncCreds {
        val map = mutableMapOf<String, String>()
        dbProvider().rawQuery("SELECT key, value FROM app_settings WHERE key LIKE 'sync_%'", null).use { c ->
            while (c.moveToNext()) map[c.getString(0)] = c.getString(1)
        }
        return SyncCreds(
            serverUrl = map["sync_server_url"]?.ifBlank { null } ?: DEFAULT_CLOUD_SYNC_URL,
            email = map["sync_email"]?.ifBlank { null },
            displayName = map["sync_display_name"]?.ifBlank { null },
            token = map["sync_token"]?.ifBlank { null },
            lastCursor = map["sync_last_cursor"]?.toLongOrNull() ?: 0L,
            lastPushedMs = map["sync_last_pushed_ms"]?.toLongOrNull() ?: 0L
        )
    }

    private fun saveCreds(serverUrl: String, email: String, displayName: String, token: String) {
        val db = dbProvider()
        setSetting(db, "sync_server_url", serverUrl)
        setSetting(db, "sync_email", email)
        setSetting(db, "sync_display_name", displayName)
        setSetting(db, "sync_token", token)
        setSetting(db, "sync_last_cursor", "0")
        setSetting(db, "sync_last_pushed_ms", "0")
        var currentDisplay = "Scholar"
        db.rawQuery("SELECT value FROM app_settings WHERE key = 'display_name'", null).use { c ->
            if (c.moveToFirst()) currentDisplay = c.getString(0)
        }
        if ((currentDisplay.isBlank() || currentDisplay.equals("Scholar", ignoreCase = true)) && displayName.isNotBlank()) {
            setSetting(db, "display_name", displayName)
        }
    }

    private fun setSetting(db: SQLiteDatabase, key: String, value: String) {
        db.insertWithOnConflict("app_settings", null, ContentValues().apply {
            put("key", key)
            put("value", value)
        }, SQLiteDatabase.CONFLICT_REPLACE)
    }
}
