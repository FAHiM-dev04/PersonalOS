package com.fahim.personalos.data

import android.content.ContentValues
import android.content.Context
import android.database.sqlite.SQLiteDatabase
import android.database.sqlite.SQLiteOpenHelper
import com.fahim.personalos.domain.TransactionType
import java.util.UUID

class PersonalOsDbHelper(context: Context) :
    SQLiteOpenHelper(context, DB_NAME, null, DB_VERSION) {

    override fun onConfigure(db: SQLiteDatabase) {
        super.onConfigure(db)
        db.setForeignKeyConstraintsEnabled(true)
        db.enableWriteAheadLogging()
    }

    override fun onCreate(db: SQLiteDatabase) {
        db.execSQL("""
            CREATE TABLE semesters (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                code TEXT NOT NULL DEFAULT '',
                start_date TEXT NOT NULL,
                end_date TEXT NOT NULL,
                is_current INTEGER NOT NULL DEFAULT 0,
                is_archived INTEGER NOT NULL DEFAULT 0,
                created_at_utc INTEGER NOT NULL,
                updated_at_utc INTEGER NOT NULL,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE courses (
                id TEXT PRIMARY KEY,
                semester_id TEXT NOT NULL REFERENCES semesters(id) ON DELETE RESTRICT,
                code TEXT NOT NULL,
                name TEXT NOT NULL,
                credit REAL NOT NULL DEFAULT 3.0,
                instructor TEXT NOT NULL DEFAULT '',
                description TEXT NOT NULL DEFAULT '',
                color_hex TEXT NOT NULL DEFAULT '#E6927E',
                is_archived INTEGER NOT NULL DEFAULT 0,
                created_at_utc INTEGER NOT NULL,
                updated_at_utc INTEGER NOT NULL,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE assignments (
                id TEXT PRIMARY KEY,
                course_id TEXT REFERENCES courses(id) ON DELETE SET NULL,
                title TEXT NOT NULL,
                description TEXT NOT NULL DEFAULT '',
                type TEXT NOT NULL,
                due_at_utc INTEGER NOT NULL,
                priority TEXT NOT NULL,
                status TEXT NOT NULL,
                completion_percent INTEGER NOT NULL DEFAULT 0,
                notes TEXT NOT NULL DEFAULT '',
                is_archived INTEGER NOT NULL DEFAULT 0,
                created_at_utc INTEGER NOT NULL,
                updated_at_utc INTEGER NOT NULL,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE examinations (
                id TEXT PRIMARY KEY,
                course_id TEXT NOT NULL REFERENCES courses(id) ON DELETE RESTRICT,
                title TEXT NOT NULL,
                type TEXT NOT NULL,
                exam_at_utc INTEGER NOT NULL,
                duration_minutes INTEGER NOT NULL DEFAULT 90,
                location TEXT NOT NULL DEFAULT '',
                is_completed INTEGER NOT NULL DEFAULT 0,
                created_at_utc INTEGER NOT NULL,
                updated_at_utc INTEGER NOT NULL,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE transaction_categories (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                type TEXT NOT NULL,
                color_hex TEXT NOT NULL,
                is_system_default INTEGER NOT NULL DEFAULT 0,
                updated_at_utc INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE savings_goals (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                target_minor INTEGER NOT NULL,
                current_minor INTEGER NOT NULL DEFAULT 0,
                target_date TEXT,
                color_hex TEXT NOT NULL DEFAULT '#A8C7FA',
                is_completed INTEGER NOT NULL DEFAULT 0,
                updated_at_utc INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE financial_transactions (
                id TEXT PRIMARY KEY,
                type TEXT NOT NULL,
                amount_minor INTEGER NOT NULL,
                currency_code TEXT NOT NULL DEFAULT 'BDT',
                category_id TEXT NOT NULL REFERENCES transaction_categories(id) ON DELETE RESTRICT,
                category_name_snapshot TEXT NOT NULL,
                transaction_at_utc INTEGER NOT NULL,
                payment_method TEXT NOT NULL,
                description TEXT NOT NULL,
                notes TEXT NOT NULL DEFAULT '',
                savings_goal_id TEXT REFERENCES savings_goals(id) ON DELETE SET NULL,
                created_at_utc INTEGER NOT NULL,
                updated_at_utc INTEGER NOT NULL,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE budgets (
                id TEXT PRIMARY KEY,
                category_id TEXT NOT NULL REFERENCES transaction_categories(id) ON DELETE RESTRICT,
                year INTEGER NOT NULL,
                month INTEGER NOT NULL,
                limit_minor INTEGER NOT NULL,
                alert_threshold_percent INTEGER NOT NULL DEFAULT 80,
                updated_at_utc INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE study_sessions (
                id TEXT PRIMARY KEY,
                course_id TEXT REFERENCES courses(id) ON DELETE SET NULL,
                assignment_id TEXT REFERENCES assignments(id) ON DELETE SET NULL,
                mode TEXT NOT NULL,
                status TEXT NOT NULL,
                start_at_utc INTEGER NOT NULL,
                end_at_utc INTEGER,
                active_seconds INTEGER NOT NULL DEFAULT 0,
                idle_seconds INTEGER NOT NULL DEFAULT 0,
                paused_seconds INTEGER NOT NULL DEFAULT 0,
                pomodoro_cycles INTEGER NOT NULL DEFAULT 0,
                notes TEXT NOT NULL DEFAULT '',
                updated_at_utc INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE study_goals (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                daily_target_minutes INTEGER NOT NULL DEFAULT 120,
                weekly_target_minutes INTEGER NOT NULL DEFAULT 840,
                updated_at_utc INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE planner_tasks (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                description TEXT NOT NULL DEFAULT '',
                category_tag TEXT NOT NULL DEFAULT 'Personal',
                scheduled_date TEXT NOT NULL,
                start_time TEXT NOT NULL DEFAULT '09:00',
                priority TEXT NOT NULL DEFAULT 'Medium',
                is_completed INTEGER NOT NULL DEFAULT 0,
                recurrence TEXT NOT NULL DEFAULT 'None',
                linked_assignment_id TEXT REFERENCES assignments(id) ON DELETE SET NULL,
                color_hex TEXT NOT NULL DEFAULT '#E6927E',
                updated_at_utc INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE notes (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                content TEXT NOT NULL DEFAULT '',
                course_id TEXT REFERENCES courses(id) ON DELETE SET NULL,
                is_pinned INTEGER NOT NULL DEFAULT 0,
                tags_csv TEXT NOT NULL DEFAULT '',
                updated_at_utc INTEGER NOT NULL,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE habits (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                color_hex TEXT NOT NULL DEFAULT '#97D8C8',
                updated_at_utc INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE habit_records (
                id TEXT PRIMARY KEY,
                habit_id TEXT NOT NULL REFERENCES habits(id) ON DELETE RESTRICT,
                date_iso TEXT NOT NULL,
                is_completed INTEGER NOT NULL DEFAULT 0,
                updated_at_utc INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1,
                UNIQUE(habit_id, date_iso)
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE reminders (
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                remind_at_utc INTEGER NOT NULL,
                is_dismissed INTEGER NOT NULL DEFAULT 0,
                updated_at_utc INTEGER NOT NULL DEFAULT 0,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                sync_version INTEGER NOT NULL DEFAULT 1
            )
        """.trimIndent())

        db.execSQL("""
            CREATE TABLE app_settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            )
        """.trimIndent())

        seedDefaults(db)
    }

    override fun onUpgrade(db: SQLiteDatabase, oldVersion: Int, newVersion: Int) {
        if (oldVersion < 2) {
            val tablesNeedingUpdated = listOf(
                "transaction_categories", "savings_goals", "budgets", "study_sessions",
                "study_goals", "planner_tasks", "habits", "habit_records", "reminders"
            )
            tablesNeedingUpdated.forEach { tbl ->
                runCatching { db.execSQL("ALTER TABLE $tbl ADD COLUMN updated_at_utc INTEGER NOT NULL DEFAULT 0") }
                runCatching { db.execSQL("ALTER TABLE $tbl ADD COLUMN sync_version INTEGER NOT NULL DEFAULT 1") }
            }
            listOf("study_goals", "habit_records").forEach { tbl ->
                runCatching { db.execSQL("ALTER TABLE $tbl ADD COLUMN is_deleted INTEGER NOT NULL DEFAULT 0") }
            }
            runCatching { db.execSQL("ALTER TABLE notes ADD COLUMN sync_version INTEGER NOT NULL DEFAULT 1") }
        }
    }

    private fun seedDefaults(db: SQLiteDatabase) {
        val incomeCategories = listOf(
            "Salary" to "#97D8C8",
            "Freelancing" to "#A8C7FA",
            "Scholarship" to "#E6927E",
            "Family Support" to "#97D8C8",
            "Business" to "#F59E0B",
            "Other" to "#94A3B8"
        )
        val expenseCategories = listOf(
            "Education" to "#A8C7FA",
            "Food" to "#E6927E",
            "Transport" to "#97D8C8",
            "Internet" to "#A8C7FA",
            "Shopping" to "#E6927E",
            "Entertainment" to "#F59E0B",
            "Health" to "#97D8C8",
            "Utilities" to "#94A3B8",
            "Subscriptions" to "#A8C7FA",
            "Other" to "#94A3B8"
        )

        incomeCategories.forEach { (name, color) ->
            insertCategory(db, name, TransactionType.Income.name, color)
        }
        expenseCategories.forEach { (name, color) ->
            insertCategory(db, name, TransactionType.Expense.name, color)
        }

        val studyGoal = ContentValues().apply {
            put("id", UUID.randomUUID().toString())
            put("title", "Daily & Weekly Focus Target")
            put("daily_target_minutes", 120)
            put("weekly_target_minutes", 840)
        }
        db.insert("study_goals", null, studyGoal)

        val defaultSettings = mapOf(
            "theme_mode" to "Dark",
            "currency_symbol" to "৳",
            "currency_code" to "BDT",
            "display_name" to "Scholar",
            "pomodoro_focus_minutes" to "25",
            "pomodoro_short_break_minutes" to "5",
            "pomodoro_long_break_minutes" to "15",
            "notifications_enabled" to "true"
        )
        defaultSettings.forEach { (k, v) ->
            db.insert("app_settings", null, ContentValues().apply {
                put("key", k)
                put("value", v)
            })
        }
    }

    private fun insertCategory(db: SQLiteDatabase, name: String, type: String, color: String) {
        db.insert("transaction_categories", null, ContentValues().apply {
            put("id", UUID.randomUUID().toString())
            put("name", name)
            put("type", type)
            put("color_hex", color)
            put("is_system_default", 1)
            put("is_deleted", 0)
        })
    }

    companion object {
        const val DB_NAME = "personalos.db"
        const val DB_VERSION = 2
    }
}
