package com.fahim.personalos.ui

import android.app.Application
import android.net.Uri
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.fahim.personalos.PersonalOSApp
import com.fahim.personalos.domain.*
import com.fahim.personalos.ui.components.DailyBarData
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.*
import kotlinx.coroutines.launch
import java.io.File
import java.time.Instant
import java.time.LocalDate
import java.time.LocalDateTime
import java.time.YearMonth
import java.time.ZoneId
import java.time.format.TextStyle
import java.util.Locale

data class StudyTimerUiState(
    val isRunning: Boolean = false,
    val isPaused: Boolean = false,
    val isBreakPhase: Boolean = false,
    val mode: StudySessionMode = StudySessionMode.Pomodoro,
    val courseId: String? = null,
    val courseLabel: String = "General Study",
    val assignmentId: String? = null,
    val activeSeconds: Int = 0,
    val pausedSeconds: Int = 0,
    val phaseRemainingSeconds: Int = 25 * 60,
    val completedCycles: Int = 0,
    val startAtUtcMillis: Long = 0L,
    val notes: String = ""
) {
    val formattedClock: String
        get() {
            val sec = if (mode == StudySessionMode.Pomodoro) phaseRemainingSeconds.coerceAtLeast(0) else activeSeconds.coerceAtLeast(0)
            val h = sec / 3600
            val m = (sec % 3600) / 60
            val s = sec % 60
            return if (h > 0) String.format(Locale.US, "%02d:%02d:%02d", h, m, s)
            else String.format(Locale.US, "%02d:%02d", m, s)
        }

    val topBarText: String
        get() = when {
            !isRunning -> "Focus"
            isPaused -> "Paused · $formattedClock"
            isBreakPhase -> "Break · $formattedClock"
            else -> formattedClock
        }
}

