package com.fahim.personalos.data

import android.content.ContentValues
import android.content.Context
import android.database.sqlite.SQLiteDatabase
import android.graphics.Color
import android.graphics.Paint
import android.graphics.pdf.PdfDocument
import android.net.Uri
import com.fahim.personalos.domain.*
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.withContext
import java.io.File
import java.io.FileOutputStream
import java.util.UUID

class PersonalOsRepository(private val context: Context) {

    private var helper = PersonalOsDbHelper(context)
    private val _dataVersion = MutableStateFlow(0L)
    val dataVersion: StateFlow<Long> = _dataVersion
    var onLocalChange: (() -> Unit)? = null

    fun getWritableDatabase(): SQLiteDatabase = helper.writableDatabase

    fun notifyRemoteDataApplied() {
        _dataVersion.value = _dataVersion.value + 1L
    }

    private fun notifyChanged() {
        _dataVersion.value = _dataVersion.value + 1L
        onLocalChange?.invoke()
    }

    private fun writableDb(): SQLiteDatabase = helper.writableDatabase
    private fun readableDb(): SQLiteDatabase = helper.readableDatabase

    // ======================== ACADEMIC ========================

    suspend fun getSemesters(): List<Semester> = withContext(Dispatchers.IO) {
        val list = mutableListOf<Semester>()
        readableDb().rawQuery(
            "SELECT id, name, code, start_date, end_date, is_current, is_archived FROM semesters WHERE is_deleted = 0 ORDER BY is_current DESC, start_date DESC",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += Semester(
                    id = c.getString(0),
                    name = c.getString(1),
                    code = c.getString(2),
                    startDateIso = c.getString(3),
                    endDateIso = c.getString(4),
                    isCurrent = c.getInt(5) == 1,
                    isArchived = c.getInt(6) == 1
                )
            }
        }
        list
    }

    suspend fun saveSemester(semester: Semester) = withContext(Dispatchers.IO) {
        if (semester.name.isBlank()) throw DomainValidationException("Semester name is required.")
        if (semester.endDateIso < semester.startDateIso) throw DomainValidationException("End date cannot precede start date.")

        val now = System.currentTimeMillis()
        val db = writableDb()
        db.beginTransaction()
        try {
            if (semester.isCurrent) {
                db.execSQL("UPDATE semesters SET is_current = 0, updated_at_utc = ? WHERE is_deleted = 0", arrayOf<Any?>(now))
            }
            val cv = ContentValues().apply {
                put("id", semester.id)
                put("name", semester.name.trim())
                put("code", semester.code.trim())
                put("start_date", semester.startDateIso)
                put("end_date", semester.endDateIso)
                put("is_current", if (semester.isCurrent) 1 else 0)
                put("is_archived", if (semester.isArchived) 1 else 0)
                put("created_at_utc", now)
                put("updated_at_utc", now)
                put("is_deleted", 0)
            }
            db.insertWithOnConflict("semesters", null, cv, SQLiteDatabase.CONFLICT_REPLACE)
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
        notifyChanged()
    }

    suspend fun deleteSemesterSafely(id: String) = withContext(Dispatchers.IO) {
        val db = writableDb()
        var total = 0
        var active = 0
        db.rawQuery("SELECT COUNT(*), COALESCE(SUM(CASE WHEN is_archived = 0 THEN 1 ELSE 0 END), 0) FROM courses WHERE semester_id = ? AND is_deleted = 0", arrayOf(id)).use { c ->
            if (c.moveToFirst()) {
                total = c.getInt(0)
                active = c.getInt(1)
            }
        }
        if (total > 0) {
            if (active == 0) {
                throw DomainValidationException("This semester still contains archived course(s). Enable 'Show Archived' in Courses to delete or restore them first.")
            }
            throw DomainValidationException("Cannot delete a semester that has courses. Delete its courses first or archive it.")
        }
        db.execSQL("UPDATE semesters SET is_deleted = 1, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(System.currentTimeMillis(), id))
        notifyChanged()
    }

    suspend fun getCourses(includeArchived: Boolean = false): List<Course> = withContext(Dispatchers.IO) {
        val list = mutableListOf<Course>()
        val sql = if (includeArchived) {
            "SELECT id, semester_id, code, name, credit, instructor, description, color_hex, is_archived FROM courses WHERE is_deleted = 0 ORDER BY code"
        } else {
            "SELECT id, semester_id, code, name, credit, instructor, description, color_hex, is_archived FROM courses WHERE is_deleted = 0 AND is_archived = 0 ORDER BY code"
        }
        readableDb().rawQuery(sql, null).use { c ->
            while (c.moveToNext()) {
                list += Course(
                    id = c.getString(0),
                    semesterId = c.getString(1),
                    code = c.getString(2),
                    name = c.getString(3),
                    credit = c.getDouble(4),
                    instructor = c.getString(5),
                    description = c.getString(6),
                    colorHex = c.getString(7),
                    isArchived = c.getInt(8) == 1
                )
            }
        }
        list
    }

    suspend fun saveCourse(course: Course) = withContext(Dispatchers.IO) {
        if (course.code.isBlank() || course.name.isBlank()) throw DomainValidationException("Course code and name are required.")
        val now = System.currentTimeMillis()
        writableDb().insertWithOnConflict("courses", null, ContentValues().apply {
            put("id", course.id)
            put("semester_id", course.semesterId)
            put("code", course.code.trim().uppercase())
            put("name", course.name.trim())
            put("credit", course.credit)
            put("instructor", course.instructor.trim())
            put("description", course.description.trim())
            put("color_hex", course.colorHex)
            put("is_archived", if (course.isArchived) 1 else 0)
            put("created_at_utc", now)
            put("updated_at_utc", now)
            put("is_deleted", 0)
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    suspend fun toggleArchiveCourse(id: String, archive: Boolean) = withContext(Dispatchers.IO) {
        writableDb().execSQL(
            "UPDATE courses SET is_archived = ?, updated_at_utc = ? WHERE id = ?",
            arrayOf<Any?>(if (archive) 1 else 0, System.currentTimeMillis(), id)
        )
        notifyChanged()
    }

    suspend fun deleteCourseSafely(id: String) = withContext(Dispatchers.IO) {
        val db = writableDb()
        fun countIn(table: String): Int =
            db.rawQuery("SELECT COUNT(*) FROM $table WHERE course_id = ? AND is_deleted = 0", arrayOf(id)).use { c ->
                if (c.moveToFirst()) c.getInt(0) else 0
            }
        if (countIn("assignments") > 0 || countIn("examinations") > 0 || countIn("study_sessions") > 0) {
            throw DomainValidationException("Cannot delete a course that has assignments, exams, or study sessions. Archive it instead.")
        }
        db.execSQL("UPDATE courses SET is_deleted = 1, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(System.currentTimeMillis(), id))
        notifyChanged()
    }

    suspend fun getAssignments(): List<Assignment> = withContext(Dispatchers.IO) {
        val list = mutableListOf<Assignment>()
        readableDb().rawQuery(
            "SELECT id, course_id, title, description, type, due_at_utc, priority, status, completion_percent, notes, is_archived FROM assignments WHERE is_deleted = 0 AND is_archived = 0 ORDER BY due_at_utc",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += Assignment(
                    id = c.getString(0),
                    courseId = c.getString(1),
                    title = c.getString(2),
                    description = c.getString(3),
                    type = AssignmentType.valueOf(c.getString(4)),
                    dueAtUtcMillis = c.getLong(5),
                    priority = PriorityLevel.valueOf(c.getString(6)),
                    status = AssignmentStatus.valueOf(c.getString(7)),
                    completionPercent = c.getInt(8),
                    notes = c.getString(9),
                    isArchived = c.getInt(10) == 1
                )
            }
        }
        list
    }

    suspend fun saveAssignment(assignment: Assignment) = withContext(Dispatchers.IO) {
        if (assignment.title.isBlank()) throw DomainValidationException("Assignment title is required.")
        val now = System.currentTimeMillis()
        val finalPct = if (assignment.status == AssignmentStatus.Completed || assignment.status == AssignmentStatus.Submitted) 100 else assignment.completionPercent.coerceIn(0, 100)
        writableDb().insertWithOnConflict("assignments", null, ContentValues().apply {
            put("id", assignment.id)
            put("course_id", assignment.courseId)
            put("title", assignment.title.trim())
            put("description", assignment.description.trim())
            put("type", assignment.type.name)
            put("due_at_utc", assignment.dueAtUtcMillis)
            put("priority", assignment.priority.name)
            put("status", assignment.status.name)
            put("completion_percent", finalPct)
            put("notes", assignment.notes.trim())
            put("is_archived", if (assignment.isArchived) 1 else 0)
            put("created_at_utc", now)
            put("updated_at_utc", now)
            put("is_deleted", 0)
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    suspend fun markAssignmentSubmitted(id: String) = withContext(Dispatchers.IO) {
        writableDb().execSQL(
            "UPDATE assignments SET status = ?, completion_percent = 100, updated_at_utc = ? WHERE id = ?",
            arrayOf<Any?>(AssignmentStatus.Submitted.name, System.currentTimeMillis(), id)
        )
        notifyChanged()
    }

    suspend fun archiveAssignment(id: String) = withContext(Dispatchers.IO) {
        writableDb().execSQL(
            "UPDATE assignments SET is_archived = 1, updated_at_utc = ? WHERE id = ?",
            arrayOf<Any?>(System.currentTimeMillis(), id)
        )
        notifyChanged()
    }

    suspend fun getExaminations(): List<Examination> = withContext(Dispatchers.IO) {
        val list = mutableListOf<Examination>()
        readableDb().rawQuery(
            "SELECT id, course_id, title, type, exam_at_utc, duration_minutes, location, is_completed FROM examinations WHERE is_deleted = 0 ORDER BY is_completed ASC, exam_at_utc ASC",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += Examination(
                    id = c.getString(0),
                    courseId = c.getString(1),
                    title = c.getString(2),
                    type = ExaminationType.valueOf(c.getString(3)),
                    examAtUtcMillis = c.getLong(4),
                    durationMinutes = c.getInt(5),
                    location = c.getString(6),
                    isCompleted = c.getInt(7) == 1
                )
            }
        }
        list
    }

    suspend fun saveExamination(exam: Examination) = withContext(Dispatchers.IO) {
        if (exam.title.isBlank()) throw DomainValidationException("Examination title is required.")
        val now = System.currentTimeMillis()
        writableDb().insertWithOnConflict("examinations", null, ContentValues().apply {
            put("id", exam.id)
            put("course_id", exam.courseId)
            put("title", exam.title.trim())
            put("type", exam.type.name)
            put("exam_at_utc", exam.examAtUtcMillis)
            put("duration_minutes", exam.durationMinutes.coerceAtLeast(15))
            put("location", exam.location.trim())
            put("is_completed", if (exam.isCompleted) 1 else 0)
            put("created_at_utc", now)
            put("updated_at_utc", now)
            put("is_deleted", 0)
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    suspend fun deleteExamination(id: String) = withContext(Dispatchers.IO) {
        writableDb().execSQL("UPDATE examinations SET is_deleted = 1, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(System.currentTimeMillis(), id))
        notifyChanged()
    }

    // ======================== FINANCE ========================

    suspend fun getCategories(): List<TransactionCategory> = withContext(Dispatchers.IO) {
        val list = mutableListOf<TransactionCategory>()
        readableDb().rawQuery(
            "SELECT id, name, type, color_hex, is_system_default FROM transaction_categories WHERE is_deleted = 0 ORDER BY type, name",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += TransactionCategory(
                    id = c.getString(0),
                    name = c.getString(1),
                    type = TransactionType.valueOf(c.getString(2)),
                    colorHex = c.getString(3),
                    isSystemDefault = c.getInt(4) == 1
                )
            }
        }
        list
    }

    suspend fun saveCategory(category: TransactionCategory) = withContext(Dispatchers.IO) {
        if (category.name.isBlank()) throw DomainValidationException("Category name is required.")
        writableDb().insertWithOnConflict("transaction_categories", null, ContentValues().apply {
            put("id", category.id)
            put("name", category.name.trim())
            put("type", category.type.name)
            put("color_hex", category.colorHex)
            put("is_system_default", if (category.isSystemDefault) 1 else 0)
            put("updated_at_utc", System.currentTimeMillis())
            put("is_deleted", 0)
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    suspend fun getTransactions(): List<FinancialTransaction> = withContext(Dispatchers.IO) {
        val list = mutableListOf<FinancialTransaction>()
        readableDb().rawQuery(
            "SELECT id, type, amount_minor, currency_code, category_id, category_name_snapshot, transaction_at_utc, payment_method, description, notes, savings_goal_id FROM financial_transactions WHERE is_deleted = 0 ORDER BY transaction_at_utc DESC, created_at_utc DESC",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += FinancialTransaction(
                    id = c.getString(0),
                    type = TransactionType.valueOf(c.getString(1)),
                    amountMinor = c.getLong(2),
                    currencyCode = c.getString(3),
                    categoryId = c.getString(4),
                    categoryNameSnapshot = c.getString(5),
                    transactionAtUtcMillis = c.getLong(6),
                    paymentMethod = PaymentMethod.valueOf(c.getString(7)),
                    description = c.getString(8),
                    notes = c.getString(9),
                    savingsGoalId = c.getString(10)
                )
            }
        }
        list
    }

    suspend fun saveTransaction(tx: FinancialTransaction) = withContext(Dispatchers.IO) {
        DomainRules.validatePositiveAmount(tx.amountMinor)
        if (tx.description.isBlank()) throw DomainValidationException("Description is required.")

        val now = System.currentTimeMillis()
        val db = writableDb()
        db.beginTransaction()
        try {
            db.insertWithOnConflict("financial_transactions", null, ContentValues().apply {
                put("id", tx.id)
                put("type", tx.type.name)
                put("amount_minor", tx.amountMinor)
                put("currency_code", tx.currencyCode)
                put("category_id", tx.categoryId)
                put("category_name_snapshot", tx.categoryNameSnapshot)
                put("transaction_at_utc", tx.transactionAtUtcMillis)
                put("payment_method", tx.paymentMethod.name)
                put("description", tx.description.trim())
                put("notes", tx.notes.trim())
                put("savings_goal_id", tx.savingsGoalId)
                put("created_at_utc", now)
                put("updated_at_utc", now)
                put("is_deleted", 0)
            }, SQLiteDatabase.CONFLICT_REPLACE)

            if (!tx.savingsGoalId.isNullOrBlank()) {
                db.execSQL(
                    "UPDATE savings_goals SET current_minor = current_minor + ?, is_completed = CASE WHEN (current_minor + ?) >= target_minor THEN 1 ELSE 0 END, updated_at_utc = ? WHERE id = ?",
                    arrayOf<Any?>(tx.amountMinor, tx.amountMinor, now, tx.savingsGoalId)
                )
            }
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
        notifyChanged()
    }

    suspend fun deleteTransaction(id: String) = withContext(Dispatchers.IO) {
        writableDb().execSQL("UPDATE financial_transactions SET is_deleted = 1, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(System.currentTimeMillis(), id))
        notifyChanged()
    }

    suspend fun getBudgets(year: Int, month: Int): List<Budget> = withContext(Dispatchers.IO) {
        val list = mutableListOf<Budget>()
        readableDb().rawQuery(
            "SELECT id, category_id, year, month, limit_minor, alert_threshold_percent FROM budgets WHERE is_deleted = 0 AND year = ? AND month = ?",
            arrayOf(year.toString(), month.toString())
        ).use { c ->
            while (c.moveToNext()) {
                list += Budget(
                    id = c.getString(0),
                    categoryId = c.getString(1),
                    year = c.getInt(2),
                    month = c.getInt(3),
                    limitMinor = c.getLong(4),
                    alertThresholdPercent = c.getInt(5)
                )
            }
        }
        list
    }

    suspend fun saveBudget(budget: Budget) = withContext(Dispatchers.IO) {
        DomainRules.validatePositiveAmount(budget.limitMinor)
        writableDb().insertWithOnConflict("budgets", null, ContentValues().apply {
            put("id", budget.id)
            put("category_id", budget.categoryId)
            put("year", budget.year)
            put("month", budget.month)
            put("limit_minor", budget.limitMinor)
            put("alert_threshold_percent", budget.alertThresholdPercent.coerceIn(1, 100))
            put("updated_at_utc", System.currentTimeMillis())
            put("is_deleted", 0)
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    suspend fun deleteBudget(id: String) = withContext(Dispatchers.IO) {
        writableDb().execSQL("UPDATE budgets SET is_deleted = 1, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(System.currentTimeMillis(), id))
        notifyChanged()
    }

    suspend fun getSavingsGoals(): List<SavingsGoal> = withContext(Dispatchers.IO) {
        val list = mutableListOf<SavingsGoal>()
        readableDb().rawQuery(
            "SELECT id, title, target_minor, current_minor, target_date, color_hex, is_completed FROM savings_goals WHERE is_deleted = 0 ORDER BY is_completed ASC",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += SavingsGoal(
                    id = c.getString(0),
                    title = c.getString(1),
                    targetMinor = c.getLong(2),
                    currentMinor = c.getLong(3),
                    targetDateIso = c.getString(4),
                    colorHex = c.getString(5),
                    isCompleted = c.getInt(6) == 1
                )
            }
        }
        list
    }

    suspend fun saveSavingsGoal(goal: SavingsGoal) = withContext(Dispatchers.IO) {
        if (goal.title.isBlank()) throw DomainValidationException("Goal title is required.")
        DomainRules.validatePositiveAmount(goal.targetMinor)
        writableDb().insertWithOnConflict("savings_goals", null, ContentValues().apply {
            put("id", goal.id)
            put("title", goal.title.trim())
            put("target_minor", goal.targetMinor)
            put("current_minor", goal.currentMinor)
            put("target_date", goal.targetDateIso)
            put("color_hex", goal.colorHex)
            put("is_completed", if (goal.currentMinor >= goal.targetMinor) 1 else 0)
            put("updated_at_utc", System.currentTimeMillis())
            put("is_deleted", 0)
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    suspend fun contributeSavingsGoal(goalId: String, amountMinor: Long) = withContext(Dispatchers.IO) {
        DomainRules.validatePositiveAmount(amountMinor)
        val db = writableDb()
        db.beginTransaction()
        try {
            db.execSQL(
                "UPDATE savings_goals SET current_minor = current_minor + ?, is_completed = CASE WHEN (current_minor + ?) >= target_minor THEN 1 ELSE 0 END, updated_at_utc = ? WHERE id = ?",
                arrayOf<Any?>(amountMinor, amountMinor, System.currentTimeMillis(), goalId)
            )
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
        notifyChanged()
    }

    // ======================== STUDY OBSERVER ========================

    suspend fun getStudySessions(): List<StudySession> = withContext(Dispatchers.IO) {
        val list = mutableListOf<StudySession>()
        readableDb().rawQuery(
            "SELECT id, course_id, assignment_id, mode, status, start_at_utc, end_at_utc, active_seconds, idle_seconds, paused_seconds, pomodoro_cycles, notes FROM study_sessions WHERE is_deleted = 0 AND status != 'Discarded' ORDER BY start_at_utc DESC",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += StudySession(
                    id = c.getString(0),
                    courseId = c.getString(1),
                    assignmentId = c.getString(2),
                    mode = StudySessionMode.valueOf(c.getString(3)),
                    status = StudySessionStatus.valueOf(c.getString(4)),
                    startAtUtcMillis = c.getLong(5),
                    endAtUtcMillis = if (c.isNull(6)) null else c.getLong(6),
                    activeSeconds = c.getInt(7),
                    idleSeconds = c.getInt(8),
                    pausedSeconds = c.getInt(9),
                    pomodoroCycles = c.getInt(10),
                    notes = c.getString(11)
                )
            }
        }
        list
    }

    suspend fun saveStudySession(session: StudySession) = withContext(Dispatchers.IO) {
        writableDb().insertWithOnConflict("study_sessions", null, ContentValues().apply {
            put("id", session.id)
            put("course_id", session.courseId)
            put("assignment_id", session.assignmentId)
            put("mode", session.mode.name)
            put("status", session.status.name)
            put("start_at_utc", session.startAtUtcMillis)
            put("end_at_utc", session.endAtUtcMillis)
            put("active_seconds", session.activeSeconds.coerceAtLeast(0))
            put("idle_seconds", session.idleSeconds.coerceAtLeast(0))
            put("paused_seconds", session.pausedSeconds.coerceAtLeast(0))
            put("pomodoro_cycles", session.pomodoroCycles.coerceAtLeast(0))
            put("notes", session.notes.trim())
            put("updated_at_utc", System.currentTimeMillis())
            put("is_deleted", 0)
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    suspend fun discardStudySession(id: String) = withContext(Dispatchers.IO) {
        writableDb().execSQL("UPDATE study_sessions SET status = 'Discarded', updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(System.currentTimeMillis(), id))
        notifyChanged()
    }

    suspend fun getStudyGoal(): StudyGoal = withContext(Dispatchers.IO) {
        readableDb().rawQuery("SELECT id, title, daily_target_minutes, weekly_target_minutes FROM study_goals LIMIT 1", null).use { c ->
            if (c.moveToFirst()) {
                return@withContext StudyGoal(c.getString(0), c.getString(1), c.getInt(2), c.getInt(3))
            }
        }
        StudyGoal()
    }

    suspend fun saveStudyGoal(dailyMinutes: Int, weeklyMinutes: Int) = withContext(Dispatchers.IO) {
        val current = getStudyGoal()
        writableDb().insertWithOnConflict("study_goals", null, ContentValues().apply {
            put("id", current.id)
            put("title", current.title)
            put("daily_target_minutes", dailyMinutes.coerceAtLeast(10))
            put("weekly_target_minutes", weeklyMinutes.coerceAtLeast(60))
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    // ======================== PLANNER ========================

    suspend fun getTasks(): List<PlannerTask> = withContext(Dispatchers.IO) {
        val list = mutableListOf<PlannerTask>()
        readableDb().rawQuery(
            "SELECT id, title, description, category_tag, scheduled_date, start_time, priority, is_completed, recurrence, linked_assignment_id, color_hex FROM planner_tasks WHERE is_deleted = 0 ORDER BY is_completed ASC, scheduled_date ASC, start_time ASC",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += PlannerTask(
                    id = c.getString(0),
                    title = c.getString(1),
                    description = c.getString(2),
                    categoryTag = c.getString(3),
                    scheduledDateIso = c.getString(4),
                    startTimeText = c.getString(5),
                    priority = PriorityLevel.valueOf(c.getString(6)),
                    isCompleted = c.getInt(7) == 1,
                    recurrence = TaskRecurrence.valueOf(c.getString(8)),
                    linkedAssignmentId = c.getString(9),
                    colorHex = c.getString(10)
                )
            }
        }
        list
    }

    suspend fun saveTask(task: PlannerTask) = withContext(Dispatchers.IO) {
        if (task.title.isBlank()) throw DomainValidationException("Task title is required.")
        writableDb().insertWithOnConflict("planner_tasks", null, ContentValues().apply {
            put("id", task.id)
            put("title", task.title.trim())
            put("description", task.description.trim())
            put("category_tag", task.categoryTag)
            put("scheduled_date", task.scheduledDateIso)
            put("start_time", task.startTimeText)
            put("priority", task.priority.name)
            put("is_completed", if (task.isCompleted) 1 else 0)
            put("recurrence", task.recurrence.name)
            put("linked_assignment_id", task.linkedAssignmentId)
            put("color_hex", task.colorHex)
            put("updated_at_utc", System.currentTimeMillis())
            put("is_deleted", 0)
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    suspend fun toggleTask(task: PlannerTask) = withContext(Dispatchers.IO) {
        val newCompleted = !task.isCompleted
        val now = System.currentTimeMillis()
        val db = writableDb()
        db.beginTransaction()
        try {
            db.execSQL("UPDATE planner_tasks SET is_completed = ?, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(if (newCompleted) 1 else 0, now, task.id))
            if (newCompleted && task.recurrence != TaskRecurrence.None) {
                val nextDate = DomainRules.nextRecurringDate(task.scheduledDateIso, task.recurrence)
                if (nextDate != null) {
                    db.insert("planner_tasks", null, ContentValues().apply {
                        put("id", UUID.randomUUID().toString())
                        put("title", task.title)
                        put("description", task.description)
                        put("category_tag", task.categoryTag)
                        put("scheduled_date", nextDate)
                        put("start_time", task.startTimeText)
                        put("priority", task.priority.name)
                        put("is_completed", 0)
                        put("recurrence", task.recurrence.name)
                        put("linked_assignment_id", task.linkedAssignmentId)
                        put("color_hex", task.colorHex)
                        put("updated_at_utc", now)
                        put("is_deleted", 0)
                    })
                }
            }
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
        notifyChanged()
    }

    suspend fun deleteTask(id: String) = withContext(Dispatchers.IO) {
        writableDb().execSQL("UPDATE planner_tasks SET is_deleted = 1, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(System.currentTimeMillis(), id))
        notifyChanged()
    }

    suspend fun getNotes(): List<NoteItem> = withContext(Dispatchers.IO) {
        val list = mutableListOf<NoteItem>()
        readableDb().rawQuery(
            "SELECT id, title, content, course_id, is_pinned, tags_csv, updated_at_utc FROM notes WHERE is_deleted = 0 ORDER BY is_pinned DESC, updated_at_utc DESC",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += NoteItem(
                    id = c.getString(0),
                    title = c.getString(1),
                    content = c.getString(2),
                    courseId = c.getString(3),
                    isPinned = c.getInt(4) == 1,
                    tagsCsv = c.getString(5),
                    updatedAtUtcMillis = c.getLong(6)
                )
            }
        }
        list
    }

    suspend fun saveNote(note: NoteItem) = withContext(Dispatchers.IO) {
        if (note.title.isBlank()) throw DomainValidationException("Note title is required.")
        writableDb().insertWithOnConflict("notes", null, ContentValues().apply {
            put("id", note.id)
            put("title", note.title.trim())
            put("content", note.content)
            put("course_id", note.courseId)
            put("is_pinned", if (note.isPinned) 1 else 0)
            put("tags_csv", note.tagsCsv.trim())
            put("updated_at_utc", System.currentTimeMillis())
            put("is_deleted", 0)
        }, SQLiteDatabase.CONFLICT_REPLACE)
        notifyChanged()
    }

    suspend fun deleteNote(id: String) = withContext(Dispatchers.IO) {
        writableDb().execSQL("UPDATE notes SET is_deleted = 1, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(System.currentTimeMillis(), id))
        notifyChanged()
    }

    suspend fun getHabits(): List<Habit> = withContext(Dispatchers.IO) {
        val list = mutableListOf<Habit>()
        readableDb().rawQuery("SELECT id, title, color_hex FROM habits WHERE is_deleted = 0 ORDER BY title", null).use { c ->
            while (c.moveToNext()) {
                list += Habit(c.getString(0), c.getString(1), c.getString(2))
            }
        }
        list
    }

    suspend fun saveHabit(title: String) = withContext(Dispatchers.IO) {
        if (title.isBlank()) throw DomainValidationException("Habit title is required.")
        writableDb().insert("habits", null, ContentValues().apply {
            put("id", UUID.randomUUID().toString())
            put("title", title.trim())
            put("color_hex", "#97D8C8")
            put("updated_at_utc", System.currentTimeMillis())
            put("is_deleted", 0)
        })
        notifyChanged()
    }

    suspend fun getHabitRecordsSince(startDateIso: String): List<HabitRecord> = withContext(Dispatchers.IO) {
        val list = mutableListOf<HabitRecord>()
        readableDb().rawQuery(
            "SELECT id, habit_id, date_iso, is_completed FROM habit_records WHERE date_iso >= ?",
            arrayOf(startDateIso)
        ).use { c ->
            while (c.moveToNext()) {
                list += HabitRecord(c.getString(0), c.getString(1), c.getString(2), c.getInt(3) == 1)
            }
        }
        list
    }

    suspend fun toggleHabitForDate(habitId: String, dateIso: String) = withContext(Dispatchers.IO) {
        val db = writableDb()
        var existingId: String? = null
        var existingDone = false
        db.rawQuery(
            "SELECT id, is_completed FROM habit_records WHERE habit_id = ? AND date_iso = ?",
            arrayOf(habitId, dateIso)
        ).use { c ->
            if (c.moveToFirst()) {
                existingId = c.getString(0)
                existingDone = c.getInt(1) == 1
            }
        }
        val now = System.currentTimeMillis()
        if (existingId == null) {
            db.insert("habit_records", null, ContentValues().apply {
                put("id", UUID.randomUUID().toString())
                put("habit_id", habitId)
                put("date_iso", dateIso)
                put("is_completed", 1)
                put("updated_at_utc", now)
            })
        } else {
            db.execSQL("UPDATE habit_records SET is_completed = ?, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(if (existingDone) 0 else 1, now, existingId))
        }
        notifyChanged()
    }

    suspend fun getReminders(): List<ReminderItem> = withContext(Dispatchers.IO) {
        val list = mutableListOf<ReminderItem>()
        readableDb().rawQuery(
            "SELECT id, title, remind_at_utc, is_dismissed FROM reminders WHERE is_deleted = 0 AND is_dismissed = 0 ORDER BY remind_at_utc ASC",
            null
        ).use { c ->
            while (c.moveToNext()) {
                list += ReminderItem(c.getString(0), c.getString(1), c.getLong(2), c.getInt(3) == 1)
            }
        }
        list
    }

    suspend fun saveReminder(title: String, remindAtUtcMillis: Long) = withContext(Dispatchers.IO) {
        if (title.isBlank()) throw DomainValidationException("Reminder title is required.")
        writableDb().insert("reminders", null, ContentValues().apply {
            put("id", UUID.randomUUID().toString())
            put("title", title.trim())
            put("remind_at_utc", remindAtUtcMillis)
            put("is_dismissed", 0)
            put("updated_at_utc", System.currentTimeMillis())
            put("is_deleted", 0)
        })
        notifyChanged()
    }

    suspend fun dismissReminder(id: String) = withContext(Dispatchers.IO) {
        writableDb().execSQL("UPDATE reminders SET is_dismissed = 1, updated_at_utc = ? WHERE id = ?", arrayOf<Any?>(System.currentTimeMillis(), id))
        notifyChanged()
    }

    // ======================== SETTINGS, BACKUP & REPORTS ========================

    suspend fun getSettings(): AppSettings = withContext(Dispatchers.IO) {
        val map = mutableMapOf<String, String>()
        readableDb().rawQuery("SELECT key, value FROM app_settings", null).use { c ->
            while (c.moveToNext()) map[c.getString(0)] = c.getString(1)
        }
        AppSettings(
            themeMode = runCatching { AppThemeMode.valueOf(map["theme_mode"] ?: "Dark") }.getOrDefault(AppThemeMode.Dark),
            currencySymbol = map["currency_symbol"] ?: "৳",
            currencyCode = map["currency_code"] ?: "BDT",
            displayName = map["display_name"] ?: "Scholar",
            pomodoroFocusMinutes = map["pomodoro_focus_minutes"]?.toIntOrNull() ?: 25,
            pomodoroShortBreakMinutes = map["pomodoro_short_break_minutes"]?.toIntOrNull() ?: 5,
            pomodoroLongBreakMinutes = map["pomodoro_long_break_minutes"]?.toIntOrNull() ?: 15,
            notificationsEnabled = map["notifications_enabled"]?.toBooleanStrictOrNull() ?: true
        )
    }

    suspend fun saveSettings(settings: AppSettings) = withContext(Dispatchers.IO) {
        val db = writableDb()
        val prevMap = mutableMapOf<String, String>()
        db.rawQuery("SELECT key, value FROM app_settings WHERE key IN ('display_name', 'display_name_sync_version')", null).use { c ->
            while (c.moveToNext()) prevMap[c.getString(0)] = c.getString(1)
        }
        val cleanName = settings.displayName.trim().ifBlank { "Scholar" }
        val prevName = prevMap["display_name"] ?: "Scholar"
        val prevVer = prevMap["display_name_sync_version"]?.toLongOrNull() ?: 1L

        val pairs = mutableMapOf(
            "theme_mode" to settings.themeMode.name,
            "currency_symbol" to settings.currencySymbol.ifBlank { "৳" },
            "currency_code" to settings.currencyCode.ifBlank { "BDT" }.uppercase(),
            "display_name" to cleanName,
            "pomodoro_focus_minutes" to settings.pomodoroFocusMinutes.coerceIn(5, 120).toString(),
            "pomodoro_short_break_minutes" to settings.pomodoroShortBreakMinutes.coerceIn(1, 30).toString(),
            "pomodoro_long_break_minutes" to settings.pomodoroLongBreakMinutes.coerceIn(5, 60).toString(),
            "notifications_enabled" to settings.notificationsEnabled.toString()
        )
        if (cleanName != prevName || !prevName.equals("Scholar", ignoreCase = true)) {
            pairs["display_name_updated_utc"] = System.currentTimeMillis().toString()
            pairs["display_name_sync_version"] = (prevVer + 1L).toString()
        }
        db.beginTransaction()
        try {
            pairs.forEach { (k, v) ->
                db.insertWithOnConflict("app_settings", null, ContentValues().apply {
                    put("key", k)
                    put("value", v)
                }, SQLiteDatabase.CONFLICT_REPLACE)
            }
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
        notifyChanged()
    }

    suspend fun backupDatabaseToUri(uri: Uri) = withContext(Dispatchers.IO) {
        writableDb().rawQuery("PRAGMA wal_checkpoint(FULL)", null).close()
        val dbFile = context.getDatabasePath(PersonalOsDbHelper.DB_NAME)
        context.contentResolver.openOutputStream(uri)?.use { out ->
            dbFile.inputStream().use { input -> input.copyTo(out) }
        } ?: throw IllegalStateException("Unable to open backup destination.")
    }

    suspend fun restoreDatabaseFromUri(uri: Uri) = withContext(Dispatchers.IO) {
        val tempFile = File(context.cacheDir, "restore_candidate.db")
        context.contentResolver.openInputStream(uri)?.use { input ->
            FileOutputStream(tempFile).use { out -> input.copyTo(out) }
        } ?: throw IllegalStateException("Unable to read backup file.")

        if (tempFile.length() < 4096) {
            tempFile.delete()
            throw DomainValidationException("Selected file is not a valid PersonalOS backup.")
        }

        // Validate integrity before replacing live DB
        val checkDb = SQLiteDatabase.openDatabase(tempFile.absolutePath, null, SQLiteDatabase.OPEN_READONLY)
        try {
            checkDb.rawQuery("PRAGMA integrity_check", null).use { c ->
                if (!c.moveToFirst() || !c.getString(0).equals("ok", ignoreCase = true)) {
                    throw DomainValidationException("SQLite integrity check failed.")
                }
            }
            checkDb.rawQuery(
                "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('semesters','courses','financial_transactions','study_sessions')",
                null
            ).use { c ->
                if (!c.moveToFirst() || c.getInt(0) < 4) {
                    throw DomainValidationException("Backup does not contain PersonalOS tables.")
                }
            }
        } finally {
            checkDb.close()
        }

        val liveDbFile = context.getDatabasePath(PersonalOsDbHelper.DB_NAME)
        helper.close()
        File(liveDbFile.absolutePath + "-wal").delete()
        File(liveDbFile.absolutePath + "-shm").delete()
        tempFile.copyTo(liveDbFile, overwrite = true)
        tempFile.delete()

        helper = PersonalOsDbHelper(context)
        notifyChanged()
    }

    suspend fun exportSummaryPdfReport(): File = withContext(Dispatchers.IO) {
        val settings = getSettings()
        val txs = getTransactions()
        val courses = getCourses()
        val sessions = getStudySessions()
        val balance = DomainRules.calculateLifetimeBalanceMinor(txs)
        val totalStudyMins = sessions.sumOf { it.netStudySeconds } / 60
        val pdfCurrency = if (settings.currencySymbol == "৳") "BDT " else settings.currencySymbol

        val dir = File(context.cacheDir, "exports").apply { mkdirs() }
        val file = File(dir, "PersonalOS_Report_${System.currentTimeMillis()}.pdf")

        val doc = PdfDocument()
        val pageInfo = PdfDocument.PageInfo.Builder(595, 842, 1).create()
        val page = doc.startPage(pageInfo)
        val canvas = page.canvas

        val titlePaint = Paint().apply {
            color = Color.parseColor("#172554")
            textSize = 20f
            isFakeBoldText = true
        }
        val sectionPaint = Paint().apply {
            color = Color.parseColor("#0F172A")
            textSize = 14f
            isFakeBoldText = true
        }
        val bodyPaint = Paint().apply {
            color = Color.parseColor("#334155")
            textSize = 11.5f
        }

        var y = 52f
        canvas.drawText("PersonalOS · Academic, Finance & Study Summary", 40f, y, titlePaint)
        y += 28f
        canvas.drawText("Scholar: ${settings.displayName}   |   Lifetime Balance: ${formatMoney(balance, pdfCurrency)}", 40f, y, bodyPaint)
        y += 20f
        canvas.drawText("Active Courses: ${courses.size}   |   Total Logged Study: $totalStudyMins min", 40f, y, bodyPaint)
        y += 32f

        canvas.drawText("Recent Transactions", 40f, y, sectionPaint)
        y += 20f
        txs.take(15).forEach { tx ->
            if (y < 780f) {
                val sign = if (tx.type == TransactionType.Income) "+" else "-"
                canvas.drawText("$sign ${formatMoney(tx.amountMinor, pdfCurrency)}  ·  ${tx.categoryNameSnapshot}  ·  ${tx.description}", 44f, y, bodyPaint)
                y += 18f
            }
        }

        doc.finishPage(page)
        FileOutputStream(file).use { doc.writeTo(it) }
        doc.close()
        file
    }

    suspend fun exportTransactionsCsv(): File = withContext(Dispatchers.IO) {
        val txs = getTransactions()
        val dir = File(context.cacheDir, "exports").apply { mkdirs() }
        val file = File(dir, "PersonalOS_Transactions_${System.currentTimeMillis()}.csv")
        val sb = StringBuilder("Type,Category,Description,PaymentMethod,Amount,Currency\n")
        txs.forEach { tx ->
            val major = java.math.BigDecimal.valueOf(tx.amountMinor, 2).toPlainString()
            sb.append("${tx.type},\"${tx.categoryNameSnapshot}\",\"${tx.description.replace("\"", "\"\"")}\",${tx.paymentMethod},$major,${tx.currencyCode}\n")
        }
        file.writeText(sb.toString())
        file
    }
}