data class PersonalOsUiState(
    val settings: AppSettings = AppSettings(),
    val semesters: List<Semester> = emptyList(),
    val courses: List<Course> = emptyList(),
    val assignments: List<Assignment> = emptyList(),
    val examinations: List<Examination> = emptyList(),
    val categories: List<TransactionCategory> = emptyList(),
    val transactions: List<FinancialTransaction> = emptyList(),
    val budgets: List<Budget> = emptyList(),
    val savingsGoals: List<SavingsGoal> = emptyList(),
    val studySessions: List<StudySession> = emptyList(),
    val studyGoal: StudyGoal = StudyGoal(),
    val tasks: List<PlannerTask> = emptyList(),
    val notes: List<NoteItem> = emptyList(),
    val habits: List<Habit> = emptyList(),
    val habitRecords: List<HabitRecord> = emptyList(),
    val reminders: List<ReminderItem> = emptyList(),
    val showArchivedCourses: Boolean = false,
    val selectedDashboardFilter: String = "All",
    val selectedCalendarDate: LocalDate = LocalDate.now(),
    val selectedFinanceMonth: YearMonth = YearMonth.now(),
    val isRefreshing: Boolean = false,
    val statusMessage: String? = null,
    val errorMessage: String? = null
) {
    val todayIso: String get() = LocalDate.now().toString()
    val tomorrowIso: String get() = LocalDate.now().plusDays(1).toString()

    val lifetimeBalanceMinor: Long get() = DomainRules.calculateLifetimeBalanceMinor(transactions)

    val monthIncomeMinor: Long
        get() = monthTransactions.filter { it.type == TransactionType.Income }.sumOf { it.amountMinor }

    val monthExpenseMinor: Long
        get() = monthTransactions.filter { it.type == TransactionType.Expense }.sumOf { it.amountMinor }

    val monthTransactions: List<FinancialTransaction>
        get() {
            val zone = ZoneId.systemDefault()
            return transactions.filter {
                val ym = YearMonth.from(Instant.ofEpochMilli(it.transactionAtUtcMillis).atZone(zone))
                ym == selectedFinanceMonth
            }
        }

    val todayTasks: List<PlannerTask>
        get() = tasks.filter {
            it.scheduledDateIso == todayIso &&
                (selectedDashboardFilter == "All" || it.categoryTag.equals(selectedDashboardFilter, true))
        }

    val tomorrowTasks: List<PlannerTask>
        get() = tasks.filter {
            it.scheduledDateIso == tomorrowIso &&
                (selectedDashboardFilter == "All" || it.categoryTag.equals(selectedDashboardFilter, true))
        }

    val weeklyHabitBars: List<DailyBarData>
        get() {
            val today = LocalDate.now()
            return (6 downTo 0).map { offset ->
                val d = today.minusDays(offset.toLong())
                val iso = d.toString()
                val pct = if (habits.isEmpty()) 0 else {
                    val done = habits.count { h -> habitRecords.any { r -> r.habitId == h.id && r.dateIso == iso && r.isCompleted } }
                    ((done.toDouble() / habits.size) * 100.0).toInt()
                }
                val dayLetter = d.dayOfWeek.getDisplayName(TextStyle.NARROW, Locale.US)
                DailyBarData("${d.dayOfMonth}$dayLetter", pct, d == today)
            }
        }

    val habitSuccessRatePercent: Int
        get() {
            if (habits.isEmpty()) return 0
            val today = LocalDate.now()
            var done = 0
            for (i in 0..6) {
                val iso = today.minusDays(i.toLong()).toString()
                done += habits.count { h -> habitRecords.any { r -> r.habitId == h.id && r.dateIso == iso && r.isCompleted } }
            }
            return ((done.toDouble() / (habits.size * 7)) * 100.0).toInt()
        }

    val todayStudyMinutes: Int
        get() {
            val today = LocalDate.now()
            val zone = ZoneId.systemDefault()
            return studySessions.filter {
                Instant.ofEpochMilli(it.startAtUtcMillis).atZone(zone).toLocalDate() == today
            }.sumOf { it.netStudySeconds } / 60
        }

    val weeklyStudyMinutes: Int
        get() {
            val weekStart = LocalDate.now().minusDays(6)
            val zone = ZoneId.systemDefault()
            return studySessions.filter {
                !Instant.ofEpochMilli(it.startAtUtcMillis).atZone(zone).toLocalDate().isBefore(weekStart)
            }.sumOf { it.netStudySeconds } / 60
        }

    val weeklyStudyBars: List<DailyBarData>
        get() {
            val today = LocalDate.now()
            val zone = ZoneId.systemDefault()
            val target = studyGoal.dailyTargetMinutes.coerceAtLeast(1)
            return (6 downTo 0).map { offset ->
                val d = today.minusDays(offset.toLong())
                val mins = studySessions.filter {
                    Instant.ofEpochMilli(it.startAtUtcMillis).atZone(zone).toLocalDate() == d
                }.sumOf { it.netStudySeconds } / 60
                val pct = ((mins.toDouble() / target) * 100.0).toInt().coerceIn(0, 100)
                val dayLetter = d.dayOfWeek.getDisplayName(TextStyle.NARROW, Locale.US)
                DailyBarData("${d.dayOfMonth}$dayLetter", pct, d == today)
            }
        }

    val studyStreakDays: Int
        get() {
            val zone = ZoneId.systemDefault()
            val activeDays = studySessions.groupBy {
                Instant.ofEpochMilli(it.startAtUtcMillis).atZone(zone).toLocalDate()
            }.filterValues { list -> list.sumOf { it.netStudySeconds } >= 900 }.keys

            var streak = 0
            var cursor = if (activeDays.contains(LocalDate.now())) LocalDate.now() else LocalDate.now().minusDays(1)
            while (activeDays.contains(cursor)) {
                streak++
                cursor = cursor.minusDays(1)
            }
            return streak
        }

    val overdueAssignmentsCount: Int
        get() {
            val now = System.currentTimeMillis()
            return assignments.count { DomainRules.evaluateAssignmentStatus(it, now) == AssignmentStatus.Overdue }
        }
}

class PersonalOsViewModel(application: Application) : AndroidViewModel(application) {
    private val app = application as PersonalOSApp
    private val repo = app.repository
    private val sync = app.syncManager

    private val _uiState = MutableStateFlow(PersonalOsUiState())
    val uiState: StateFlow<PersonalOsUiState> = _uiState.asStateFlow()

    val syncStatus = sync.status

    private val _timerState = MutableStateFlow(StudyTimerUiState())
    val timerState: StateFlow<StudyTimerUiState> = _timerState.asStateFlow()

    private var timerJob: Job? = null

    init {
        viewModelScope.launch {
            repo.dataVersion.collect { reloadAll() }
        }
    }

    fun clearMessages() {
        _uiState.update { it.copy(statusMessage = null, errorMessage = null) }
    }

    private fun runAction(successMessage: String? = null, block: suspend () -> Unit) {
        viewModelScope.launch {
            try {
                _uiState.update { it.copy(errorMessage = null, statusMessage = null) }
                block()
                if (!successMessage.isNullOrBlank()) {
                    _uiState.update { it.copy(statusMessage = successMessage) }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(errorMessage = e.message ?: "Operation failed.") }
            }
        }
    }

    private suspend fun reloadAll() {
        val thirtyDaysAgo = LocalDate.now().minusDays(30).toString()
        val settings = repo.getSettings()
        val ym = _uiState.value.selectedFinanceMonth
        val semesters = repo.getSemesters()
        val courses = repo.getCourses(includeArchived = _uiState.value.showArchivedCourses)
        val assignments = repo.getAssignments()
        val exams = repo.getExaminations()
        val categories = repo.getCategories()
        val transactions = repo.getTransactions()
        val budgets = repo.getBudgets(ym.year, ym.monthValue)
        val goals = repo.getSavingsGoals()
        val sessions = repo.getStudySessions()
        val studyGoal = repo.getStudyGoal()
        val tasks = repo.getTasks()
        val notes = repo.getNotes()
        val habits = repo.getHabits()
        val habitRecords = repo.getHabitRecordsSince(thirtyDaysAgo)
        val reminders = repo.getReminders()

        _uiState.update {
            it.copy(
                settings = settings,
                semesters = semesters,
                courses = courses,
                assignments = assignments,
                examinations = exams,
                categories = categories,
                transactions = transactions,
                budgets = budgets,
                savingsGoals = goals,
                studySessions = sessions,
                studyGoal = studyGoal,
                tasks = tasks,
                notes = notes,
                habits = habits,
                habitRecords = habitRecords,
                reminders = reminders
            )
        }

        if (!_timerState.value.isRunning) {
            _timerState.update { it.copy(phaseRemainingSeconds = settings.pomodoroFocusMinutes * 60) }
        }
    }

    fun selectDashboardFilter(tag: String) {
        _uiState.update { it.copy(selectedDashboardFilter = tag) }
    }

    fun selectCalendarDate(date: LocalDate) {
        _uiState.update { it.copy(selectedCalendarDate = date) }
    }

    fun shiftFinanceMonth(delta: Long) {
        val next = _uiState.value.selectedFinanceMonth.plusMonths(delta)
        _uiState.update { it.copy(selectedFinanceMonth = next) }
        runAction {
            val budgets = repo.getBudgets(next.year, next.monthValue)
            _uiState.update { it.copy(budgets = budgets) }
        }
    }

    // ---- Theme & Settings ----
    fun toggleQuickTheme() {
        val current = _uiState.value.settings
        val nextMode = if (current.themeMode == AppThemeMode.Light) AppThemeMode.Dark else AppThemeMode.Light
        runAction { repo.saveSettings(current.copy(themeMode = nextMode)) }
    }

    fun saveSettings(settings: AppSettings) = runAction("Settings saved.") {
        repo.saveSettings(settings)
    }

    // ---- Academic ----
    fun saveSemester(semester: Semester) = runAction("Semester saved.") { repo.saveSemester(semester) }
    fun deleteSemester(id: String) = runAction("Semester deleted.") { repo.deleteSemesterSafely(id) }
    fun saveCourse(course: Course) = runAction("Course saved.") { repo.saveCourse(course) }
    fun archiveCourse(id: String, archive: Boolean) = runAction(if (archive) "Course archived." else "Course restored.") { repo.toggleArchiveCourse(id, archive) }
    fun deleteCourse(id: String) = runAction("Course deleted.") { repo.deleteCourseSafely(id) }
    fun toggleShowArchivedCourses() {
        val next = !_uiState.value.showArchivedCourses
        _uiState.update { it.copy(showArchivedCourses = next) }
        runAction { reloadAll() }
    }
    fun saveAssignment(assignment: Assignment) = runAction("Assignment saved.") { repo.saveAssignment(assignment) }
    fun submitAssignment(id: String) = runAction("Marked as submitted.") { repo.markAssignmentSubmitted(id) }
    fun archiveAssignment(id: String) = runAction("Assignment archived.") { repo.archiveAssignment(id) }
    fun saveExamination(exam: Examination) = runAction("Examination saved.") { repo.saveExamination(exam) }
    fun deleteExamination(id: String) = runAction("Examination deleted.") { repo.deleteExamination(id) }

    // ---- Finance ----
    fun saveTransaction(tx: FinancialTransaction) = runAction("Transaction recorded.") { repo.saveTransaction(tx) }
    fun deleteTransaction(id: String) = runAction("Transaction deleted.") { repo.deleteTransaction(id) }
    fun saveCategory(cat: TransactionCategory) = runAction("Category saved.") { repo.saveCategory(cat) }
    fun saveBudget(budget: Budget) = runAction("Budget saved.") { repo.saveBudget(budget) }
    fun deleteBudget(id: String) = runAction("Budget deleted.") { repo.deleteBudget(id) }
    fun saveSavingsGoal(goal: SavingsGoal) = runAction("Savings goal saved.") { repo.saveSavingsGoal(goal) }
    fun contributeSavingsGoal(goalId: String, amountMinor: Long) = runAction("Savings updated.") {
        repo.contributeSavingsGoal(goalId, amountMinor)
    }

    // ---- Study Timer ----
    fun startStudyTimer(mode: StudySessionMode, course: Course?, assignment: Assignment?, notes: String) {
        timerJob?.cancel()
        val settings = _uiState.value.settings
        _timerState.value = StudyTimerUiState(
            isRunning = true,
            isPaused = false,
            isBreakPhase = false,
            mode = mode,
            courseId = course?.id,
            courseLabel = course?.let { "${it.code} · ${it.name}" } ?: "General Study",
            assignmentId = assignment?.id,
            activeSeconds = 0,
            pausedSeconds = 0,
            phaseRemainingSeconds = settings.pomodoroFocusMinutes * 60,
            completedCycles = 0,
            startAtUtcMillis = System.currentTimeMillis(),
            notes = notes
        )
        timerJob = viewModelScope.launch {
            while (_timerState.value.isRunning) {
                delay(1000L)
                tickTimer(settings)
            }
        }
    }

    private fun tickTimer(settings: AppSettings) {
        _timerState.update { state ->
            if (!state.isRunning) return@update state
            if (state.isPaused) {
                return@update state.copy(pausedSeconds = state.pausedSeconds + 1)
            }
            if (state.mode == StudySessionMode.Pomodoro) {
                if (state.isBreakPhase) {
                    val rem = state.phaseRemainingSeconds - 1
                    if (rem <= 0) {
                        state.copy(isBreakPhase = false, phaseRemainingSeconds = settings.pomodoroFocusMinutes * 60)
                    } else {
                        state.copy(phaseRemainingSeconds = rem)
                    }
                } else {
                    val rem = state.phaseRemainingSeconds - 1
                    val nextActive = state.activeSeconds + 1
                    if (rem <= 0) {
                        val cycles = state.completedCycles + 1
                        val breakMins = if (cycles % 4 == 0) settings.pomodoroLongBreakMinutes else settings.pomodoroShortBreakMinutes
                        state.copy(
                            activeSeconds = nextActive,
                            completedCycles = cycles,
                            isBreakPhase = true,
                            phaseRemainingSeconds = breakMins * 60
                        )
                    } else {
                        state.copy(activeSeconds = nextActive, phaseRemainingSeconds = rem)
                    }
                }
            } else {
                state.copy(activeSeconds = state.activeSeconds + 1)
            }
        }
    }

    fun togglePauseTimer() {
        _timerState.update { if (it.isRunning) it.copy(isPaused = !it.isPaused) else it }
    }

    fun stopAndSaveStudySession() {
        val current = _timerState.value
        timerJob?.cancel()
        val focusMins = _uiState.value.settings.pomodoroFocusMinutes
        _timerState.value = StudyTimerUiState(phaseRemainingSeconds = focusMins * 60)
        if (current.isRunning && current.activeSeconds > 0) {
            runAction("Study session saved (${current.activeSeconds / 60}m active).") {
                repo.saveStudySession(
                    StudySession(
                        courseId = current.courseId,
                        assignmentId = current.assignmentId,
                        mode = current.mode,
                        status = StudySessionStatus.Completed,
                        startAtUtcMillis = current.startAtUtcMillis,
                        endAtUtcMillis = System.currentTimeMillis(),
                        activeSeconds = current.activeSeconds,
                        pausedSeconds = current.pausedSeconds,
                        pomodoroCycles = current.completedCycles,
                        notes = current.notes
                    )
                )
            }
        }
    }

    fun adjustStudySession(session: StudySession, activeMinutes: Int, notes: String) =
        runAction("Study session updated.") {
            repo.saveStudySession(session.copy(activeSeconds = activeMinutes.coerceAtLeast(0) * 60, notes = notes))
        }

    fun discardStudySession(id: String) = runAction("Session discarded.") { repo.discardStudySession(id) }
    fun saveStudyGoal(dailyMins: Int, weeklyMins: Int) = runAction("Study goal saved.") { repo.saveStudyGoal(dailyMins, weeklyMins) }

    // ---- Planner ----
    fun saveTask(task: PlannerTask) = runAction("Task saved.") { repo.saveTask(task) }
    fun toggleTask(task: PlannerTask) = runAction { repo.toggleTask(task) }
    fun deleteTask(id: String) = runAction("Task deleted.") { repo.deleteTask(id) }
    fun saveNote(note: NoteItem) = runAction("Note saved.") { repo.saveNote(note) }
    fun deleteNote(id: String) = runAction("Note deleted.") { repo.deleteNote(id) }
    fun saveHabit(title: String) = runAction("Habit added.") { repo.saveHabit(title) }
    fun toggleHabitToday(habitId: String) = runAction { repo.toggleHabitForDate(habitId, LocalDate.now().toString()) }
    fun saveReminder(title: String, remindAtUtcMillis: Long) = runAction("Reminder saved.") { repo.saveReminder(title, remindAtUtcMillis) }
    fun dismissReminder(id: String) = runAction { repo.dismissReminder(id) }

    // ---- Backup & Export ----
    fun backupToUri(uri: Uri) = runAction("Database backup saved successfully.") { repo.backupDatabaseToUri(uri) }
    fun restoreFromUri(uri: Uri) = runAction("Database restored successfully.") { repo.restoreDatabaseFromUri(uri) }

    fun exportPdf(onReady: (File) -> Unit) = runAction {
        val file = repo.exportSummaryPdfReport()
        onReady(file)
    }

    fun exportCsv(onReady: (File) -> Unit) = runAction {
        val file = repo.exportTransactionsCsv()
        onReady(file)
    }

    // ---- Account & Real-Time Cloud Sync ----
    fun signInSync(serverUrl: String, email: String, password: String) = runAction("Signed in and synced.") {
        sync.login(serverUrl, email, password)
    }

    fun registerSync(serverUrl: String, email: String, password: String, displayName: String) = runAction("Account created and synced.") {
        sync.register(serverUrl, email, password, displayName)
    }

    fun syncNow() = runAction {
        sync.syncNow()
    }

    fun pullToRefresh() {
        if (_uiState.value.isRefreshing) return
        viewModelScope.launch {
            _uiState.update { it.copy(isRefreshing = true, errorMessage = null, statusMessage = null) }
            try {
                if (syncStatus.value.isSignedIn) {
                    sync.syncNow()
                }
                reloadAll()
                val err = syncStatus.value.lastError
                if (!err.isNullOrBlank()) {
                    _uiState.update { it.copy(errorMessage = err) }
                } else if (syncStatus.value.isSignedIn) {
                    _uiState.update { it.copy(statusMessage = "Synced and refreshed.") }
                }
            } catch (e: Exception) {
                _uiState.update { it.copy(errorMessage = e.message ?: "Refresh failed.") }
            } finally {
                _uiState.update { it.copy(isRefreshing = false) }
            }
        }
    }

    fun signOutSync() = runAction("Signed out. Local data kept offline.") {
        sync.logout()
    }
}
